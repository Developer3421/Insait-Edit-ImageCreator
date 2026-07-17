using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Insait_Edit_ImageCreator.ViewModels;
using Insait_Edit_ImageCreator.Services;
using Insait_Edit_ImageCreator.Controls;
using Insait_Edit_ImageCreator.InsaitCodeEditor;
using Insait_Edit_ImageCreator.Models;
using Insait_Edit_ImageCreator.Terminal;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using DiagnosticSeverityKind = Insait_Edit_ImageCreator.Controls.DiagnosticSeverityKind;

namespace Insait_Edit_ImageCreator;

public partial class MainWindow : Window
{
    private bool _isMaximized;
    private PixelPoint _restorePosition;
    private EditorTab? _pendingTab; // tab waiting to be shown once editor is ready
    private Size _restoreSize;
    private readonly MainViewModel _viewModel;
    private readonly FileService _fileService;
    private readonly CodeAnalysisService _codeAnalysisService;
    private readonly CopilotCliService _copilotCliService;
    private string? _projectPath;
    private string? _startupProjectPath;
    private InsaitEditor? _insaitEditor;
    private InsaitTerminalPanel? _terminalControl;
    private bool _isBuildInProgress = false;
    private bool _isAnalysisInProgress;
    private readonly StringBuilder _buildOutput = new();
    private DispatcherTimer? _autoSaveTimer;
    private string? _singleFilePath; // file passed via "Open With" — opens in Zen mode

    public MainWindow() : this(null)
    {
    }

    public MainWindow(string? projectPath, string? singleFilePath = null)
    {
        InitializeComponent();

        var fileTreeView = this.FindControl<TreeView>("FileTreeView");
        if (fileTreeView != null)
        {
            // Use handledEventsToo: true so right-clicks on Solution/Project nodes
            // (which may be consumed by the TreeViewItem) still reach our handler.
            fileTreeView.AddHandler(
                InputElement.PointerPressedEvent,
                (EventHandler<PointerPressedEventArgs>)FileTreeView_PointerPressed,
                Avalonia.Interactivity.RoutingStrategies.Bubble,
                handledEventsToo: true);
        }

        var fileTreeContextMenu = this.FindControl<ContextMenu>("FileTreeContextMenu");
        if (fileTreeContextMenu != null)
            fileTreeContextMenu.Closed += (_, _) => _contextMenuTargetItem = null;

        // Right-click on the welcome screen shows a quick-action context menu
        var welcomeScreen = this.FindControl<Border>("WelcomeScreenPanel");
        if (welcomeScreen != null)
            welcomeScreen.PointerPressed += WelcomeScreen_PointerPressed;

        // Set up column constraints for splitters (JetBrains Rider style)
        SetupColumnConstraints();

        _viewModel = new MainViewModel();
        _fileService = new FileService();
        _codeAnalysisService = new CodeAnalysisService();
        _copilotCliService = new CopilotCliService();
        _projectPath = projectPath;

        DataContext = _viewModel;

        ActivateFileTreeService();

        // Keep the file-tree empty overlay in sync whenever the root collection changes
        _viewModel.FileTreeItems.CollectionChanged += (_, _) =>
            Dispatcher.UIThread.Post(UpdateWelcomeScreenVisibility);

        // Set initial window position for restore
        _restoreSize = new Size(Width, Height);

        // Add the Start / Welcome tab so it is always the first pinned tab
        AddWelcomeTab();

        // Wire up the editor that is declared directly in AXAML
        InitializeInsaitEditor();

        // Initialize Build Service events
        InitializeBuildService();

        // Initialize Code Analysis Service events
        InitializeCodeAnalysisService();

        // Initialize Search panel
        InitializeSearchPanel();

        // Queue the initial workspace load until the window is fully loaded.
        // This keeps the first file-tree population on the same awaited path
        // as a manual refresh and avoids showing an empty project until reload.
        if (!string.IsNullOrEmpty(projectPath))
        {
            _startupProjectPath = projectPath;
        }
        else
        {
            // Load current executable directory as default
            var currentDir = AppDomain.CurrentDomain.BaseDirectory;
            // Go up to find the project root (where .csproj is)
            var projectDir = FindProjectRoot(currentDir);
            if (!string.IsNullOrEmpty(projectDir))
            {
                _projectPath = projectDir;
                _startupProjectPath = projectDir;
            }
        }

        if (!string.IsNullOrEmpty(_startupProjectPath))
            Loaded += OnInitialWorkspaceLoaded;

        // Initialize Terminal with project directory
        InitializeTerminal();

        // Image generator mode: show Preview workspace by default
        SwitchToolWindowPanel("build");
        UpdatePreviewWorkspaceInfo();
        UpdateExportSummary();

        // Update title
        UpdateTitle();

        // Setup keyboard shortcuts
        SetupKeyboardShortcuts();

        // Apply localization and subscribe to language changes
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) => Dispatcher.UIThread.Post(ApplyLocalization);

        // If a single file was passed (e.g. via Windows "Open With"),
        // open it in Zen mode once the window is fully rendered.
        _singleFilePath = singleFilePath;
        if (!string.IsNullOrEmpty(_singleFilePath))
        {
            Dispatcher.UIThread.Post(() =>
            {
                OpenFileInEditor(_singleFilePath);
                if (!_isZenMode) ToggleZenMode();
                UpdateTitle();
            }, DispatcherPriority.Loaded);
        }
    }

    private static string GetDefaultImageProjectParentFolder()
    {
        var defaultParent = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "source", "repos");

        return Directory.Exists(defaultParent)
            ? defaultParent
            : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    }

    private static string MakeUniqueImageProjectName(string parentFolder, string baseName)
    {
        if (string.IsNullOrWhiteSpace(parentFolder) || !Directory.Exists(parentFolder))
            return baseName;

        var name = baseName;
        var counter = 1;
        while (Directory.Exists(Path.Combine(parentFolder, name)))
            name = $"{baseName}{counter++}";

        return name;
    }

    private static bool IsCompositePartFile(string filePath)
    {
        var stem = Path.GetFileNameWithoutExtension(filePath);
        return stem.EndsWith(".Top", StringComparison.OrdinalIgnoreCase)
               || stem.EndsWith(".Middle", StringComparison.OrdinalIgnoreCase)
               || stem.EndsWith(".Bottom", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FindImageProjectEntryFile(string directory)
    {
        return ImageProjectManifestService.FindEntryFile(directory);
    }

    private void SetupColumnConstraints()
    {
        // Col 0: Side panel - 250px default, min 150, max 550
        // Col 1: Left splitter - 5px fixed
        // Col 2: Editor - fills remaining space, min 300px
        // Col 3: Right splitter - 5px fixed
        // Col 4: AI panel - 300px default, min 220, max 600
        var mainGrid = this.FindControl<Grid>("MainContentGrid");
        if (mainGrid == null || mainGrid.ColumnDefinitions.Count < 5) return;

        var sideCol = mainGrid.ColumnDefinitions[0];
        var editorCol = mainGrid.ColumnDefinitions[2];
        var aiCol = mainGrid.ColumnDefinitions[4];

        sideCol.MinWidth = 150;
        sideCol.MaxWidth = 550;
        editorCol.MinWidth = 300;
        aiCol.MinWidth = 220;
        aiCol.MaxWidth = 600;
    }

    private void SetupKeyboardShortcuts()
    {
        KeyDown += OnWindowKeyDown;
    }

    private async void OnInitialWorkspaceLoaded(object? sender, RoutedEventArgs e)
    {
        Loaded -= OnInitialWorkspaceLoaded;

        if (string.IsNullOrWhiteSpace(_startupProjectPath))
        {
            UpdateWelcomeScreenVisibility();
            return;
        }

        try
        {
            await LoadProjectAsync(_startupProjectPath);
            UpdateWelcomeScreenVisibility();
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Error loading workspace: {ex.Message}";
        }
        finally
        {
            _startupProjectPath = null;
        }
    }

    private async void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // Ctrl+S - Save current file
        if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Ctrl+Shift+S - Save All
                await SaveAllFilesAsync();
            }
            else
            {
                // Ctrl+S - Save current
                await SaveCurrentFileAsync();
            }
            e.Handled = true;
        }
        // Ctrl+O - Open file / Ctrl+Shift+O - Open image project
        else if (e.Key == Key.O && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                await OpenImageProjectAsync();
            }
            else
            {
                await OpenNewFileAsync();
            }
            e.Handled = true;
        }
        // Ctrl+N - New file / Ctrl+Shift+N - New image project
        else if (e.Key == Key.N && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Ctrl+Shift+N - New Image Project via modern NewProjectWindow
                var win = new NewProjectWindow();
                var result = await win.ShowDialog<string?>(this);
                if (!string.IsNullOrEmpty(result))
                {
                    if (result.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase) ||
                        result.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                    {
                        await OpenImageProjectPathAsync(result);
                    }
                    else
                    {
                        await LoadProjectAsync(result);
                    }
                }
            }
            else
            {
                // Ctrl+N - New file / image asset
                await CreateNewFileAsync();
            }
            e.Handled = true;
        }
        // Ctrl+B - Build project
        else if (e.Key == Key.B && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Ctrl+Shift+B - Rebuild
                await BuildProjectAsync();
            }
            else
            {
                // Ctrl+B - Build
                await BuildProjectAsync();
            }
            e.Handled = true;
        }
        // Ctrl+Shift+A - Analyze code
        else if (e.Key == Key.A && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            await AnalyzeProjectAsync();
            e.Handled = true;
        }
        // Ctrl+Shift+R - Render PNG
        else if (e.Key == Key.R && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            RenderPng_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        // F5 / Shift+F5 - Preview / Stop
        else if (e.Key == Key.F5)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                StopRunningProcess();
            }
            else
            {
                RunImage_Click(this, new RoutedEventArgs());
            }

            e.Handled = true;
        }
        // Ctrl+W - Close current tab
        else if (e.Key == Key.W && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            await CloseCurrentTabAsync();
            e.Handled = true;
        }
        // Ctrl+Shift+F - Find in Files (content search)
        else if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            _searchTabIsFiles = false;
            EnsureSidePanelVisible();
            SwitchSidePanel("explorer");
            ToggleExplorerSearch(open: true);
            UpdateSearchTabUI();
            this.FindControl<TextBox>("ContentSearchInputBox")?.Focus();
            e.Handled = true;
        }
        // Ctrl+P - Find file by name
        else if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            _searchTabIsFiles = true;
            EnsureSidePanelVisible();
            SwitchSidePanel("explorer");
            ToggleExplorerSearch(open: true);
            UpdateSearchTabUI();
            this.FindControl<TextBox>("SearchInputBox")?.Focus();
            e.Handled = true;
        }
        // Ctrl+Shift+Z - Zen Mode
        else if (e.Key == Key.Z && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            ToggleZenMode();
            e.Handled = true;
        }
        // Ctrl+Shift+P - AXAML Preview
        else if (e.Key == Key.P && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            await OpenAxamlPreviewAsync();
            e.Handled = true;
        }
        // Ctrl+Shift+E - Toggle Explorer panel
        else if (e.Key == Key.E && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            ToggleSidePanel("explorer");
            e.Handled = true;
        }
        // Ctrl+Shift+I - Toggle AI / Right panel
        else if (e.Key == Key.I && e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            ToggleAIPanel();
            e.Handled = true;
        }
        // Ctrl+` - Toggle Terminal / bottom panel
        else if (e.Key == Key.OemTilde && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            ToggleBottomPanel();
            e.Handled = true;
        }
        // Escape - exit Zen Mode if active
        else if (e.Key == Key.Escape && _isZenMode)
        {
            ToggleZenMode();
            e.Handled = true;
        }
    }

    private async Task OpenNewFileAsync()
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open File",
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("C# Files") { Patterns = new[] { "*.cs" } },
                new("XAML Files") { Patterns = new[] { "*.axaml", "*.xaml" } },
                new("All Files") { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count > 0)
        {
            var file = files[0];
            OpenFileInEditor(file.Path.LocalPath);
        }
    }

    private async Task OpenImageProjectAsync()
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null)
            return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open image project",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("AXAML / XAML image projects") { Patterns = new[] { "*.axaml", "*.xaml" } },
                new FilePickerFileType("All Files") { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count == 0)
            return;

        await OpenImageProjectPathAsync(files[0].Path.LocalPath);
    }

    private async Task OpenImageProjectPathAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            string? workspaceDir;
            string? fileToOpen;

            if (Directory.Exists(path))
            {
                workspaceDir = path;
                fileToOpen = FindImageProjectEntryFile(path);
            }
            else if (File.Exists(path))
            {
                fileToOpen = ResolvePreferredImageProjectMainPath(path);
                if (!File.Exists(fileToOpen))
                    fileToOpen = path;
                workspaceDir = Path.GetDirectoryName(fileToOpen) ?? Path.GetDirectoryName(path);
            }
            else
            {
                _viewModel.StatusText = $"Path not found: {path}";
                return;
            }

            if (!string.IsNullOrWhiteSpace(workspaceDir) && Directory.Exists(workspaceDir))
            {
                await LoadWorkspaceDirectoryAsync(workspaceDir);
                new RecentProjectsService().AddRecentProject(workspaceDir);
            }

            if (!string.IsNullOrWhiteSpace(fileToOpen) && File.Exists(fileToOpen))
            {
                OpenFileInEditor(fileToOpen);
                _viewModel.StatusText = $"Opened image project: {Path.GetFileName(fileToOpen)}";
            }
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Failed to open image project: {ex.Message}";
        }
    }

    private async Task CreateNewFileAsync()
    {
        await ShowAddNewItemWindowAsync();
    }

    private async Task ShowAddNewItemWindowAsync()
    {
        if (!TryGetWritableTargetDirectory(out var targetDir))
            return;

        var addItemWindow = new AddNewItemWindow(targetDir);
        var result = await addItemWindow.ShowDialog<string?>(this);

        if (!string.IsNullOrEmpty(result))
        {
            RefreshFileTree();
            OpenFileInEditor(result);
            _viewModel.StatusText = $"Created: {Path.GetFileName(result)}";
        }
    }

    private async Task CloseCurrentTabAsync()
    {
        if (_viewModel.ActiveTab != null)
        {
            var tab = _viewModel.ActiveTab;

            // Check if the tab has unsaved changes
            if (tab.IsDirty)
            {
                var result = await ShowSaveConfirmationDialogAsync(tab.FileName);

                if (result == SaveConfirmationResult.Save)
                {
                    await SaveCurrentFileAsync();
                }
                else if (result == SaveConfirmationResult.Cancel)
                {
                    return;
                }
            }

            _viewModel.CloseTab(tab);

            // Update editor with active tab content
            if (_insaitEditor != null && _viewModel.ActiveTab != null)
            {
                ShowTabInEditor(_viewModel.ActiveTab);
            }
            else if (_insaitEditor != null)
            {
                _insaitEditor.SetContent("", "plaintext");
            }
            UpdateEditorStatusBar();
            UpdateWelcomeScreenVisibility();
        }
    }

    private string? FindProjectRoot(string startPath)
    {
        var dir = new DirectoryInfo(startPath);
        while (dir != null)
        {
            // Look for .slnx files first (new format)
            var slnxFiles = dir.GetFiles("*.slnx");
            if (slnxFiles.Length > 0)
            {
                return dir.FullName;
            }

            // Look for .sln files
            var slnFiles = dir.GetFiles("*.sln");
            if (slnFiles.Length > 0)
            {
                return dir.FullName;
            }

            var csprojFiles = dir.GetFiles("*.csproj");
            if (csprojFiles.Length > 0)
            {
                return dir.Parent?.FullName ?? dir.FullName;
            }

            dir = dir.Parent;
        }
        return startPath;
    }

    private void InitializeInsaitEditor()
    {
        // Create the editor in code-behind and place it inside the named Border placeholder.
        // This guarantees correct layout — no AXAML template/size issues.
        var container = this.FindControl<Border>("EditorContainer");
        if (container == null)
        {
            // Retry after window is loaded
            this.Loaded += (_, _) => InitializeInsaitEditor();
            return;
        }

        _insaitEditor = new InsaitEditor();
        container.Child = _insaitEditor;

        WireEditorEvents();

        // Apply any tab that was queued before the editor was ready
        if (_pendingTab != null)
        {
            var tab = _pendingTab;
            _pendingTab = null;
            ShowTabInEditor(tab);
        }

        // Show/hide welcome screen based on whether any tab is open
        UpdateWelcomeScreenVisibility();
    }

    private void WireEditorEvents()
    {
        _insaitEditor!.EditorReady += OnEditorReady;
        _insaitEditor!.ContentChanged += OnEditorContentChanged;
        _insaitEditor!.ContentChangedWithValue += OnEditorContentChangedWithValue;
        _insaitEditor!.InlineDiagnosticsChanged += OnEditorInlineDiagnosticsChanged;
        _insaitEditor!.CursorPositionChanged += OnCursorPositionChanged;
        _insaitEditor!.UndoRedoManager.StateChanged += OnUndoRedoStateChanged;
        _insaitEditor!.GoToDefinitionRequested += OnGoToDefinitionRequested;
        _insaitEditor!.RenameCompleted += OnRenameCompleted;
    }


    /// <summary>
    /// Handles Go to Definition navigation to a different file.
    /// Opens the file in editor and navigates to the specified line/column.
    /// </summary>
    private void OnGoToDefinitionRequested(object? sender, InsaitCodeEditor.GoToDefinitionRequestedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            OpenFileInEditor(e.FilePath);
            // After opening, navigate to line/col
            _insaitEditor?.GoToLine(e.Line, e.Column);
            _viewModel.StatusText = $"Definition: {Path.GetFileName(e.FilePath)} Ln {e.Line}, Col {e.Column}";
        });
    }

    /// <summary>
    /// Handles Rename Symbol completion — applies changes to other open tabs.
    /// </summary>
    private void OnRenameCompleted(object? sender, InsaitCodeEditor.RenameCompletedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var currentFile = _viewModel.ActiveTab?.FilePath;
            // Apply changes to other open tabs
            foreach (var change in e.Result.Changes)
            {
                if (string.Equals(change.FilePath, currentFile, StringComparison.OrdinalIgnoreCase))
                    continue; // already applied by InsaitEditor

                var tab = _viewModel.FindTabByPath(change.FilePath);
                if (tab != null)
                {
                    // Re-read the file from disk to reflect rename
                    try
                    {
                        tab.Content = File.ReadAllText(change.FilePath);
                        tab.IsDirty = true;
                    }
                    catch { }
                }
            }
            _viewModel.StatusText = $"Renamed: {e.Result.OldName} → {e.Result.NewName} ({e.Result.Changes.Count} changes)";
        });
    }

    private void OnEditorReady(object? sender, EventArgs e)
    {
        _viewModel.StatusText = "Editor Ready";
    }

    private void OnEditorContentChanged(object? sender, EventArgs e)
    {
        // Mark current tab as modified - INotifyPropertyChanged handles UI update
        if (_viewModel.ActiveTab != null)
        {
            _viewModel.ActiveTab.IsDirty = true;
        }
    }

    private void OnEditorContentChangedWithValue(object? sender, ContentChangedEventArgs e)
    {
        // Update the active tab's content with the new value from the editor
        if (_viewModel.ActiveTab != null)
        {
            _viewModel.ActiveTab.Content = e.NewContent;
            _viewModel.ActiveTab.IsDirty = true;
            _viewModel.ActiveTab.LastModified = DateTime.Now;
            _viewModel.StatusText = $"Modified: {_viewModel.ActiveTab.FileName}";
        }

        ScheduleAxamlPreviewRefresh();

        // Debounced auto-save: reset timer on every keystroke, save 2 s after last change
        if (_autoSaveTimer == null)
        {
            _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _autoSaveTimer.Tick += async (_, _) =>
            {
                _autoSaveTimer.Stop();
                await AutoSaveCurrentFileAsync();
            };
        }
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void OnEditorInlineDiagnosticsChanged(object? sender, InlineDiagnosticsChangedEventArgs e)
    {
        var diagnostics = e.Diagnostics.Select(d => new DiagnosticItem
        {
            Severity = d.Severity switch
            {
                DiagnosticSeverityKind.Error => DiagnosticSeverity.Error,
                DiagnosticSeverityKind.Warning => DiagnosticSeverity.Warning,
                DiagnosticSeverityKind.Info => DiagnosticSeverity.Info,
                _ => DiagnosticSeverity.Hint,
            },
            Message = d.Message,
            FilePath = e.FilePath,
            FileName = string.IsNullOrWhiteSpace(e.FilePath) ? "Current File" : Path.GetFileName(e.FilePath),
            Line = d.Line,
            Column = d.Column,
            Code = d.Code
        }).ToList();

        Dispatcher.UIThread.Post(() =>
        {
            ReplaceLiveEditorDiagnostics(diagnostics);

            if (diagnostics.Count > 0 && _viewModel.ActiveTab != null &&
                AxamlDiagnosticService.IsAxamlFile(!string.IsNullOrWhiteSpace(_viewModel.ActiveTab.FilePath)
                    ? _viewModel.ActiveTab.FilePath
                    : _viewModel.ActiveTab.FileName))
            {
                var first = diagnostics[0];
                _viewModel.StatusText = $"{first.Code}: {first.Message}";
                if (_activeToolWindowPanel != "problems")
                    SwitchToolWindowPanel("problems");
            }
        });
    }

    /// <summary>
    /// Silently saves the active tab to disk if it has a valid file path.
    /// Called by the auto-save timer — does not show a Save-As dialog.
    /// </summary>
    private async Task AutoSaveCurrentFileAsync()
    {
        var tab = _viewModel.ActiveTab;
        if (tab == null || string.IsNullOrEmpty(tab.FilePath)) return;
        try
        {
            if (_insaitEditor != null) tab.Content = await _insaitEditor.GetContentAsync();
            await SaveTabToDiskAsync(tab);
            tab.IsDirty = false;
            _insaitEditor?.MarkAsSaved();
            _viewModel.StatusText = $"Auto-saved: {tab.FileName}";
            UpdateEditorStatusBar();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Auto-save failed: {ex.Message}");
        }
    }

    private void UpdateTabTitle(EditorTab tab)
    {
        // UI updates automatically through INotifyPropertyChanged
        // This method can be used for additional UI updates if needed
    }

    private void OnCursorPositionChanged(object? sender, CursorPositionChangedEventArgs e)
    {
        _viewModel.StatusText = $"Ln {e.Line}, Col {e.Column}";
        if (_viewModel.ActiveTab != null)
        {
            _viewModel.ActiveTab.CursorLine = e.Line;
            _viewModel.ActiveTab.CursorColumn = e.Column;
        }
        UpdateCursorPositionDisplay(e.Line, e.Column);
        UpdateEditorStatusBar();
    }

    private void LoadProject(string projectPath)
    {
        // Fire and forget async version for backwards compatibility
        _ = LoadProjectAsync(projectPath);
    }

    private async Task LoadProjectAsync(string projectPath)
    {
        ActivateFileTreeService();

        if (File.Exists(projectPath))
        {
            var extension = Path.GetExtension(projectPath).ToLowerInvariant();

            if (extension == ".sln" || extension == ".slnx")
            {
                // Load solution - load its directory
                var directory = Path.GetDirectoryName(projectPath);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    await LoadWorkspaceDirectoryAsync(directory);
                    _viewModel.StatusText = $"Loaded solution: {Path.GetFileName(projectPath)}";


                    // Update Git panel
                    UpdateGitPanel(directory);

                    UpdateTitle();
                }
                else
                {
                    _viewModel.StatusText = $"Solution directory not found: {directory}";
                }
            }
            else if (extension == ".csproj" || extension == ".fsproj" || extension == ".vbproj")
            {
                // Load project - load its directory
                var directory = Path.GetDirectoryName(projectPath);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    await LoadWorkspaceDirectoryAsync(directory);
                    _viewModel.StatusText = $"Loaded project: {Path.GetFileName(projectPath)}";


                    // Update Git panel
                    UpdateGitPanel(directory);

                    UpdateTitle();
                }
                else
                {
                    _viewModel.StatusText = $"Project directory not found: {directory}";
                }
            }
            else
            {
                // Open as single file
                _viewModel.OpenFile(projectPath);
                OpenFileInEditor(projectPath);
            }
        }
        else if (Directory.Exists(projectPath))
        {
            // Load folder
            await LoadWorkspaceDirectoryAsync(projectPath);
            _viewModel.StatusText = $"Loaded folder: {Path.GetFileName(projectPath)}";

            // Try to find solution/project file
            var solutionFile = FindSolutionFile();

            // Update Git panel
            UpdateGitPanel(projectPath);
        }
        else
        {
            _viewModel.StatusText = $"Path not found: {projectPath}";
        }
    }

    private void UpdateGitPanel(string path)
    {
        // Git is now a separate window — rebind it to the current workspace if open
        if (_gitWindow != null && _gitWindow.IsVisible)
        {
            var projectFolder = ResolveImageProjectFolder();
            var allProjects = CollectAllProjectPaths();
            var targetPath = !string.IsNullOrWhiteSpace(projectFolder) ? projectFolder : path;
            _ = _gitWindow.InitializeAsync(targetPath, allProjects);
        }

        // Update the branch name in the status bar
        _ = UpdateGitBranchTextAsync();
    }

    private void UpdateTitle()
    {
        var appTitle = "Insait Edit ImageCreator";

        if (!string.IsNullOrEmpty(_projectPath))
        {
            Title = $"{Path.GetFileName(_projectPath)} - {appTitle}";
        }
        else
        {
            Title = appTitle;
        }
    }

    /// <summary>Apply current language strings to all named UI elements.</summary>
    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        // ── Title Bar buttons ────────────────────────────────────
        SetButtonText("MainMenuButton", "☰", L("TitleBar.Menu"));
        SetButtonTooltip("MainMenuButton", L("Tooltip.Menu"));

        SetButtonTooltip("BuildProjectButton", L("Tooltip.Build"));

        SetButtonTooltip("AnalyzeProjectButton", L("Tooltip.Analyze"));

        SetButtonTooltip("UndoButton", L("Tooltip.Undo"));
        SetButtonTooltip("RedoButton", L("Tooltip.Redo"));
        SetButtonText("RecentProjectsButton", "🕐", L("ExplorerNodeMenu.Section.Recent"));
        SetButtonTooltip("RecentProjectsButton", L("RecentProjects"));
        SetButtonTooltip("NewWindowButton", L("Tooltip.NewWindow"));
        SetButtonTooltip("RestartButton", L("Tooltip.Restart"));
        SetButtonTooltip("UserAgreementButton", L("Tooltip.UserAgreement"));

        // ── Sidebar tooltips ─────────────────────────────────────
        SetButtonTooltip("ExplorerButton", L("Sidebar.Explorer"));
        SetButtonTooltip("SearchButton", L("Sidebar.Search"));
        SetButtonTooltip("GitButton", L("Sidebar.Git"));
        SetButtonTooltip("AccountButton", L("Sidebar.Account"));
        SetButtonTooltip("SettingsButton", L("Sidebar.Settings"));

        // ── Panel Headers ────────────────────────────────────────
        var sideHeader = this.FindControl<TextBlock>("SidePanelHeaderText");
        if (sideHeader != null) sideHeader.Text = L("Panel.Explorer");

        // ── Explorer actions tooltips ────────────────────────────
        SetButtonTooltip("NewFileButton", L("Explorer.NewFile"));
        SetButtonTooltip("NewFolderButton", L("Explorer.NewFolder"));
        SetButtonTooltip("RefreshTreeButton", L("Explorer.Refresh"));

        // ── AXAML Preview button ─────────────────────────────────
        SetButtonTooltip("AxamlPreviewButton", L("Tooltip.PreviewAxaml"));

        // ── Bottom panel tabs (image generator layout) ──────────
        // Bottom panel tabs are localized via DynamicResource in XAML
        // SetToolTabText no longer needed - XAML has {DynamicResource BottomPanelTab.*}

        // ── Bottom tool action tooltips ──────────────────────────
        SetButtonTooltip("MinimizePanelButton", L("Tooltip.Minimize"));
        SetButtonTooltip("HidePanelButton", L("Tooltip.HidePanel"));
        SetButtonTooltip("RefreshAnalysisButton", L("Tooltip.RefreshAnalysis"));
        SetButtonTooltip("ClearProblemsButton", L("Tooltip.ClearProblems"));
        SetButtonTooltip("CopyProblemsButton", L("Tooltip.CopyProblems"));
        UpdateBottomPanelActionUi();

        // ── Problems panel ───────────────────────────────────────
        var noProblems = this.FindControl<TextBlock>("NoProblemsText");
        if (noProblems != null) noProblems.Text = "No diagnostics yet. Run Analyse to validate AXAML and project files.";

        var errLabel = this.FindControl<TextBlock>("ProblemsLabelErrorsText");
        if (errLabel != null) errLabel.Text = L("Problems.LabelErrors");
        var warnLabel = this.FindControl<TextBlock>("ProblemsLabelWarningsText");
        if (warnLabel != null) warnLabel.Text = L("Problems.LabelWarnings");
        var msgLabel = this.FindControl<TextBlock>("ProblemsLabelMessagesText");
        if (msgLabel != null) msgLabel.Text = L("Problems.LabelMessages");
        var tabAll = this.FindControl<TextBlock>("ProblemsTabAllText");
        if (tabAll != null) tabAll.Text = L("Problems.TabAll");
        var tabCurrent = this.FindControl<TextBlock>("ProblemsTabCurrentFileText");
        if (tabCurrent != null) tabCurrent.Text = L("Problems.TabCurrentFile");


        // ── Preview/Export output ────────────────────────────────
        var buildOut = this.FindControl<SelectableTextBlock>("BuildOutputText");
        if (buildOut != null) buildOut.Text = L("Output.PreviewPlaceholder");
        var runOut = this.FindControl<SelectableTextBlock>("RunOutputText");
        if (runOut != null) runOut.Text = L("Output.ExportPlaceholder");

        UpdatePreviewWorkspaceInfo();
        UpdateExportSummary();

        // ── Status bar tooltips ──────────────────────────────────
        SetButtonTooltip("StatusProblemsButton", L("Status.ViewProblems"));
        SetButtonTooltip("NotificationsButton", L("Status.Notifications"));

        // ── AI Panel ─────────────────────────────────────────────
        SetButtonTooltip("GitHubTuiButton", L("AI.Tooltip.OpenTUI"));
        SetButtonTooltip("ClearAIChatButton", L("AI.Tooltip.NewChat"));
        SetButtonTooltip("CloseAIPanelButton", L("AI.Tooltip.ClosePanel"));
        SetButtonTooltip("SendAIButton", L("AI.Tooltip.Execute"));

        var aiInput = this.FindControl<TextBox>("AIChatInput");
        if (aiInput != null) aiInput.PlaceholderText = L("AI.InputPlaceholder");

        // ── AI Welcome message ────────────────────────────────────
        var aiWelcomeTitle = this.FindControl<TextBlock>("AiWelcomeTitle");
        if (aiWelcomeTitle != null) aiWelcomeTitle.Text = L("AI.Ready");
        var aiWelcomeManage = this.FindControl<TextBlock>("AiWelcomeManageFiles");
        if (aiWelcomeManage != null) aiWelcomeManage.Text = L("AI.ManageFiles");
        var aiWelcomeGitHub = this.FindControl<TextBlock>("AiWelcomeGitHubCommands");

        UpdateTitle();
        if (aiWelcomeGitHub != null) aiWelcomeGitHub.Text = L("AI.GitHubCommands");
        var aiWelcomeHelp = this.FindControl<TextBlock>("AiWelcomeTypeHelp");
        if (aiWelcomeHelp != null) aiWelcomeHelp.Text = L("AI.TypeHelp");

        // ── Search panel ─────────────────────────────────────────
        var searchInput = this.FindControl<TextBox>("SearchInputBox");
        if (searchInput != null) searchInput.PlaceholderText = L("Search.FileNamePlaceholder");
        var contentInput = this.FindControl<TextBox>("ContentSearchInputBox");
        if (contentInput != null) contentInput.PlaceholderText = L("Search.ContentPlaceholder");

        SetButtonTooltip("SearchTabFilesBtn", L("Search.FindFiles"));
        SetButtonTooltip("SearchTabContentBtn", L("Search.FindInFiles"));
        SetButtonTooltip("SearchFileNamesButton", L("Search.FindFiles"));
        SetButtonTooltip("SearchContentButton", L("Search.FindInFiles"));

        var searchPanelTitle = this.FindControl<TextBlock>("SearchPanelTitle");
        if (searchPanelTitle != null) searchPanelTitle.Text = L("Search.SearchPanelTitle");
        var searchScopeLabel = this.FindControl<TextBlock>("SearchScopeLabel");
        if (searchScopeLabel != null) searchScopeLabel.Text = L("Search.Scope");
        var contentScopeLabel = this.FindControl<TextBlock>("ContentSearchScopeLabel");
        if (contentScopeLabel != null) contentScopeLabel.Text = L("Search.Scope");
        var caseCheck = this.FindControl<CheckBox>("SearchCaseSensitiveCheck");
        if (caseCheck != null) caseCheck.Content = L("Search.Case");
        var regexCheck = this.FindControl<CheckBox>("SearchRegexCheck");
        if (regexCheck != null) regexCheck.Content = L("Search.Regex");
        var wordCheck = this.FindControl<CheckBox>("SearchWholeWordCheck");
        if (wordCheck != null) wordCheck.Content = L("Search.Word");

        // Context menu items
        var ctxRun = this.FindControl<MenuItem>("ContextMenuRun");
        if (ctxRun != null) ctxRun.Header = L("Context.Run");
        var ctxNew = this.FindControl<MenuItem>("ContextMenuNew");
        if (ctxNew != null) ctxNew.Header = L("Context.New");
        var ctxAdd = this.FindControl<MenuItem>("ContextMenuAdd");
        if (ctxAdd != null) ctxAdd.Header = L("Context.Add");
        var ctxBuild = this.FindControl<MenuItem>("ContextMenuBuild");
        if (ctxBuild != null) ctxBuild.Header = L("Context.Build");
        var ctxRebuild = this.FindControl<MenuItem>("ContextMenuRebuild");
        if (ctxRebuild != null) ctxRebuild.Header = L("Context.Rebuild");
        var ctxClean = this.FindControl<MenuItem>("ContextMenuClean");
        if (ctxClean != null) ctxClean.Header = L("Context.Clean");
        var ctxAddRef = this.FindControl<MenuItem>("ContextMenuAddReference");
        if (ctxAddRef != null) ctxAddRef.Header = L("Context.AddReference");
        var ctxCut = this.FindControl<MenuItem>("ContextMenuCut");
        if (ctxCut != null) ctxCut.Header = L("Context.Cut");
        var ctxCopy = this.FindControl<MenuItem>("ContextMenuCopy");
        if (ctxCopy != null) ctxCopy.Header = L("Context.Copy");
        var ctxPaste = this.FindControl<MenuItem>("ContextMenuPaste");
        if (ctxPaste != null) ctxPaste.Header = L("Context.Paste");
        var ctxRename = this.FindControl<MenuItem>("ContextMenuRename");
        if (ctxRename != null) ctxRename.Header = L("Context.Rename");
        var ctxDelete = this.FindControl<MenuItem>("ContextMenuDelete");
        if (ctxDelete != null) ctxDelete.Header = L("Context.Delete");
        var ctxCopyPath = this.FindControl<MenuItem>("ContextMenuCopyPath");
        if (ctxCopyPath != null) ctxCopyPath.Header = L("Context.CopyPath");
        var ctxExplorer = this.FindControl<MenuItem>("ContextMenuOpenExplorer");
        if (ctxExplorer != null) ctxExplorer.Header = L("Context.OpenExplorer");
        var ctxTerminal = this.FindControl<MenuItem>("ContextMenuOpenTerminal");
        if (ctxTerminal != null) ctxTerminal.Header = L("Context.OpenTerminal");
        var ctxRemove = this.FindControl<MenuItem>("ContextMenuRemoveFromSolution");
        if (ctxRemove != null) ctxRemove.Header = L("Context.RemoveFromSolution");
        var ctxUnload = this.FindControl<MenuItem>("ContextMenuUnloadProject");
        if (ctxUnload != null) ctxUnload.Header = L("Context.UnloadProject");
        var ctxGit = this.FindControl<MenuItem>("ContextMenuGit");
        if (ctxGit != null) ctxGit.Header = L("Context.Git");
        var ctxProps = this.FindControl<MenuItem>("ContextMenuProperties");
        if (ctxProps != null) ctxProps.Header = L("Context.Properties");

        // ── Run Config Name (Default label) ──────────────────────
        var runConfigName = this.FindControl<TextBlock>("RunConfigNameText");
        if (runConfigName != null)
        {
            // Only update if still showing a "Default"-like value (not a real config name)
            var cur = runConfigName.Text ?? "";
            if (cur == "Default" || cur == "За замовчуванням" || cur == "Stандартная" ||
                cur == "Standard" || cur == "Varsayılan" || cur == "По умолчанию")
                runConfigName.Text = L("RunConfig.Default");
        }

        // ── Welcome Screen ───────────────────────────────────────
        ApplyWelcomeScreenLocalization(L);
    }

    // ── Localization helpers ─────────────────────────────────────────
    private void SetButtonTooltip(string name, string tooltip)
    {
        var btn = this.FindControl<Button>(name);
        if (btn != null) ToolTip.SetTip(btn, tooltip);
    }

    private void SetButtonText(string name, string icon, string label, string? textFgColor = null)
    {
        var btn = this.FindControl<Button>(name);
        if (btn?.Content is StackPanel sp && sp.Children.Count >= 2)
        {
            if (sp.Children[1] is TextBlock tb) tb.Text = label;
        }
    }

    private void SetToolTabText(string name, string text, int textBlockIndex)
    {
        var btn = this.FindControl<Button>(name);
        if (btn?.Content is StackPanel sp && sp.Children.Count > textBlockIndex && sp.Children[textBlockIndex] is TextBlock tb)
            tb.Text = text;
    }

    // ═══════════════════════════════════════════════════════════
    //  Welcome Screen
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Inserts the pinned "Start" tab as the first tab and makes it active.
    /// Called once during window construction — before any project is loaded.
    /// </summary>
    private void AddWelcomeTab()
    {
        var welcomeTab = new EditorTab
        {
            FileName    = "Start",
            FilePath    = string.Empty,
            Content     = string.Empty,
            Language    = string.Empty,
            IsWelcomeTab = true,
            IsDirty     = false
        };

        _viewModel.Tabs.Insert(0, welcomeTab);
        _viewModel.ActiveTab = welcomeTab;
    }

    private void UpdateWelcomeScreenVisibility()
    {
        var welcomePanel = this.FindControl<Border>("WelcomeScreenPanel");
        var emptyPanel   = this.FindControl<Border>("EmptyProjectPanel");
        var treeOverlay  = this.FindControl<Border>("FileTreeEmptyOverlay");

        bool hasProject       = !string.IsNullOrEmpty(_projectPath ?? _viewModel.CurrentProjectPath);
        bool isWelcomeTabActive = _viewModel.ActiveTab?.IsWelcomeTab == true;
        // "No editor content" = either no tab open OR the Start/Welcome tab is active
        bool noEditorContent  = _viewModel.ActiveTab == null || isWelcomeTabActive;
        bool treeEmpty        = hasProject && IsFileTreeEffectivelyEmpty();
        bool showWelcomeScreen = noEditorContent && (!hasProject || isWelcomeTabActive);
        bool showEmptyProjectScreen = noEditorContent && hasProject && !isWelcomeTabActive;

        // Welcome screen: no editor content without a workspace, or the Start tab is active.
        // This keeps the startup experience generic for multi-project solutions.
        if (welcomePanel != null)
            welcomePanel.IsVisible = showWelcomeScreen;

        // Empty project screen: only for a loaded workspace when the Start tab is NOT active.
        if (emptyPanel != null)
        {
            emptyPanel.IsVisible = showEmptyProjectScreen;

            if (showEmptyProjectScreen)
            {
                var pathText = this.FindControl<TextBlock>("EmptyProjectPath");
                if (pathText != null)
                    pathText.Text = _projectPath ?? _viewModel.CurrentProjectPath ?? "";

                // Update title/subtitle depending on whether project actually has files
                bool projectHasFiles = !treeEmpty;
                var titleText = this.FindControl<TextBlock>("EmptyProjectTitle");
                var subtitleText = this.FindControl<TextBlock>("EmptyProjectSubtitle");

                if (projectHasFiles)
                {
                    // No active file, but a non-empty workspace is already loaded.
                    var projectName = System.IO.Path.GetFileName(
                        (_projectPath ?? _viewModel.CurrentProjectPath ?? "").TrimEnd('\\', '/'));
                    if (titleText != null)
                        titleText.Text = string.IsNullOrEmpty(projectName) ? "Welcome" : projectName;
                    if (subtitleText != null)
                        subtitleText.Text = "Open a file from the Explorer or use the actions below.";
                }
                else
                {
                    // No active file and project is truly empty
                    if (titleText != null) titleText.Text = "Project is Empty";
                    if (subtitleText != null) subtitleText.Text =
                        "No files in this project yet. Create or add a file to get started.";
                }
            }
        }

        // File-tree overlay: project loaded but no source files visible
        // Skip during active editing (auto-save file watcher refresh)
        bool hasOpenTabs = _viewModel.Tabs.Count > 0 && _viewModel.Tabs.Any(t => !t.IsWelcomeTab);
        if (treeOverlay != null)
            treeOverlay.IsVisible = treeEmpty && !hasOpenTabs;
    }

    /// <summary>
    /// Returns true when the file-tree has no user-editable items —
    /// either completely empty, or contains only virtual folders
    /// (Dependencies, Properties, SpecialFolder) with no actual files.
    /// </summary>
    private bool IsFileTreeEffectivelyEmpty()
    {
        if (_viewModel.FileTreeItems.Count == 0) return true;
        if (_viewModel.FileTreeItems.Count > 1) return false;

        // Single root node — check whether any real file exists under it
        return !FileTreeHasRealFiles(_viewModel.FileTreeItems[0]);
    }

    private static bool FileTreeHasRealFiles(FileTreeItem item)
    {
        // Virtual / system-only items that don't count as "real" content
        if (item.ItemType is FileTreeItemType.DependenciesFolder
                          or FileTreeItemType.NuGetPackage)
            return false;

        // Any actual file that is not a virtual node counts
        if (!item.IsDirectory)
            return true;

        // Recurse into children
        foreach (var child in item.Children)
        {
            if (FileTreeHasRealFiles(child))
                return true;
        }

        return false;
    }



    private async void WelcomeNewProject_Click(object? sender, RoutedEventArgs e)
    {
        var currentSolution = FindSolutionFile();
        var win = new NewProjectWindow(currentSolution ?? _projectPath);
        var result = await win.ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result))
            await LoadProjectAsync(result);
    }

    private async void WelcomeOpen_Click(object? sender, RoutedEventArgs e)
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Project or Solution",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Solution / Project Files") { Patterns = new[] { "*.sln", "*.slnx", "*.csproj", "*.fsproj" } },
                new FilePickerFileType("All Files") { Patterns = new[] { "*.*" } }
            }
        });
        if (files.Count > 0)
            await LoadProjectAsync(files[0].Path.LocalPath);
    }

    private async void WelcomeClone_Click(object? sender, RoutedEventArgs e)
    {
        var win = new CloneRepositoryWindow();
        var result = await win.ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result))
            await LoadProjectAsync(result);
    }

    private async void WelcomeNewImageProject_Click(object? sender, RoutedEventArgs e)
    {
        var win = new NewProjectWindow();
        var result = await win.ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result))
        {
            if (result.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase) ||
                result.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            {
                await OpenImageProjectPathAsync(result);
            }
            else
            {
                await LoadProjectAsync(result);
            }
        }
    }

    // <summary>
    /// Right-click on the welcome page shows a compact quick-action context menu.
    /// </summary>
    private void WelcomeScreen_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed) return;
        e.Handled = true;

        var actions = new List<ExplorerNodeMenuAction>
        {
            new("Start", "➕ New Project...",      "Create a new project",               () => { WelcomeNewProject_Click(this, new RoutedEventArgs()); return Task.CompletedTask; }),
            new("Start", "🖼️ New Image Project...", "Create a new image project",      () => { WelcomeNewImageProject_Click(this, new RoutedEventArgs()); return Task.CompletedTask; }),
            new("Start", "📂 Open Project...",     "Open a project or solution file",   () => { WelcomeOpen_Click(this, new RoutedEventArgs()); return Task.CompletedTask; }),
            new("Start", "🔀 Clone Repository...", "Clone a Git repository",            () => { WelcomeClone_Click(this, new RoutedEventArgs()); return Task.CompletedTask; }),
            new("Recent","🕐 Recent Projects...",  "Browse recently opened projects",   () => { RecentProjects_Click(this, new RoutedEventArgs()); return Task.CompletedTask; }),
        };

        _activeNodeMenuWindow?.Close();
        var window = new ExplorerNodeMenuWindow(
            "🏠", "Quick Actions",
            ExplorerNodeMenuPageType.MultiSelection,
            actions, null);
        window.Closed += (_, _) => { if (ReferenceEquals(_activeNodeMenuWindow, window)) _activeNodeMenuWindow = null; Activate(); };
        _activeNodeMenuWindow = window;
        window.Show();
    }

    // ─────────────────────────────────────────────────────────
    //  Recent Projects button (title bar)
    // ─────────────────────────────────────────────────────────

    private async void RecentProjects_Click(object? sender, RoutedEventArgs e)
    {
        var win = new RecentProjectsWindow();
        await win.ShowDialog(this);

        if (!string.IsNullOrEmpty(win.SelectedProjectPath))
        {
            // Add to recent list and load
            var svc = new Services.RecentProjectsService();
            svc.AddRecentProject(win.SelectedProjectPath);

            await LoadProjectAsync(win.SelectedProjectPath);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  Empty Project Panel — button handlers
    // ═══════════════════════════════════════════════════════════

    private async void EmptyProjectAddFile_Click(object? sender, RoutedEventArgs e)
    {
        await ShowAddNewItemWindowAsync();
    }

    private void EmptyProjectOpenExplorer_Click(object? sender, RoutedEventArgs e)
    {
        var path = _projectPath ?? _viewModel.CurrentProjectPath;
        if (string.IsNullOrEmpty(path)) return;

        var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{dir}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Error opening explorer: {ex.Message}";
        }
    }



    #region Undo / Redo

    private void UndoButton_Click(object? sender, RoutedEventArgs e)
    {
        _insaitEditor?.Undo();
    }

    private void RedoButton_Click(object? sender, RoutedEventArgs e)
    {
        _insaitEditor?.Redo();
    }

    private void OnUndoRedoStateChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var undoBtn = this.FindControl<Button>("UndoButton");
            var redoBtn = this.FindControl<Button>("RedoButton");
            if (undoBtn != null && _insaitEditor != null)
            {
                undoBtn.IsEnabled = _insaitEditor.CanUndo;
                undoBtn.Opacity = _insaitEditor.CanUndo ? 1.0 : 0.5;
            }
            if (redoBtn != null && _insaitEditor != null)
            {
                redoBtn.IsEnabled = _insaitEditor.CanRedo;
                redoBtn.Opacity = _insaitEditor.CanRedo ? 1.0 : 0.5;
            }
        });
    }

    #endregion

    #region Window Controls

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2)
            {
                ToggleMaximize();
            }
            else
            {
                BeginMoveDrag(e);
            }
        }
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void NewWindowButton_Click(object? sender, RoutedEventArgs e)
    {
        // Open a new Welcome window so the user can choose a project
        var welcome = new WelcomeWindow();
        welcome.Show();
    }

    private void RestartButton_Click(object? sender, RoutedEventArgs e)
    {
        // Restart: launch a new process then close this one
        var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrEmpty(exe))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe)
            {
                UseShellExecute = true
            });
        }
        Close();
    }

    private void UserAgreementButton_Click(object? sender, RoutedEventArgs e)
    {
        new UserAgreementWindow().ShowDialog(this);
    }

    private void MaximizeButton_Click(object? sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void ToggleMaximize()
    {
        if (_isMaximized)
        {
            WindowState = WindowState.Normal;
            Position = _restorePosition;
            Width = _restoreSize.Width;
            Height = _restoreSize.Height;
            _isMaximized = false;
        }
        else
        {
            _restorePosition = Position;
            _restoreSize = new Size(Width, Height);
            WindowState = WindowState.Maximized;
            _isMaximized = true;
        }
    }

    private async void CloseButton_Click(object? sender, RoutedEventArgs e)
    {
        await TryCloseWindowAsync();
    }

    private async Task TryCloseWindowAsync()
    {
        // Check for unsaved changes
        var unsavedTabs = _viewModel.Tabs.Where(t => t.IsDirty).ToList();

        if (unsavedTabs.Count > 0)
        {
            var result = await ShowSaveAllConfirmationDialogAsync(unsavedTabs.Count);

            if (result == SaveConfirmationResult.Save)
            {
                // Save all before closing
                await SaveAllFilesAsync();
            }
            else if (result == SaveConfirmationResult.Cancel)
            {
                // Don't close the window
                return;
            }
            // If result is DontSave, continue closing without saving
        }

        Close();
    }

    private async Task<SaveConfirmationResult> ShowSaveAllConfirmationDialogAsync(int unsavedCount)
    {
        var dialog = new Window
        {
            Title = "Unsaved Changes",
            Width = 450,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.BorderOnly
        };

        var result = SaveConfirmationResult.Cancel;

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(20)
        };

        var messageText = new TextBlock
        {
            Text = $"You have {unsavedCount} unsaved file(s). Do you want to save changes before closing?",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        Grid.SetRow(messageText, 0);

        var buttonPanel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10
        };
        Grid.SetRow(buttonPanel, 1);

        var saveButton = new Button { Content = "Save All", Width = 90 };
        saveButton.Click += (s, e) => { result = SaveConfirmationResult.Save; dialog.Close(); };

        var dontSaveButton = new Button { Content = "Don't Save", Width = 100 };
        dontSaveButton.Click += (s, e) => { result = SaveConfirmationResult.DontSave; dialog.Close(); };

        var cancelButton = new Button { Content = "Cancel", Width = 80 };
        cancelButton.Click += (s, e) => { result = SaveConfirmationResult.Cancel; dialog.Close(); };

        buttonPanel.Children.Add(saveButton);
        buttonPanel.Children.Add(dontSaveButton);
        buttonPanel.Children.Add(cancelButton);

        grid.Children.Add(messageText);
        grid.Children.Add(buttonPanel);

        dialog.Content = grid;

        await dialog.ShowDialog(this);

        return result;
    }

    #endregion

    #region Menu Handlers

    private void MainMenu_Click(object? sender, RoutedEventArgs e)
    {
        var menuWindow = new MenuWindow(this);
        menuWindow.Show(this);
    }

    /// <summary>
    /// Execute menu action from MenuWindow.
    /// </summary>
    public async Task ExecuteMenuAction(string action)
    {
        switch (action)
        {
            // Solution & Project actions
            case "NewSolution":
                await CreateNewSolutionAsync();
                break;
            case "NewProject":
                {
                    var currentSolutionForProject = FindSolutionFile();
                    System.Diagnostics.Debug.WriteLine($"NewProject: currentSolutionForProject before dialog: '{currentSolutionForProject}'");
                    var projectWindow = new NewProjectWindow(currentSolutionForProject);
                    var projectResult = await projectWindow.ShowDialog<string?>(this);
                    System.Diagnostics.Debug.WriteLine($"NewProject: projectResult: '{projectResult}'");
                    if (!string.IsNullOrEmpty(projectResult))
                    {
                        // NewProjectWindow now only creates image projects (.axaml files)
                        if (projectResult.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase) ||
                            projectResult.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                        {
                            await OpenImageProjectPathAsync(projectResult);
                        }
                    }
                }
                break;
            case "NewImageProject":
                {
                    var win = new NewProjectWindow();
                    var result = await win.ShowDialog<string?>(this);
                    if (!string.IsNullOrEmpty(result))
                    {
                        if (result.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase) ||
                            result.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                        {
                            await OpenImageProjectPathAsync(result);
                        }
                    }
                }
                break;
            case "OpenImageProject":
                await OpenImageProjectAsync();
                break;
            case "OpenRecentProjects":
                RecentProjects_Click(this, new RoutedEventArgs());
                break;
            case "AddProjectToSolution":
                await AddNewProjectToSolutionAsync();
                break;
            case "OpenSolution":
                await OpenSolutionAsync();
                break;

            // File actions
            case "NewFile":
                await CreateNewFileAsync();
                break;
            case "AddNewItem":
                AddNewItem_Click(this, new RoutedEventArgs());
                break;
            case "OpenFile":
                await OpenNewFileAsync();
                break;
            case "OpenFolder":
                await OpenFolderAsync();
                break;
            case "Save":
                await SaveCurrentFileAsync();
                break;
            case "SaveAs":
                await SaveCurrentFileAsAsync();
                break;
            case "SaveAll":
                await SaveAllFilesAsync();
                break;
            case "Exit":
                Close();
                break;



            // Edit actions
            case "Undo":
                _insaitEditor?.Undo();
                break;
            case "Redo":
                _insaitEditor?.Redo();
                break;
            case "Find":
                _insaitEditor?.Find();
                break;
            case "Replace":
                _insaitEditor?.Replace();
                break;
            case "FindInFiles":
                _searchTabIsFiles = false;
                EnsureSidePanelVisible();
                SwitchSidePanel("explorer");
                ToggleExplorerSearch(open: true);
                UpdateSearchTabUI();
                this.FindControl<TextBox>("ContentSearchInputBox")?.Focus();
                break;
            case "FormatDocument":
                _insaitEditor?.FormatDocument();
                break;
            case "ToggleComment":
                // TODO: Implement toggle comment
                break;
 
            case "PreviewAxaml":
                await OpenAxamlPreviewAsync();
                break;
            case "OpenLivePreview":
                RunImage_Click(this, new RoutedEventArgs());
                break;
            case "RenderPng":
                RenderPng_Click(this, new RoutedEventArgs());
                break;
            case "OpenPreviewPanel":
                SwitchToolWindowPanel("build");
                EnsureBottomPanelVisible();
                break;
            case "OpenExportPanel":
                SwitchToolWindowPanel("run");
                EnsureBottomPanelVisible();
                break;
            case "OpenLastExportedImage":
                OpenLastExportedImage_Click(this, new RoutedEventArgs());
                break;
            case "OpenLastExportFolder":
                OpenLastExportFolder_Click(this, new RoutedEventArgs());
                break;

            // View actions
            case "ToggleAI":
            case "ToggleRightPanel":
                ToggleAIPanel();
                break;
            case "ToggleLeftPanel":
                ToggleLeftPanel();
                break;
            case "ToggleBottomPanel":
                ToggleBottomPanel();
                break;
            case "ToggleZenMode":
                ToggleZenMode();
                break;
            case "ShowExplorer":
                ToggleSidePanel("explorer");
                break;
            case "ShowSearch":
                _searchTabIsFiles = true;
                EnsureSidePanelVisible();
                SwitchSidePanel("explorer");
                ToggleExplorerSearch(open: true);
                UpdateSearchTabUI();
                this.FindControl<TextBox>("SearchInputBox")?.Focus();
                break;
            case "ShowSourceControl":
                await OpenGitWindowAsync();
                break;
            case "ShowTerminal":
                SwitchToolWindowPanel("terminal");
                EnsureBottomPanelVisible();
                break;
            case "NewTerminal":
                _terminalControl?.OpenExternalTerminal(title: "Insait Edit ImageCreator — Terminal");
                _viewModel.StatusText = LocalizationService.Get("Menu.NewTerminal");
                break;
            case "ShowProblems":
                SwitchToolWindowPanel("problems");
                break;
            case "ShowBuildOutput":
                SwitchToolWindowPanel("build");
                break;
            case "ShowRunOutput":
                SwitchToolWindowPanel("run");
                break;
            case "ShowDebugConsole":
                SwitchToolWindowPanel("problems");
                break;
            case "Minimize":
                WindowState = WindowState.Minimized;
                break;
            case "ToggleMaximize":
                ToggleMaximize();
                break;

            // Build actions
            case "Build":
                await BuildProjectAsync();
                break;
            case "Rebuild":
                await RebuildProjectAsync();
                break;
            case "Analyze":
                await AnalyzeProjectAsync();
                break;
            case "Clean":
                await CleanProjectAsync();
                break;
            case "Stop":
                StopRunningProcess();
                break;


            // Tools actions
            case "OpenTerminal":
                SwitchToolWindowPanel("terminal");
                EnsureBottomPanelVisible();
                break;
            case "RefreshFileTree":
                RefreshFileTree();
                break;
            case "OpenSettings":
                // TODO: Implement settings
                break;
            case "OpenTheme":
                // TODO: Implement theme selector
                break;
            case "OpenKeyboardShortcuts":
                // TODO: Implement keyboard shortcuts
                break;

            // Help actions
            case "OpenDocumentation":
                // TODO: Implement documentation
                break;
            case "GettingStarted":
                // TODO: Implement getting started
                break;
            case "ShowKeyboardShortcuts":
                // TODO: Implement keyboard shortcuts
                break;
            case "ReportIssue":
                // TODO: Implement report issue
                break;
            case "FeatureRequest":
                // TODO: Implement feature request
                break;
            case "ShowAbout":
                ShowAboutDialog();
                break;
            case "Aicomplaint":
                new AicomplaintWindow().ShowDialog(this);
                break;
            case "CheckForUpdates":
                // TODO: Implement check for updates
                break;
        }
    }

    private async Task OpenFolderAsync()
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Open Folder",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            var folder = folders[0];
            _projectPath = folder.Path.LocalPath;
            LoadProject(_projectPath);
            UpdateTitle();
        }
    }

    private void RefreshFileTree()
        => _ = RefreshFileTreeAsync();

    private async Task RefreshFileTreeAsync()
    {
        if (!_isFileTreeServiceActive)
            return;

        var workspaceRoot = GetWorkspaceRootDirectory();
        if (!string.IsNullOrEmpty(workspaceRoot) && !Directory.Exists(workspaceRoot))
        {
            ClearWorkspaceState("Workspace is empty. Create a new project or solution.");
            ReloadOpenTabsFromDisk();
            return;
        }

        if (!string.IsNullOrEmpty(_projectPath))
        {
            // Use the ViewModel's RefreshFileTree method which preserves expanded state
            if (!string.IsNullOrEmpty(_viewModel.CurrentProjectPath))
            {
                await _viewModel.RefreshFileTreeAsync();
            }
            else
            {
                await _viewModel.LoadProjectFolderAsync(_projectPath);
            }

            await Dispatcher.UIThread.InvokeAsync(UpdatePrimaryImageProjectFileMarkers);
        }

        // Reload all open editor tabs whose files changed on disk
        ReloadOpenTabsFromDisk();
    }

    /// <summary>
    /// Reloads all open editor tabs from disk.
    /// Tabs that are not dirty are silently reloaded if their on-disk content differs.
    /// The active tab's content is also pushed to the Insait Code Editor when updated.
    /// </summary>
    private void ReloadOpenTabsFromDisk()
    {
        bool activeTabReloaded = false;
        bool activeTabClosed = false;
        var closedTabs = new List<string>();

        foreach (var tab in _viewModel.Tabs.ToList())
        {
            if (string.IsNullOrEmpty(tab.FilePath))
                continue;

            if (!File.Exists(tab.FilePath))
            {
                if (tab.IsDirty)
                    continue;

                var wasActive = tab == _viewModel.ActiveTab;
                closedTabs.Add(tab.FileName);
                _viewModel.CloseTab(tab);

                if (wasActive)
                    activeTabClosed = true;

                continue;
            }

            // Skip dirty tabs — the user has unsaved changes we must not overwrite
            if (tab.IsDirty)
                continue;

            try
            {
                var fileData = ReadFileWithMetadata(tab.FilePath);
                var newContent = fileData.Content;

                tab.EncodingKind = fileData.EncodingKind;
                tab.LineEnding = fileData.LineEnding;
                tab.UsesTabs = fileData.UsesTabs;
                tab.IndentSize = fileData.IndentSize;

                // Normalize line endings for fair comparison (editor stores \n only)
                var normalizedNew = newContent.Replace("\r\n", "\n").Replace("\r", "\n");
                var normalizedCur = tab.Content.Replace("\r\n", "\n").Replace("\r", "\n");
                if (string.Equals(normalizedNew, normalizedCur, StringComparison.Ordinal))
                    continue;

                tab.Content = normalizedNew;
                tab.IsDirty = false;

                if (tab == _viewModel.ActiveTab)
                    activeTabReloaded = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ReloadOpenTabsFromDisk: could not read {tab.FilePath}: {ex.Message}");
            }
        }

        if (closedTabs.Count > 0)
        {
            _viewModel.StatusText = closedTabs.Count == 1
                ? $"Closed removed file tab: {closedTabs[0]}"
                : $"Closed {closedTabs.Count} tabs for files removed by Git";
        }

        if (_insaitEditor != null && activeTabClosed)
        {
            if (_viewModel.ActiveTab != null)
                ShowTabInEditor(_viewModel.ActiveTab);
            else
                _insaitEditor.SetContent("", "plaintext");

            UpdateEditorStatusBar();
            UpdateWelcomeScreenVisibility();
        }

        // Push the reloaded content into the editor if the active tab was updated
        if (activeTabReloaded && _viewModel.ActiveTab != null && _insaitEditor != null)
        {
            _insaitEditor.SetContent(_viewModel.ActiveTab.Content, _viewModel.ActiveTab.Language, preserveCursor: true);
            _viewModel.StatusText = $"Reloaded from disk: {_viewModel.ActiveTab.FileName}";
            UpdateEditorStatusBar();
        }
    }

    private void ShowAboutDialog()
    {
        new AboutWindow().ShowDialog(this);
    }

    #endregion

    #region Sidebar Handlers

    private AccountPanelControl? _accountPanelControl;
    private string _currentSidePanel = "explorer";
    private GitWindow? _gitWindow;

    private void Explorer_Click(object? sender, RoutedEventArgs e)
    {
        ToggleSidePanel("explorer");
    }

    /// <summary>
    /// Toggles the side panel: if the requested panel is already showing, hide the whole side panel;
    /// otherwise show it (if hidden) and switch to the requested panel.
    /// </summary>
    private void ToggleSidePanel(string panelName)
    {
        bool isSamePanel = _currentSidePanel == panelName && _leftPanelVisible;

        if (isSamePanel)
        {
            // Same panel clicked again → collapse
            SnapshotSizes();
            ApplyLeftPanel(false);
        }
        else
        {
            // Different panel, or panel was hidden → show and switch
            ApplyLeftPanel(true);
            SwitchSidePanel(panelName);
            if (panelName == "explorer")
                ToggleExplorerSearch(open: false);
        }
    }

    /// <summary>Ensures the side panel container is visible (restores if collapsed).</summary>
    private void EnsureSidePanelVisible()
    {
        if (!_leftPanelVisible) ApplyLeftPanel(true);
    }

    private void Search_Click(object? sender, RoutedEventArgs e)
    {
        // Switch to explorer and toggle the search bar
        EnsureSidePanelVisible();
        SwitchSidePanel("explorer");
        ToggleExplorerSearch(open: true);
    }

    private void ExplorerSearchToggle_Click(object? sender, RoutedEventArgs e)
    {
        var searchBar = this.FindControl<Border>("ExplorerSearchBar");
        if (searchBar == null) return;
        ToggleExplorerSearch(open: !searchBar.IsVisible);
    }

    private void ToggleExplorerSearch(bool open)
    {
        var searchBar = this.FindControl<Border>("ExplorerSearchBar");
        var resultsScroll = this.FindControl<ScrollViewer>("SearchResultsScrollViewer");
        if (searchBar == null) return;

        searchBar.IsVisible = open;
        if (resultsScroll != null) resultsScroll.IsVisible = open;

        if (open)
        {
            UpdateSearchScopeCombos();
            UpdateSearchTabUI();
            if (_searchTabIsFiles)
                this.FindControl<TextBox>("SearchInputBox")?.Focus();
            else
                this.FindControl<TextBox>("ContentSearchInputBox")?.Focus();
        }
        else
        {
            ClearSearchResults();
        }
    }

    private void SwitchSidePanel(string panelName)
    {
        _currentSidePanel = panelName;

        // Get all panels
        var explorerPanel = this.FindControl<Grid>("ExplorerPanel");
        var accountPanel = this.FindControl<Border>("AccountSidePanel");
        var settingsPanel = this.FindControl<Border>("SettingsSidePanel");

        // Get all sidebar buttons
        var explorerButton = this.FindControl<Button>("ExplorerButton");
        var gitButton = this.FindControl<Button>("GitButton");
        var accountButton = this.FindControl<Button>("AccountButton");
        var settingsButton = this.FindControl<Button>("SettingsButton");

        // Hide all panels
        if (explorerPanel != null) explorerPanel.IsVisible = false;
        if (accountPanel != null) accountPanel.IsVisible = false;
        if (settingsPanel != null) settingsPanel.IsVisible = false;

        // Remove active class from all buttons
        explorerButton?.Classes.Remove("active");
        gitButton?.Classes.Remove("active");
        accountButton?.Classes.Remove("active");
        settingsButton?.Classes.Remove("active");

        // Show selected panel and activate button
        switch (panelName)
        {
            case "explorer":
                if (explorerPanel != null) explorerPanel.IsVisible = true;
                explorerButton?.Classes.Add("active");
                break;
            case "account":
                if (accountPanel != null) accountPanel.IsVisible = true;
                accountButton?.Classes.Add("active");
                break;
            case "settings":
                if (settingsPanel != null) settingsPanel.IsVisible = true;
                settingsButton?.Classes.Add("active");
                break;
        }
    }

    private async void ImageEditor_Click(object? sender, RoutedEventArgs e)
    {
        await OpenImageEditorWindowAsync();
    }

    private async Task OpenImageEditorWindowAsync()
    {
        var tab = _viewModel.ActiveTab;
        if (tab == null || string.IsNullOrEmpty(tab.FilePath))
        {
            _viewModel.StatusText = "Image Editor: No file selected";
            return;
        }

        var axamlFile = tab.FilePath;
        var pngFile = Path.ChangeExtension(axamlFile, ".png");

        string? imagePath = null;
        if (File.Exists(pngFile))
        {
            imagePath = pngFile;
        }
        else
        {
            var parentDir = Path.GetDirectoryName(axamlFile);
            if (!string.IsNullOrEmpty(parentDir))
            {
                var pngFiles = Directory.GetFiles(parentDir, "*.png");
                if (pngFiles.Length > 0)
                {
                    imagePath = pngFiles[0];
                }
            }
        }

        if (string.IsNullOrEmpty(imagePath))
        {
            _viewModel.StatusText = "Image Editor: No PNG found. Render PNG first.";
            return;
        }

        var editorWindow = new ImageEditorWindow(imagePath);
        editorWindow.Show();
    }

    private void OpenImageEditorFromContextMenu(string pngPath)
    {
        if (!File.Exists(pngPath))
        {
            _viewModel.StatusText = $"Image Editor: File not found - {pngPath}";
            return;
        }

        var editorWindow = new ImageEditorWindow(pngPath);
        editorWindow.Show();
    }

    private async void Git_Click(object? sender, RoutedEventArgs e)
    {
        await OpenGitWindowAsync();
    }

    private async void GitBranch_Click(object? sender, RoutedEventArgs e)
    {
        await OpenGitWindowAsync();
    }

    private async Task OpenGitWindowAsync()
    {
        // Always work against the project folder — never a file path.
        // Resolve from _projectPath, the active tab, or the first item in the file tree.
        var projectFolder = ResolveImageProjectFolder();

        // Collect all project paths from the solution
        var allProjects = CollectAllProjectPaths();

        if (_gitWindow == null || !_gitWindow.IsVisible)
        {
            _gitWindow = new GitWindow();
            _gitWindow.FileOpenRequested += (_, filePath) => OpenFileInEditor(filePath);
            _gitWindow.WorkspaceRefreshRequested += GitWindow_WorkspaceRefreshRequested;
            await _gitWindow.InitializeAsync(projectFolder, allProjects);
            _gitWindow.Show();
        }
        else
        {
            // Re-bind to the current project folder in case the user switched projects.
            await _gitWindow.InitializeAsync(projectFolder, allProjects);
            _gitWindow.Activate();
        }

        // Update the branch text in the status bar after git window is opened
        await UpdateGitBranchTextAsync();
    }

    /// <summary>
    /// Returns the most likely "project folder" for the currently loaded image
    /// project: the directory that contains the active AXAML or, failing that,
    /// the directory derived from the current workspace path.
    /// </summary>
    private string? ResolveImageProjectFolder()
    {
        var workspaceRoot = !string.IsNullOrWhiteSpace(_viewModel.CurrentProjectPath)
            ? GetProjectDirectory(_viewModel.CurrentProjectPath)
            : !string.IsNullOrWhiteSpace(_projectPath)
                ? GetProjectDirectory(_projectPath)
                : null;

        // 1) Prefer the directory of the currently active file, but only when
        //    that file still belongs to the current workspace. This avoids
        //    reusing a tab from a previously opened recent project.
        var activePath = _viewModel.ActiveTab?.FilePath;
        if (!string.IsNullOrEmpty(activePath) && File.Exists(activePath))
        {
            var activeDirectory = Path.GetDirectoryName(activePath);
            if (!string.IsNullOrEmpty(activeDirectory) && Directory.Exists(activeDirectory))
            {
                var belongsToWorkspace = string.IsNullOrWhiteSpace(workspaceRoot)
                    || PathsEqual(activeDirectory, workspaceRoot)
                    || IsPathInsideDirectory(activeDirectory, workspaceRoot);

                if (belongsToWorkspace)
                    return activeDirectory;
            }
        }

        // 2) Otherwise — derive from the current workspace path.
        if (!string.IsNullOrWhiteSpace(workspaceRoot) && Directory.Exists(workspaceRoot))
            return workspaceRoot;

        // 3) Last resort — the root file-tree item.
        if (_viewModel.FileTreeItems.Count > 0)
        {
            var root = _viewModel.FileTreeItems[0].FullPath;
            if (!string.IsNullOrEmpty(root) && Directory.Exists(root)) return root;
        }

        return null;
    }

    /// <summary>
    /// Updates the Git branch name displayed in the status bar.
    /// </summary>
    private async Task UpdateGitBranchTextAsync()
    {
        try
        {
            if (string.IsNullOrEmpty(_projectPath)) return;

            var gitService = new Services.GitService();
            var projectDir = GetProjectDirectory(_projectPath);
            if (string.IsNullOrEmpty(projectDir)) return;

            var repoRoot = await gitService.FindRepositoryRootAsync(projectDir);
            if (repoRoot == null) return;

            gitService.RepositoryPath = repoRoot;
            var branch = await gitService.GetCurrentBranchAsync();

            var branchText = this.FindControl<TextBlock>("GitBranchText");
            if (branchText != null && !string.IsNullOrWhiteSpace(branch))
                branchText.Text = branch;
        }
        catch
        {
            // Silently ignore — status bar branch is best-effort
        }
    }

    private void GitWindow_WorkspaceRefreshRequested(object? sender, EventArgs e)
    {
        _ = RefreshFileTreeAsync();
        _ = UpdateGitBranchTextAsync();
    }

    private List<string> CollectAllProjectPaths()
    {
        var paths = new List<string>();
        foreach (var item in _viewModel.FileTreeItems)
            CollectProjects(item, paths);
        return paths;
    }

    private static void CollectProjects(Models.FileTreeItem item, List<string> paths)
    {
        if (item.ItemType is Models.FileTreeItemType.Project)
            paths.Add(item.FullPath);
        foreach (var child in item.Children)
            CollectProjects(child, paths);
    }

    private void Debug_Click(object? sender, RoutedEventArgs e)
    {
        // Debug panel removed
    }


    private async void GitStatus_Click(object? sender, RoutedEventArgs e)
    {
        await ShowGitStatusDialog();
    }

    private async Task ShowGitStatusDialog()
    {
        var gitService = new GitService();

        // Перевірка чи Git встановлений
        var isGitInstalled = await gitService.IsGitInstalledAsync();

        if (!isGitInstalled)
        {
            await ShowGitNotInstalledDialog();
            return;
        }

        // Перевірка стану репозиторію
        if (string.IsNullOrEmpty(_projectPath))
        {
            await ShowNoProjectOpenedDialog();
            return;
        }

        // Отримуємо директорію проекту (якщо _projectPath - це файл, беремо його директорію)
        var projectDirectory = GetProjectDirectory(_projectPath);

        if (string.IsNullOrEmpty(projectDirectory) || !Directory.Exists(projectDirectory))
        {
            await ShowNoProjectOpenedDialog();
            return;
        }

        var gitStatusResult = await CheckGitRepositoryStatus(projectDirectory);
        await ShowGitStatusResultDialog(gitStatusResult);
    }

    /// <summary>
    /// Отримує директорію проекту з шляху (може бути файл або папка)
    /// </summary>
    private string? GetProjectDirectory(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        // Якщо це файл (має розширення типу .csproj, .sln, тощо), беремо його директорію
        if (File.Exists(path))
        {
            return Path.GetDirectoryName(path);
        }

        // Якщо це директорія, повертаємо як є
        if (Directory.Exists(path))
        {
            return path;
        }

        // Спробуємо отримати директорію
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            return directory;
        }

        return null;
    }

    private async Task<GitRepositoryCheckResult> CheckGitRepositoryStatus(string path)
    {
        var result = new GitRepositoryCheckResult { Path = path };
        var gitPath = Path.Combine(path, ".git");

        // Перевірка існування .git директорії
        if (!Directory.Exists(gitPath))
        {
            result.Status = GitRepoStatus.NotInitialized;
            result.Message = "Git репозиторій не ініціалізований";
            return result;
        }

        // Перевірка чи це справжня директорія Git
        var gitService = new GitService(path);
        var statusResult = await gitService.GetStatusAsync();

        // Спробувати виконати команду git status для перевірки цілісності
        try
        {
            var testResult = await RunGitCommandAsync("status", path);
            if (testResult.ExitCode != 0)
            {
                if (testResult.Error.Contains("fatal") || testResult.Error.Contains("corrupt"))
                {
                    result.Status = GitRepoStatus.Corrupted;
                    result.Message = $"Git репозиторій пошкоджений: {testResult.Error}";
                    return result;
                }
            }

            result.Status = GitRepoStatus.Healthy;
            result.Message = $"Git репозиторій OK. Гілка: {statusResult.CurrentBranch}";
            result.BranchName = statusResult.CurrentBranch;
            result.ChangesCount = statusResult.TotalChanges;
        }
        catch (Exception ex)
        {
            result.Status = GitRepoStatus.Corrupted;
            result.Message = $"Помилка перевірки Git: {ex.Message}";
        }

        return result;
    }

    private async Task<(int ExitCode, string Output, string Error)> RunGitCommandAsync(string arguments, string workingDirectory)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = workingDirectory
            };

            using var process = new Process { StartInfo = startInfo };
            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            return (process.ExitCode, output, error);
        }
        catch (Exception ex)
        {
            return (-1, "", ex.Message);
        }
    }

    private async Task ShowGitNotInstalledDialog()
    {
        var dialog = new Window
        {
            Title = "Git Status",
            Width = 450,
            Height = 250,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.None,
            Background = Avalonia.Media.Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }
        };

        var mainGrid = new Grid { RowDefinitions = RowDefinitions.Parse("*,Auto") };

        var content = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(24),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        content.Children.Add(new TextBlock
        {
            Text = "⚠️",
            FontSize = 48,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center
        });

        content.Children.Add(new TextBlock
        {
            Text = "Git не встановлений",
            FontSize = 18,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = Avalonia.Media.Brushes.White
        });

        content.Children.Add(new TextBlock
        {
            Text = "Для роботи з Git необхідно встановити Git.\nЗавантажте з https://git-scm.com/",
            FontSize = 13,
            TextAlignment = Avalonia.Media.TextAlignment.Center,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#9399B2"))
        });

        Grid.SetRow(content, 0);
        mainGrid.Children.Add(content);

        var buttonPanel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Spacing = 12,
            Margin = new Thickness(0, 0, 0, 20)
        };

        var closeButton = new Button
        {
            Content = "Закрити",
            Width = 100,
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            Foreground = Avalonia.Media.Brushes.White
        };
        closeButton.Click += (s, e) => dialog.Close();
        buttonPanel.Children.Add(closeButton);

        Grid.SetRow(buttonPanel, 1);
        mainGrid.Children.Add(buttonPanel);

        var border = new Border
        {
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
            BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = mainGrid
        };

        dialog.Content = border;
        await dialog.ShowDialog(this);
    }

    private async Task ShowNoProjectOpenedDialog()
    {
        var dialog = new Window
        {
            Title = "Git Status",
            Width = 400,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.None,
            Background = Avalonia.Media.Brushes.Transparent
        };

        var content = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(24),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        content.Children.Add(new TextBlock
        {
            Text = "📂",
            FontSize = 40,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center
        });

        content.Children.Add(new TextBlock
        {
            Text = "Немає відкритого проекту",
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = Avalonia.Media.Brushes.White
        });

        var closeButton = new Button
        {
            Content = "Закрити",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Width = 100,
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            Foreground = Avalonia.Media.Brushes.White
        };
        closeButton.Click += (s, e) => dialog.Close();
        content.Children.Add(closeButton);

        dialog.Content = new Border
        {
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
            BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = content
        };

        await dialog.ShowDialog(this);
    }

    private async Task ShowGitStatusResultDialog(GitRepositoryCheckResult result)
    {
        var dialog = new Window
        {
            Title = "Git Status",
            Width = 500,
            Height = 380,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.None,
            Background = Avalonia.Media.Brushes.Transparent
        };

        var mainGrid = new Grid { RowDefinitions = RowDefinitions.Parse("*,Auto") };

        var content = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(24),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        // Іконка та статус
        var statusIcon = result.Status switch
        {
            GitRepoStatus.Healthy => "✅",
            GitRepoStatus.NotInitialized => "📁",
            GitRepoStatus.Corrupted => "⚠️",
            _ => "❓"
        };

        var statusColor = result.Status switch
        {
            GitRepoStatus.Healthy => "#A6E3A1",
            GitRepoStatus.NotInitialized => "#89B4FA",
            GitRepoStatus.Corrupted => "#F38BA8",
            _ => "#9399B2"
        };

        content.Children.Add(new TextBlock
        {
            Text = statusIcon,
            FontSize = 48,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center
        });

        var statusTitle = result.Status switch
        {
            GitRepoStatus.Healthy => "Git репозиторій OK",
            GitRepoStatus.NotInitialized => "Git не ініціалізований",
            GitRepoStatus.Corrupted => "Git репозиторій пошкоджений",
            _ => "Невідомий статус"
        };

        content.Children.Add(new TextBlock
        {
            Text = statusTitle,
            FontSize = 18,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(statusColor))
        });

        content.Children.Add(new TextBlock
        {
            Text = result.Message,
            FontSize = 13,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            TextAlignment = Avalonia.Media.TextAlignment.Center,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#9399B2"))
        });

        if (result.Status == GitRepoStatus.Healthy && result.ChangesCount > 0)
        {
            content.Children.Add(new TextBlock
            {
                Text = $"Змін: {result.ChangesCount}",
                FontSize = 13,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FAB387"))
            });
        }

        Grid.SetRow(content, 0);
        mainGrid.Children.Add(content);

        // Кнопки
        var buttonPanel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Spacing = 12,
            Margin = new Thickness(0, 0, 0, 20)
        };

        if (result.Status == GitRepoStatus.NotInitialized)
        {
            var initButton = new Button
            {
                Content = "🔧 Ініціалізувати Git",
                Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#89B4FA")),
                Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(16, 10)
            };
            initButton.Click += async (s, e) =>
            {
                dialog.Close();
                await InitializeGitRepository(result.Path);
            };
            buttonPanel.Children.Add(initButton);
        }
        else if (result.Status == GitRepoStatus.Corrupted)
        {
            var repairButton = new Button
            {
                Content = "🔧 Спробувати відновити",
                Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FAB387")),
                Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(16, 10)
            };
            repairButton.Click += async (s, e) =>
            {
                dialog.Close();
                await RepairGitRepository(result.Path);
            };
            buttonPanel.Children.Add(repairButton);

            var reinitButton = new Button
            {
                Content = "🗑️ Видалити та створити новий",
                Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F38BA8")),
                Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(16, 10)
            };
            reinitButton.Click += async (s, e) =>
            {
                dialog.Close();
                await ReinitializeGitRepository(result.Path);
            };
            buttonPanel.Children.Add(reinitButton);
        }

        var closeButton = new Button
        {
            Content = "Закрити",
            Width = 100,
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            Foreground = Avalonia.Media.Brushes.White,
            Padding = new Thickness(16, 10)
        };
        closeButton.Click += (s, e) => dialog.Close();
        buttonPanel.Children.Add(closeButton);

        Grid.SetRow(buttonPanel, 1);
        mainGrid.Children.Add(buttonPanel);

        dialog.Content = new Border
        {
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
            BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = mainGrid
        };

        // Оновлюємо індикатор
        UpdateGitStatusIndicator(result.Status);

        await dialog.ShowDialog(this);
    }

    private async Task InitializeGitRepository(string path)
    {
        _viewModel.StatusText = "Ініціалізація Git репозиторію...";

        var gitSetupService = new ProjectCreationGitService();
        var result = await gitSetupService.EnsureRepositoryWithInitialCommitAsync(path);

        if (result.Success)
        {
            _viewModel.StatusText = "✅ Git репозиторій ініціалізовано, стартовий коміт створено!";
            UpdateGitStatusIndicator(GitRepoStatus.Healthy);

            // Оновлюємо Git вікно якщо воно відкрите
            if (_gitWindow != null && _gitWindow.IsVisible)
            {
                await _gitWindow.InitializeAsync(path);
            }
        }
        else
        {
            _viewModel.StatusText = $"❌ Помилка ініціалізації Git: {result.Error}";
        }
    }

    private async Task RepairGitRepository(string path)
    {
        _viewModel.StatusText = "Спроба відновлення Git репозиторію...";

        // Спробувати git fsck
        var fsckResult = await RunGitCommandAsync("fsck --full", path);

        if (fsckResult.ExitCode == 0 || !fsckResult.Error.Contains("fatal"))
        {
            // Спробувати git gc
            var gcResult = await RunGitCommandAsync("gc --prune=now", path);

            _viewModel.StatusText = "✅ Git репозиторій відновлено!";
            UpdateGitStatusIndicator(GitRepoStatus.Healthy);
        }
        else
        {
            _viewModel.StatusText = $"⚠️ Не вдалося відновити: {fsckResult.Error}";

            // Показати діалог з пропозицією переініціалізувати
            await ShowRepairFailedDialog(path);
        }
    }

    private async Task ShowRepairFailedDialog(string path)
    {
        var dialog = new Window
        {
            Title = "Відновлення не вдалося",
            Width = 450,
            Height = 250,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.None,
            Background = Avalonia.Media.Brushes.Transparent
        };

        var mainGrid = new Grid { RowDefinitions = RowDefinitions.Parse("*,Auto") };

        var content = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(24),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        content.Children.Add(new TextBlock
        {
            Text = "⚠️",
            FontSize = 40,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center
        });

        content.Children.Add(new TextBlock
        {
            Text = "Не вдалося відновити репозиторій",
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#F38BA8"))
        });

        content.Children.Add(new TextBlock
        {
            Text = "Бажаєте видалити пошкоджений Git та створити новий?",
            FontSize = 13,
            TextAlignment = Avalonia.Media.TextAlignment.Center,
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#9399B2"))
        });

        Grid.SetRow(content, 0);
        mainGrid.Children.Add(content);

        var buttonPanel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Spacing = 12,
            Margin = new Thickness(0, 0, 0, 20)
        };

        var reinitButton = new Button
        {
            Content = "Так, переініціалізувати",
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#FAB387")),
            Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
            FontWeight = FontWeight.SemiBold,
            Padding = new Thickness(16, 10)
        };
        reinitButton.Click += async (s, e) =>
        {
            dialog.Close();
            await ReinitializeGitRepository(path);
        };
        buttonPanel.Children.Add(reinitButton);

        var cancelButton = new Button
        {
            Content = "Скасувати",
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            Foreground = Avalonia.Media.Brushes.White,
            Padding = new Thickness(16, 10)
        };
        cancelButton.Click += (s, e) => dialog.Close();
        buttonPanel.Children.Add(cancelButton);

        Grid.SetRow(buttonPanel, 1);
        mainGrid.Children.Add(buttonPanel);

        dialog.Content = new Border
        {
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1E1E2E")),
            BorderBrush = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#3D3D4D")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = mainGrid
        };

        await dialog.ShowDialog(this);
    }

    private async Task ReinitializeGitRepository(string path)
    {
        _viewModel.StatusText = "Видалення пошкодженого Git...";

        var gitPath = Path.Combine(path, ".git");

        try
        {
            if (Directory.Exists(gitPath))
            {
                // Видаляємо .git директорію
                Directory.Delete(gitPath, true);
            }

            _viewModel.StatusText = "Ініціалізація нового Git репозиторію...";

            // Створюємо новий репозиторій
            await InitializeGitRepository(path);
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"❌ Помилка: {ex.Message}";
        }
    }

    private void UpdateGitStatusIndicator(GitRepoStatus status)
    {
        var indicator = this.FindControl<Border>("GitStatusIndicator");
        if (indicator == null) return;

        var color = status switch
        {
            GitRepoStatus.Healthy => "#A6E3A1",      // Зелений
            GitRepoStatus.NotInitialized => "#89B4FA", // Синій
            GitRepoStatus.Corrupted => "#F38BA8",    // Червоний
            _ => "#6C6C6C"                           // Сірий
        };

        indicator.Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(color));
    }

    private async void Account_Click(object? sender, RoutedEventArgs e)
    {
        EnsureSidePanelVisible();
        SwitchSidePanel("account");

        // Initialize Account panel if not done yet
        if (_accountPanelControl == null)
        {
            InitializeAccountPanel();
        }

        // Refresh account data when panel is shown
        if (_accountPanelControl != null)
        {
            await _accountPanelControl.InitializeAsync();
        }
    }

    private SettingsPanelControl? _settingsPanelControl;

    private void Settings_Click(object? sender, RoutedEventArgs e)
    {
        // Initialize Settings panel if not done yet (BEFORE switching)
        if (_settingsPanelControl == null)
        {
            InitializeSettingsPanel();
        }

        EnsureSidePanelVisible();
        SwitchSidePanel("settings");

        // Reload settings each time panel is shown
        _settingsPanelControl?.LoadSettings();
    }

    private void InitializeSettingsPanel()
    {
        var settingsPanelContainer = this.FindControl<Border>("SettingsSidePanel");
        if (settingsPanelContainer == null) return;

        _settingsPanelControl = new SettingsPanelControl();

        // Subscribe to events
        _settingsPanelControl.StatusChanged += (s, status) =>
        {
            _viewModel.StatusText = status;
        };

        _settingsPanelControl.SettingsSaved += (_, _) => { };

        // Add to container
        settingsPanelContainer.Child = _settingsPanelControl;
    }

    // ─────────────────────────────────────────────────────────────
    //  Search Panel — Find Files & Find in Files
    // ─────────────────────────────────────────────────────────────

    private bool _searchTabIsFiles = true; // true = Find Files, false = Find in Files
    private readonly ObservableCollection<Control> _searchResults = new();
    private long _searchRequestId;

    private sealed class SearchResultEntry
    {
        public string FilePath { get; init; } = string.Empty;
        public string? LineText { get; init; }
        public int LineNumber { get; init; }
    }

    private sealed class ContentSearchSnapshot
    {
        public List<SearchResultEntry> Entries { get; } = new();
        public int TotalMatches { get; set; }
        public int TotalFiles { get; set; }
    }

    private void InitializeSearchPanel()
    {
        // Tab toggle buttons
        var tabFilesBtn = this.FindControl<Button>("SearchTabFilesBtn");
        var tabContentBtn = this.FindControl<Button>("SearchTabContentBtn");

        if (tabFilesBtn != null)
            tabFilesBtn.Click += (_, _) => { _searchTabIsFiles = true; UpdateSearchTabUI(); };
        if (tabContentBtn != null)
            tabContentBtn.Click += (_, _) => { _searchTabIsFiles = false; UpdateSearchTabUI(); };

        // File-name search: press Enter or click button
        var searchBox = this.FindControl<TextBox>("SearchInputBox");
        if (searchBox != null)
            searchBox.KeyDown += async (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    await ExecuteFileNameSearchAsync();
                }
            };

        var searchFileBtn = this.FindControl<Button>("SearchFileNamesButton");
        if (searchFileBtn != null)
            searchFileBtn.Click += async (_, _) => await ExecuteFileNameSearchAsync();

        // Content search: press Enter or click button
        var contentBox = this.FindControl<TextBox>("ContentSearchInputBox");
        if (contentBox != null)
            contentBox.KeyDown += async (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    await ExecuteContentSearchAsync();
                }
            };

        var searchContentBtn = this.FindControl<Button>("SearchContentButton");
        if (searchContentBtn != null)
            searchContentBtn.Click += async (_, _) => await ExecuteContentSearchAsync();

        var resultsPanel = this.FindControl<ItemsControl>("SearchResultsPanel");
        if (resultsPanel != null)
            resultsPanel.ItemsSource = _searchResults;

        // Populate scope combos once
        UpdateSearchScopeCombos();

        // Show correct tab initially
        UpdateSearchTabUI();
    }

    private void UpdateSearchTabUI()
    {
        var filesBorder = this.FindControl<StackPanel>("FindFilesBorder");
        var contentBorder = this.FindControl<StackPanel>("FindContentBorder");
        if (filesBorder != null) filesBorder.IsVisible = _searchTabIsFiles;
        if (contentBorder != null) contentBorder.IsVisible = !_searchTabIsFiles;

        ClearSearchResults();
        SetSearchStatus("");
    }

    /// <summary>
    /// Populate the scope ComboBoxes with "Whole Solution" + one entry per project.
    /// Called when the search panel is opened for the first time and also on each search
    /// so the list is always fresh.
    /// </summary>
    private void UpdateSearchScopeCombos()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        var searchCombo = this.FindControl<ComboBox>("SearchScopeCombo");
        var contentCombo = this.FindControl<ComboBox>("ContentSearchScopeCombo");

        var projects = new List<(string Label, string Directory)>();
        foreach (var item in _viewModel.FileTreeItems)
            CollectProjectsFromTree(item, projects);

        // Store currently selected tags to restore after refresh
        var searchSelectedTag = searchCombo?.SelectedItem is ComboBoxItem sci ? sci.Tag?.ToString() : "solution";
        var contentSelectedTag = contentCombo?.SelectedItem is ComboBoxItem cci ? cci.Tag?.ToString() : "solution";

        if (searchCombo != null)
        {
            searchCombo.Items.Clear();
            searchCombo.Items.Add(new ComboBoxItem { Content = L("Search.WholeSolution"), Tag = "solution" });
            foreach (var (label, dir) in projects)
                searchCombo.Items.Add(new ComboBoxItem { Content = label, Tag = dir });
            SetComboSelection(searchCombo, searchSelectedTag ?? "solution");
        }

        if (contentCombo != null)
        {
            contentCombo.Items.Clear();
            contentCombo.Items.Add(new ComboBoxItem { Content = L("Search.WholeSolution"), Tag = "solution" });
            foreach (var (label, dir) in projects)
                contentCombo.Items.Add(new ComboBoxItem { Content = label, Tag = dir });
            SetComboSelection(contentCombo, contentSelectedTag ?? "solution");
        }
    }

    private static void SetComboSelection(ComboBox combo, string desiredTag)
    {
        ComboBoxItem? selectedComboItem = null;
        foreach (var item in combo.Items)
        {
            if (item is ComboBoxItem comboItem &&
                string.Equals(comboItem.Tag?.ToString(), desiredTag, StringComparison.OrdinalIgnoreCase))
            {
                selectedComboItem = comboItem;
                break;
            }
        }

        combo.SelectedItem = selectedComboItem ?? combo.Items.OfType<ComboBoxItem>().FirstOrDefault();
    }



    private static void CollectProjectsFromTree(FileTreeItem item,
        List<(string Label, string Directory)> projects)
    {
        if (item == null)
            return;

        if (item.ItemType == FileTreeItemType.Project)
        {
            var dir = item.IsDirectory ? item.FullPath : Path.GetDirectoryName(item.FullPath) ?? "";
            if (!string.IsNullOrEmpty(dir))
                projects.Add((item.Name, dir));
        }

        var children = item.Children?.ToList() ?? new List<FileTreeItem>();
        foreach (var child in children)
            CollectProjectsFromTree(child, projects);
    }

    private static string NormalizeDirectoryForSearch(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return string.Empty;

        try
        {
            return Path.GetFullPath(directory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return directory;
        }
    }

    /// <summary>
    /// Returns the root directory to search in, based on the selected scope combo.
    /// </summary>
    private string? GetSearchRootFromCombo(string comboName)
    {
        var combo = this.FindControl<ComboBox>(comboName);
        if (combo?.SelectedItem is ComboBoxItem ci)
        {
            var tag = ci.Tag?.ToString() ?? "";
            if (tag == "solution")
            {
                var workspaceRoot = GetWorkspaceRootDirectory();
                if (!string.IsNullOrWhiteSpace(workspaceRoot) && Directory.Exists(workspaceRoot))
                    return workspaceRoot;

                var slnFile = FindSolutionFile();
                if (!string.IsNullOrEmpty(slnFile))
                    return Path.GetDirectoryName(slnFile);

                return _projectPath ?? _viewModel.CurrentProjectPath;
            }

            if (Directory.Exists(tag)) return tag;
        }
        return _projectPath ?? _viewModel.CurrentProjectPath;
    }

    // ── Find Files by Name ────────────────────────────────────────

    async Task ExecuteFileNameSearchAsync()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        UpdateSearchScopeCombos();

        var pattern = this.FindControl<TextBox>("SearchInputBox")?.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(pattern))
        {
            SetSearchStatus(L("Search.EnterFileName"));
            return;
        }

        var root = GetSearchRootFromCombo("SearchScopeCombo");
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
        {
            SetSearchStatus(L("Search.NoProjectLoaded"));
            return;
        }

        var requestId = ++_searchRequestId;
        SetSearchStatus(L("Search.Searching"));
        ClearSearchResults();

        // Build glob-style patterns: if no wildcard, wrap with wildcards
        var searchPattern = pattern.Contains('*') || pattern.Contains('?')
            ? pattern
            : $"*{pattern}*";

        try
        {
            var files = await Task.Run(() => EnumerateFilesSafe(root, searchPattern)
                .Where(f => !IsExcluded(f))
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList());

            if (requestId != _searchRequestId)
                return;

            if (files.Count == 0)
            {
                SetSearchStatus(string.Format(L("Search.NoFilesFound"), pattern));
                return;
            }

            RenderSearchResults(files.Select(file => new SearchResultEntry
            {
                FilePath = file,
                LineNumber = -1
            }));

            SetSearchStatus(string.Format(L("Search.FilesFound"), files.Count));
        }
        catch (Exception ex)
        {
            if (requestId == _searchRequestId)
                SetSearchStatus(string.Format(L("Search.Error"), ex.Message));
        }
    }

    // ── Find in Files (content search) ───────────────────────────

    private async Task ExecuteContentSearchAsync()
    {
        var L = (Func<string, string>)LocalizationService.Get;
        UpdateSearchScopeCombos();

        var query = this.FindControl<TextBox>("ContentSearchInputBox")?.Text?.Trim() ?? "";
        var requestId = ++_searchRequestId;
        if (string.IsNullOrEmpty(query))
        {
            SetSearchStatus(L("Search.EnterSearchText"));
            return;
        }

        var root = GetSearchRootFromCombo("ContentSearchScopeCombo");
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
        {
            SetSearchStatus(L("Search.NoProjectLoaded"));
            return;
        }

        bool caseSensitive = this.FindControl<CheckBox>("SearchCaseSensitiveCheck")?.IsChecked == true;
        bool useRegex = this.FindControl<CheckBox>("SearchRegexCheck")?.IsChecked == true;
        bool wholeWord = this.FindControl<CheckBox>("SearchWholeWordCheck")?.IsChecked == true;

        SetSearchStatus(L("Search.Searching"));
        ClearSearchResults();

        var comparison = caseSensitive
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        System.Text.RegularExpressions.Regex? regex = null;
        if (useRegex)
        {
            try
            {
                var opts = caseSensitive
                    ? System.Text.RegularExpressions.RegexOptions.None
                    : System.Text.RegularExpressions.RegexOptions.IgnoreCase;
                var regexPattern = wholeWord ? $@"\b{query}\b" : query;
                regex = new System.Text.RegularExpressions.Regex(regexPattern, opts);
            }
            catch
            {
                SetSearchStatus(L("Search.InvalidRegex"));
                return;
            }
        }

        try
        {
            var files = await Task.Run(() =>
                EnumerateFilesSafe(root, "*.*")
                    .Where(f => IsTextFile(f) && !IsExcluded(f))
                    .ToList());

            var snapshot = await Task.Run(() =>
            {
                var result = new ContentSearchSnapshot();

                foreach (var file in files)
                {
                    string[] lines;
                    try
                    {
                        lines = File.ReadAllLines(file);
                    }
                    catch
                    {
                        continue;
                    }

                    var fileHadMatch = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        bool matched;
                        if (useRegex && regex != null)
                            matched = regex.IsMatch(lines[i]);
                        else if (wholeWord)
                            matched = ContainsWholeWord(lines[i], query, comparison);
                        else
                            matched = lines[i].Contains(query, comparison);

                        if (!matched)
                            continue;

                        result.Entries.Add(new SearchResultEntry
                        {
                            FilePath = file,
                            LineText = lines[i].Trim(),
                            LineNumber = i + 1
                        });
                        result.TotalMatches++;
                        fileHadMatch = true;
                    }

                    if (fileHadMatch)
                        result.TotalFiles++;
                }

                return result;
            });

            if (requestId != _searchRequestId)
                return;

            RenderSearchResults(snapshot.Entries);

            SetSearchStatus(snapshot.TotalMatches == 0
                ? string.Format(L("Search.NoMatches"), query)
                : string.Format(L("Search.MatchesFound"), snapshot.TotalMatches, snapshot.TotalFiles));
        }
        catch (Exception ex)
        {
            if (requestId == _searchRequestId)
                SetSearchStatus(string.Format(L("Search.Error"), ex.Message));
        }
    }

    private static bool ContainsWholeWord(string line, string word, StringComparison comparison)
    {
        int idx = 0;
        while ((idx = line.IndexOf(word, idx, comparison)) >= 0)
        {
            bool leftOk = idx == 0 || !char.IsLetterOrDigit(line[idx - 1]) && line[idx - 1] != '_';
            bool rightOk = idx + word.Length >= line.Length ||
                           !char.IsLetterOrDigit(line[idx + word.Length]) && line[idx + word.Length] != '_';
            if (leftOk && rightOk) return true;
            idx++;
        }
        return false;
    }

    // ── Result rendering ─────────────────────────────────────────

    private void RenderSearchResults(IEnumerable<SearchResultEntry> entries)
    {
        ClearSearchResults();

        foreach (var entry in entries)
            AddFileResult(entry.FilePath, entry.LineText, entry.LineNumber);
    }

    /// <summary>Add one clickable result row to the results panel.</summary>
    private void AddFileResult(string filePath, string? lineText, int lineNumber)
    {
        var root = _projectPath ?? _viewModel.CurrentProjectPath ?? "";
        string relPath;
        try
        {
            relPath = !string.IsNullOrWhiteSpace(root) && Directory.Exists(root)
                ? Path.GetRelativePath(root, filePath)
                : Path.GetFileName(filePath);
        }
        catch
        {
            relPath = Path.GetFileName(filePath);
        }

        var border = new Border
        {
            Background = Avalonia.Media.Brushes.Transparent,
            Padding = new Thickness(6, 4),
            Cursor = new Cursor(StandardCursorType.Hand),
            Margin = new Thickness(0, 1)
        };
        border.PointerEntered += (_, _) => border.Background =
            new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#30FFFFFF"));
        border.PointerExited += (_, _) => border.Background = Avalonia.Media.Brushes.Transparent;
        border.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(border).Properties.IsLeftButtonPressed)
                OpenFileInEditor(filePath);
        };

        var innerStack = new StackPanel { Spacing = 2 };

        var fileNameLine = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var iconTb = new TextBlock
        {
            Text = GetFileIcon(filePath),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            FontSize = 11
        };
        var pathTb = new TextBlock
        {
            Text = relPath,
            FontSize = 12,
            Foreground = new Avalonia.Media.SolidColorBrush(
                Avalonia.Media.Color.Parse("#FFCDD6F4")),
            TextWrapping = Avalonia.Media.TextWrapping.NoWrap,
            TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(iconTb, 0);
        Grid.SetColumn(pathTb, 1);
        fileNameLine.Children.Add(iconTb);
        fileNameLine.Children.Add(pathTb);
        innerStack.Children.Add(fileNameLine);

        if (lineNumber > 0 && !string.IsNullOrEmpty(lineText))
        {
            var linePreview = new TextBlock
            {
                Text = $"  line {lineNumber}: {lineText}",
                FontSize = 11,
                Foreground = new Avalonia.Media.SolidColorBrush(
                    Avalonia.Media.Color.Parse("#FF9399B2")),
                TextWrapping = Avalonia.Media.TextWrapping.NoWrap,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0)
            };
            innerStack.Children.Add(linePreview);
        }

        border.Child = innerStack;
        _searchResults.Add(border);
        // Ensure the results scroll view is visible
        var sv = this.FindControl<ScrollViewer>("SearchResultsScrollViewer");
        if (sv != null) sv.IsVisible = true;
    }

    void ClearSearchResults()
    {
        _searchResults.Clear();
        var sv = this.FindControl<ScrollViewer>("SearchResultsScrollViewer");
        if (sv != null) sv.IsVisible = false;
    }

    void SetSearchStatus(string text)
    {
        var lbl = this.FindControl<TextBlock>("SearchStatusLabel");
        var border = this.FindControl<Border>("SearchStatusBorder");
        if (lbl != null) lbl.Text = text;
        if (border != null) border.IsVisible = !string.IsNullOrEmpty(text);
    }

    // ── Helpers ──────────────────────────────────────────────────

    private static bool IsExcluded(string path)
    {
        var parts = path.Replace('\\', '/').Split('/');
        return parts.Any(p =>
            p == "bin" || p == "obj" || p == ".git" || p == "node_modules" ||
            p == ".vs" || p == "packages" || p == "__pycache__");
    }

    private static bool IsExcludedDirectoryName(string directoryName)
        => string.Equals(directoryName, "bin", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, "obj", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, ".git", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, "node_modules", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, ".vs", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, "packages", StringComparison.OrdinalIgnoreCase)
           || string.Equals(directoryName, "__pycache__", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> EnumerateFilesSafe(string root, string pattern)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            yield break;

        var directories = new Stack<string>();
        directories.Push(root);

        while (directories.Count > 0)
        {
            var current = directories.Pop();
            IEnumerable<string> subDirectories;
            try
            {
                subDirectories = Directory.EnumerateDirectories(current);
            }
            catch
            {
                continue;
            }

            foreach (var subDirectory in subDirectories)
            {
                var name = Path.GetFileName(subDirectory);
                if (!string.IsNullOrWhiteSpace(name) && IsExcludedDirectoryName(name))
                    continue;

                directories.Push(subDirectory);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current, pattern, SearchOption.TopDirectoryOnly);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
                yield return file;
        }
    }

    private static bool IsTextFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".cs" or ".axaml" or ".xaml" or ".xml" or ".json" or ".yaml" or ".yml"
                   or ".txt" or ".md" or ".csproj" or ".sln" or ".slnx" or ".props" or ".targets"
                   or ".razor" or ".html" or ".css" or ".js" or ".ts" or ".config" or ".ini"
                   or ".sh" or ".bat" or ".cmd" or ".ps1" or ".gitignore" or ".editorconfig";
    }

    private static string GetFileIcon(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".cs" => "C#",
            ".axaml" => "AX",
            ".xaml" => "XA",
            ".json" => "{}",
            ".xml" => "<>",
            ".md" => "📄",
            ".csproj" or ".sln" or ".slnx" => "⚙",
            _ => "📄"
        };


    private void InitializeAccountPanel()
    {
        var accountPanelContainer = this.FindControl<Border>("AccountSidePanel");
        if (accountPanelContainer == null) return;

        _accountPanelControl = new AccountPanelControl();

        // Subscribe to events
        _accountPanelControl.StatusChanged += (s, status) =>
        {
            _viewModel.StatusText = status;
        };

        _accountPanelControl.RepositoryCloneRequested += async (s, repo) =>
        {
            // Show clone dialog with pre-filled URL
            var result = await ShowFolderPickerAsync("Select folder to clone repository");
            if (!string.IsNullOrEmpty(result))
            {
                var service = new GitHubAccountService();
                var clonePath = Path.Combine(result, repo.Name);
                _viewModel.StatusText = $"Cloning {repo.FullName}...";

                var success = await service.CloneRepositoryAsync(repo.Url, clonePath);
                if (success)
                {
                    _viewModel.StatusText = $"Successfully cloned {repo.Name}";
                    // Ask if user wants to open the cloned repository
                    LoadProject(clonePath);
                    UpdateTitle();
                }
                else
                {
                    _viewModel.StatusText = $"Failed to clone {repo.Name}";
                }
            }
        };

        // Add to container
        accountPanelContainer.Child = _accountPanelControl;
    }

    private async Task<string?> ShowFolderPickerAsync(string title)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }

    private void StartDebug_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "Debug is not available in Insait Edit ImageCreator";
    }

    #endregion

    #region File Tree Context Menu Handlers

    private async void AddNewItem_Click(object? sender, RoutedEventArgs e)
    {
        await ShowAddNewItemWindowAsync();
    }

    private async void AddNewFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (!TryGetWritableTargetDirectory(out var targetDir))
            return;

        var folderName = await ShowInputDialogAsync(
            LocalizationService.Get("InputDialog.Title.NewFolder"),
            LocalizationService.Get("InputDialog.Prompt.NewFolder"),
            "NewFolder",
            "📁");
        if (!string.IsNullOrEmpty(folderName))
        {
            try
            {
                var newFolderPath = Path.Combine(targetDir, folderName);
                Directory.CreateDirectory(newFolderPath);
                RefreshFileTree();
                _viewModel.StatusText = $"Created folder: {folderName}";
            }
            catch (Exception ex)
            {
                _viewModel.StatusText = $"Error creating folder: {ex.Message}";
            }
        }
    }

    private async void AddNewProject_Click(object? sender, RoutedEventArgs e)
    {
        // Find solution file
        var solutionPath = FindSolutionFile();
        if (string.IsNullOrEmpty(solutionPath))
        {
            _viewModel.StatusText = "No solution file found. Create a solution first.";
            return;
        }

        var addProjectWindow = new AddProjectToSolutionWindow(solutionPath);
        var result = await addProjectWindow.ShowDialog<string?>(this);

        if (!string.IsNullOrEmpty(result))
        {
            RefreshFileTree();
            _viewModel.StatusText = $"Added project: {Path.GetFileNameWithoutExtension(result)}";
        }
    }

    private async void RenameItem_Click(object? sender, RoutedEventArgs e)
    {
        var selectedItem = GetSelectedTreeItem();
        if (selectedItem == null) return;

        var newName = await ShowInputDialogAsync(
            LocalizationService.Get("InputDialog.Title.Rename"),
            LocalizationService.Get("InputDialog.Prompt.Rename"),
            selectedItem.Name,
            "✏️");
        if (!string.IsNullOrEmpty(newName) && newName != selectedItem.Name)
        {
            try
            {
                var directory = Path.GetDirectoryName(selectedItem.FullPath);
                if (directory == null) return;

                var newPath = Path.Combine(directory, newName);

                if (selectedItem.IsDirectory)
                {
                    Directory.Move(selectedItem.FullPath, newPath);
                }
                else
                {
                    File.Move(selectedItem.FullPath, newPath);

                    // Update tab if file is open
                    var tab = _viewModel.FindTabByPath(selectedItem.FullPath);
                    if (tab != null)
                    {
                        tab.FilePath = newPath;
                        tab.FileName = newName;
                    }
                }

                RefreshFileTree();
                _viewModel.StatusText = $"Renamed to: {newName}";
            }
            catch (Exception ex)
            {
                _viewModel.StatusText = $"Error renaming: {ex.Message}";
            }
        }
    }

    private async void DeleteItem_Click(object? sender, RoutedEventArgs e)
    {
        var workspaceRoot = GetWorkspaceRootDirectory();
        var selectedItems = GetSelectedTreeItems()
            .Where(x => x.ItemType is not FileTreeItemType.SolutionFolder)
            .OrderBy(x => x.FullPath.Length)
            .ToList();

        if (selectedItems.Count == 0) return;

        var deleteWorkspaceRoot = !string.IsNullOrEmpty(workspaceRoot) && selectedItems.Any(item =>
            item.ItemType == FileTreeItemType.Solution ||
            (item.ItemType == FileTreeItemType.Project && item.ParentItem == null));

        if (deleteWorkspaceRoot)
        {
            selectedItems = new List<FileTreeItem>
            {
                new FileTreeItem
                {
                    Name = Path.GetFileName(workspaceRoot!),
                    FullPath = workspaceRoot!,
                    IsDirectory = true,
                    ItemType = FileTreeItemType.Folder
                }
            };
        }

        selectedItems = selectedItems
            .Where(item => !selectedItems.Any(other =>
                !ReferenceEquals(item, other) &&
                other.IsDirectory &&
                IsPathInsideDirectory(item.FullPath, other.FullPath)))
            .ToList();

        string confirmMsg;
        if (selectedItems.Count == 1)
        {
            var single = selectedItems[0];
            confirmMsg = string.Format(LocalizationService.Get("Dialog.Delete.Single"), single.Name) +
                         (single.IsDirectory ? "\n\n" + LocalizationService.Get("Dialog.Delete.SingleDirectoryWarning") : "");
        }
        else
        {
            var dirCount = selectedItems.Count(x => x.IsDirectory);
            var fileCount = selectedItems.Count(x => !x.IsDirectory);
            var summary = BuildLocalizedSelectionSummary(fileCount, dirCount).Trim();
            if (summary.StartsWith("("))
                summary = summary[1..^1];

            confirmMsg = string.Format(LocalizationService.Get("Dialog.Delete.Multiple"), selectedItems.Count, summary);
            if (dirCount > 0) confirmMsg += "\n\n" + LocalizationService.Get("Dialog.Delete.MultipleDirectoryWarning");
        }

        var confirmDelete = await ShowConfirmDialogAsync(LocalizationService.Get("Dialog.ConfirmDelete.Title"), confirmMsg);
        if (!confirmDelete) return;

        var preparedWorkspaceRootDeletion = false;

        if (deleteWorkspaceRoot)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _viewModel.FileTreeItems.Clear();
                _viewModel.StatusText = "Deleting workspace...";
            }, DispatcherPriority.Render);

            await Task.Delay(75);

            preparedWorkspaceRootDeletion = true;
        }

        int deleted = 0, errors = 0;
        foreach (var item in selectedItems)
        {
            try
            {
                if (item.IsDirectory)
                {
                    CloseTabsInsidePath(item.FullPath);
                    if (deleteWorkspaceRoot && !string.IsNullOrEmpty(workspaceRoot) && PathsEqual(item.FullPath, workspaceRoot))
                    {
                        if (!await TryDeleteDirectoryWithRetriesAsync(item.FullPath))
                            throw new IOException("Workspace root could not be deleted after multiple retries.");
                    }
                    else
                    {
                        Directory.Delete(item.FullPath, true);
                    }
                }
                else
                {
                    File.Delete(item.FullPath);
                    var tab = _viewModel.FindTabByPath(item.FullPath);
                    if (tab != null) _viewModel.CloseTab(tab);
                }
                deleted++;
            }
            catch (Exception ex)
            {
                errors++;
                _viewModel.StatusText = "Error deleting '" + item.Name + "': " + ex.Message;
            }
        }

        var workspaceEmpty = !string.IsNullOrEmpty(workspaceRoot) &&
                             Directory.Exists(workspaceRoot) &&
                             !Directory.EnumerateFileSystemEntries(workspaceRoot).Any();
        if (workspaceEmpty)
        {
            try
            {
                if (!await TryDeleteDirectoryWithRetriesAsync(workspaceRoot!))
                    throw new IOException("Workspace folder could not be deleted after multiple retries.");
            }
            catch (Exception ex)
            {
                _viewModel.StatusText = "Error deleting workspace folder: " + ex.Message;
            }
        }

        var workspaceDeleted = !string.IsNullOrEmpty(workspaceRoot) && !Directory.Exists(workspaceRoot);
        if (workspaceDeleted)
        {
            ClearWorkspaceState("Workspace is empty. Create a new project or solution.");
            return;
        }

        var workspaceHasVisibleFiles = !string.IsNullOrEmpty(workspaceRoot) &&
                                       Directory.Exists(workspaceRoot) &&
                                       HasVisibleWorkspaceFiles(workspaceRoot);
        if (!workspaceDeleted && !string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot) && !workspaceHasVisibleFiles)
        {
            if (IsWorkspaceEffectivelyEmpty(workspaceRoot))
                await TryDeleteDirectoryWithRetriesAsync(workspaceRoot);

            ClearWorkspaceState("Workspace is empty. Create a new project or solution.");
            return;
        }

        // Even if the workspace is not physically empty, check if only build artefacts
        // remain (bin/, obj/, .vs/, .git/, …). If so, delete everything and clear state.
        if (!workspaceDeleted && !string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot)
            && IsWorkspaceEffectivelyEmpty(workspaceRoot))
        {
            if (!preparedWorkspaceRootDeletion)
            {
                preparedWorkspaceRootDeletion = true;
            }
            await TryDeleteDirectoryWithRetriesAsync(workspaceRoot);
            workspaceDeleted = !string.IsNullOrEmpty(workspaceRoot) && !Directory.Exists(workspaceRoot);
            if (workspaceDeleted)
            {
                ClearWorkspaceState("Project is empty. Create a new project or solution.");
                return;
            }
        }

        if (deleteWorkspaceRoot && preparedWorkspaceRootDeletion)
        {
            ActivateFileTreeService();
            if (!string.IsNullOrEmpty(workspaceRoot) && Directory.Exists(workspaceRoot))
            {
                _projectPath = workspaceRoot;
                _viewModel.CurrentProjectPath = workspaceRoot;
                RefreshFileTree();
            }
        }

        RefreshFileTree();
        _viewModel.StatusText = errors == 0
            ? "Deleted " + deleted + " item" + (deleted > 1 ? "s" : "")
            : "Deleted " + deleted + ", failed " + errors;
    }

    private void CopyPath_Click(object? sender, RoutedEventArgs e)
    {
        var selectedItem = GetSelectedTreeItem();
        if (selectedItem == null) return;

        _ = CopyToClipboardAsync(selectedItem.FullPath);
        _viewModel.StatusText = $"Copied path: {selectedItem.FullPath}";
    }

    private async Task CopyToClipboardAsync(string text)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard != null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

     void OpenInExplorer_Click(object? sender, RoutedEventArgs e)
    {
        var selectedItem = GetSelectedTreeItem();
        if (selectedItem == null) return;

        try
        {
            var path = selectedItem.IsDirectory ? selectedItem.FullPath : Path.GetDirectoryName(selectedItem.FullPath);
            if (!string.IsNullOrEmpty(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{path}\"",
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Error opening explorer: {ex.Message}";
        }
    }

    private void OpenInTerminal_Click(object? sender, RoutedEventArgs e)
    {
        var selectedItem = GetSelectedTreeItem();
        if (selectedItem == null) return;

        var targetDir = selectedItem.IsDirectory ? selectedItem.FullPath : Path.GetDirectoryName(selectedItem.FullPath);
        if (!string.IsNullOrEmpty(targetDir))
        {
            _terminalControl?.ChangeDirectory(targetDir);
            SwitchToolWindowPanel("terminal");
            _viewModel.StatusText = $"Terminal directory: {targetDir}";
        }
    }

        private void RefreshTree_Click(object? sender, RoutedEventArgs e)
        {
            RefreshFileTree();
        }

        #endregion

        #region Explorer Event Handlers

        private async void ExplorerNewFolder_Click(object? sender, RoutedEventArgs e)
        {
            if (!TryGetWritableTargetDirectory(out var targetDir))
                return;

            var folderName = await ShowInputDialogAsync(
                LocalizationService.Get("InputDialog.Title.NewFolder"),
                LocalizationService.Get("InputDialog.Prompt.NewFolder"),
                "NewFolder",
                "📁");
            if (!string.IsNullOrEmpty(folderName))
            {
                try
                {
                    var newFolderPath = Path.Combine(targetDir, folderName);
                    Directory.CreateDirectory(newFolderPath);
                    RefreshFileTree();
                    _viewModel.StatusText = $"Created folder: {folderName}";
                }
                catch (Exception ex)
                {
                    _viewModel.StatusText = $"Error creating folder: {ex.Message}";
                }
            }
        }

        #endregion

        #region Problems Panel Event Handlers

        private void ApplyProblemsFilter()
        {
            var activeTab = _viewModel.ActiveTab;
            var allProblems = _viewModel.Problems;

            if (ProblemsTabCurrentFile.IsChecked == true && activeTab != null && !string.IsNullOrEmpty(activeTab.FilePath))
            {
                var currentFilePath = activeTab.FilePath;
                var filteredProblems = allProblems.Where(p => string.Equals(p.FilePath, currentFilePath, StringComparison.OrdinalIgnoreCase)).ToList();
                ProblemsListBox.ItemsSource = filteredProblems;
            }
            else
            {
                
                ProblemsListBox.ItemsSource = allProblems;
            }
        }

        private void CopyProblems_Click(object? sender, RoutedEventArgs e)
        {
            var problems = _viewModel.Problems.ToList();
            if (problems.Count == 0)
            {
                _viewModel.StatusText = "No problems to copy";
                return;
            }

            var sb = new StringBuilder();
            foreach (var problem in problems)
            {
                sb.AppendLine($"{problem.Severity}: {problem.Message}");
                sb.AppendLine($"  File: {problem.FileName}");
                sb.AppendLine($"  Location: {problem.Location}");
                sb.AppendLine($"  Code: {problem.Code}");
                sb.AppendLine();
            }

            _ = CopyToClipboardAsync(sb.ToString());
            _viewModel.StatusText = $"Copied {problems.Count} problem(s) to clipboard";
        }

        private void RefreshAnalysis_Click(object? sender, RoutedEventArgs e)
        {
            _ = AnalyzeProjectAsync();
        }

        private void ClearProblems_Click(object? sender, RoutedEventArgs e)
        {
            ReplaceProjectAnalysisDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            _viewModel.StatusText = "Problems cleared";
        }

        private void ProblemsTabAll_Click(object? sender, RoutedEventArgs e)
        {
            ApplyProblemsFilter();
        }

        private void ProblemsTabCurrentFile_Click(object? sender, RoutedEventArgs e)
        {
            ApplyProblemsFilter();
        }

        private void ProblemsListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            // Handle selection change in problems list
            var listBox = sender as ListBox;
            if (listBox?.SelectedItem is Insait_Edit_ImageCreator.ViewModels.DiagnosticItem selectedProblem)
            {
                // Navigate to the problem location if it's in an open file
                if (!string.IsNullOrEmpty(selectedProblem.FilePath) && File.Exists(selectedProblem.FilePath))
                {
                    OpenFileInEditor(selectedProblem.FilePath);
                    if (_insaitEditor != null && selectedProblem.Line > 0)
                        _insaitEditor.GoToLine(selectedProblem.Line, selectedProblem.Column > 0 ? selectedProblem.Column : 1);
                    _viewModel.StatusText = $"Navigated to: {selectedProblem.Message}";
                }
            }
        }

        private void CopySingleProblem_Click(object? sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is Insait_Edit_ImageCreator.ViewModels.DiagnosticItem problem)
            {
                var text = $"{problem.Severity}: {problem.Message}\n  File: {problem.FileName}\n  Location: {problem.Location}\n  Code: {problem.Code}";
                _ = CopyToClipboardAsync(text);
                _viewModel.StatusText = "Copied problem to clipboard";
            }
        }

        #endregion

        /// <summary>
        /// Sets the main status bar text.
        /// </summary>
        public void SetStatusText(string text)
        {
            _viewModel.StatusText = text;
        }

     }

/// <summary>
/// Статус Git репозиторію
/// </summary>
public enum GitRepoStatus
{
    Unknown,
    Healthy,
    NotInitialized,
    Corrupted
}

/// <summary>
/// Результат перевірки Git репозиторію
/// </summary>
public class GitRepositoryCheckResult
{
    public string Path { get; set; } = string.Empty;
    public GitRepoStatus Status { get; set; } = GitRepoStatus.Unknown;
    public string Message { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public int ChangesCount { get; set; }
}
