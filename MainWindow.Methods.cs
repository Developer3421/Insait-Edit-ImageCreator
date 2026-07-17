// ============================================================
//  MainWindow.Methods.cs — partial class
//  Core helper methods: editor, tree, build, analysis, etc.
// ============================================================
using Avalonia.Controls;
using Avalonia.Threading;
using Insait_Edit_ImageCreator.Models;
using Insait_Edit_ImageCreator.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Insait_Edit_ImageCreator;

namespace Insait_Edit_ImageCreator;

public partial class MainWindow
{
    private bool _isFileTreeServiceActive = true;

    // ═══════════════════════════════════════════════════════════
    //  Code Analysis Service — initialization & wiring
    // ═══════════════════════════════════════════════════════════

    private void InitializeCodeAnalysisService()
    {
        _codeAnalysisService.AnalysisCompleted += (_, e) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _isAnalysisInProgress = false;
                ReplaceProjectAnalysisDiagnostics(e.Diagnostics);

                if (e.Success)
                    _viewModel.StatusText = $"Analysis complete: {e.Diagnostics.Count} issue(s)";
                else
                    _viewModel.StatusText = $"Analysis failed: {e.ErrorMessage}";
            });
        };

        _codeAnalysisService.AnalysisProgress += (_, e) =>
        {
            Dispatcher.UIThread.Post(() =>
                _viewModel.StatusText = $"Analysing… {e.Message} ({e.Current}/{e.Total})");
        };
    }

    // ═══════════════════════════════════════════════════════════
    //  Analyse project (called from menu / keyboard shortcut)
    // ═══════════════════════════════════════════════════════════

    private async Task AnalyzeProjectAsync()
    {
        if (_isAnalysisInProgress)
        {
            _viewModel.StatusText = "Analysis already in progress";
            return;
        }

        if (_viewModel.ActiveTab is { IsWelcomeTab: false } activeTab &&
            AxamlDiagnosticService.IsAxamlFile(!string.IsNullOrWhiteSpace(activeTab.FilePath) ? activeTab.FilePath : activeTab.FileName))
        {
            await AnalyzeActiveAxamlAsync(activeTab);
            return;
        }

        var projectPath = GetCurrentProjectPath();
        if (string.IsNullOrEmpty(projectPath))
        {
            _viewModel.StatusText = "No project loaded";
            return;
        }

        // Collect all projects from the file tree
        var projects = new List<(string Label, string Path)>();
        foreach (var item in _viewModel.FileTreeItems)
            CollectProjectPathsFromTree(item, projects);

        // If 2+ projects exist, show selection window
        if (projects.Count >= 2)
        {
            var selectWindow = new SelectProjectWindow(projects);
            await selectWindow.ShowDialog(this);

            if (string.IsNullOrEmpty(selectWindow.SelectedProjectPath))
            {
                _viewModel.StatusText = "Analysis cancelled";
                return;
            }

            projectPath = selectWindow.SelectedProjectPath;
        }

        _isAnalysisInProgress = true;
        _viewModel.StatusText = "Analysing workspace…";
        SwitchToolWindowPanel("problems");

        string? activeFilePath = null;
        string? activeContent = null;

        if (_viewModel.ActiveTab is { IsWelcomeTab: false, FilePath: { Length: > 0 } tabFilePath } &&
            string.Equals(Path.GetExtension(tabFilePath), ".cs", StringComparison.OrdinalIgnoreCase))
        {
            activeFilePath = tabFilePath;
            activeContent = _viewModel.ActiveTab.Content;

            if (_insaitEditor != null && string.Equals(_viewModel.ActiveTab.FilePath, tabFilePath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    activeContent = await _insaitEditor.GetContentAsync();
                }
                catch
                {
                    // Keep the last tab snapshot when the live editor is unavailable.
                }
            }
        }

        try
        {
            await _codeAnalysisService.AnalyzeProjectWithActiveDocumentAsync(projectPath, activeFilePath, activeContent);
        }
        catch (Exception ex)
        {
            _isAnalysisInProgress = false;
            _viewModel.StatusText = $"Analysis error: {ex.Message}";
        }
    }

    private async Task AnalyzeActiveAxamlAsync(EditorTab activeTab)
    {
        _isAnalysisInProgress = true;
        _viewModel.StatusText = "Analysing AXAML…";
        SwitchToolWindowPanel("problems");

        try
        {
            var diagnostics = new List<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>();
            var activeFileIdentity = !string.IsNullOrWhiteSpace(activeTab.FilePath) ? activeTab.FilePath : activeTab.FileName;
            var activeContent = await GetCurrentEditorTextAsync() ?? activeTab.Content ?? string.Empty;

            diagnostics.AddRange(AxamlDiagnosticService.AnalyzeDocument(activeFileIdentity, activeContent));

            if (!string.IsNullOrWhiteSpace(activeTab.FilePath))
            {
                var mainPath = ResolvePreferredImageProjectMainPath(activeTab.FilePath);
                var mainText = await GetUpToDateTextForFileAsync(mainPath);
                if (!string.IsNullOrWhiteSpace(mainText))
                {
                    var composed = await ComposeCompositeAxamlAsync(mainText, mainPath);
                    diagnostics.AddRange(AxamlDiagnosticService.AnalyzeDocument(mainPath, composed));
                }
            }

            var distinctDiagnostics = diagnostics
                .GroupBy(d => $"{d.FilePath}\u001f{d.Line}\u001f{d.Column}\u001f{d.Code}\u001f{d.Message}", StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(d => d.FilePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Line)
                .ThenBy(d => d.Column)
                .ToList();

            ReplaceProjectAnalysisDiagnostics(distinctDiagnostics);
            _viewModel.StatusText = $"AXAML analysis complete: {distinctDiagnostics.Count} issue(s)";
        }
        catch (Exception ex)
        {
            ReplaceProjectAnalysisDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            _viewModel.StatusText = $"AXAML analysis error: {ex.Message}";
        }
        finally
        {
            _isAnalysisInProgress = false;
        }
    }

    private async Task<(string MainPath, string Content)?> BuildAxamlPreviewPayloadAsync(EditorTab? tab)
    {
        if (tab != null)
        {
            var fileIdentity = !string.IsNullOrWhiteSpace(tab.FilePath) ? tab.FilePath : tab.FileName;
            if (AxamlDiagnosticService.IsAxamlFile(fileIdentity))
            {
                if (string.IsNullOrWhiteSpace(tab.FilePath))
                {
                    var unsavedContent = await GetCurrentEditorTextAsync() ?? tab.Content ?? string.Empty;
                    return (fileIdentity, unsavedContent);
                }

                var resolvedMainPath = ResolvePreferredImageProjectMainPath(tab.FilePath);
                var resolvedMainText = await GetUpToDateTextForFileAsync(resolvedMainPath);
                if (!string.IsNullOrWhiteSpace(resolvedMainText))
                {
                    var resolvedComposed = await ComposeCompositeAxamlAsync(resolvedMainText, resolvedMainPath);
                    return (resolvedMainPath, resolvedComposed);
                }
            }
        }

        var mainPath = ResolveWorkspacePrimaryImageProjectFile();
        if (string.IsNullOrWhiteSpace(mainPath))
            return null;

        var mainText = await GetUpToDateTextForFileAsync(mainPath);
        if (string.IsNullOrWhiteSpace(mainText))
            return null;

        var composed = await ComposeCompositeAxamlAsync(mainText, mainPath);
        return (mainPath, composed);
    }

    /// <summary>
    /// Recursively collects project file paths (.csproj) from the file tree.
    /// </summary>
    private static void CollectProjectPathsFromTree(FileTreeItem item,
        List<(string Label, string Path)> projects)
    {
        if (item.ItemType == FileTreeItemType.Project)
        {
            var projectFile = item.FullPath;
            if (!string.IsNullOrEmpty(projectFile))
                projects.Add((item.Name, projectFile));
        }

        foreach (var child in item.Children)
            CollectProjectPathsFromTree(child, projects);
    }

    // ═══════════════════════════════════════════════════════════
    //  Open file in editor
    // ═══════════════════════════════════════════════════════════

    private void OpenFileInEditor(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            return;

        // Skip known binary files — they cannot be shown in a text editor
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext is ".dll" or ".exe" or ".pdb" or ".obj" or ".o" or ".lib"
            or ".so" or ".dylib" or ".a"
            or ".png" or ".jpg" or ".jpeg" or ".gif" or ".ico" or ".bmp"
            or ".svg" or ".webp" or ".tiff" or ".tif"
            or ".zip" or ".rar" or ".7z" or ".tar" or ".gz" or ".bz2"
            or ".nupkg" or ".snupkg"
            or ".ttf" or ".otf" or ".woff" or ".woff2"
            or ".mp3" or ".mp4" or ".avi" or ".mkv" or ".wav" or ".flac"
            or ".pdf" or ".doc" or ".docx" or ".xls" or ".xlsx")
        {
            _viewModel.StatusText = $"Cannot open binary file: {Path.GetFileName(filePath)}";
            return;
        }

        // Check if already open — just switch to it
        var existingTab = _viewModel.FindTabByPath(filePath);
        if (existingTab != null)
        {
            var isAlreadyActive = existingTab == _viewModel.ActiveTab;

            try
            {
                var existingData = ReadFileWithMetadata(filePath);
                existingTab.EncodingKind = existingData.EncodingKind;
                existingTab.LineEnding = existingData.LineEnding;
                existingTab.UsesTabs = existingData.UsesTabs;
                existingTab.IndentSize = existingData.IndentSize;
            }
            catch
            {
                // Ignore metadata refresh failures and keep the tab open.
            }

            _viewModel.ActiveTab = existingTab;
            if (!isAlreadyActive)
                ShowTabInEditor(existingTab);
            UpdateAxamlPreviewButton();
            UpdateEditorStatusBar();
            return;
        }

        try
        {
            (string Content, string EncodingKind, string LineEnding, bool UsesTabs, int IndentSize) fileData;
            try
            {
                fileData = ReadFileWithMetadata(filePath);
            }
            catch (IOException)
            {
                System.Threading.Thread.Sleep(100);
                fileData = ReadFileWithMetadata(filePath);
            }

            var content = fileData.Content;
            var language = GetLanguageForFile(filePath);

            var tab = new EditorTab
            {
                FileName = Path.GetFileName(filePath),
                FilePath = filePath,
                Content = content,
                Language = language,
                EncodingKind = fileData.EncodingKind,
                LineEnding = fileData.LineEnding,
                UsesTabs = fileData.UsesTabs,
                IndentSize = fileData.IndentSize,
                IsDirty = false
            };

            _viewModel.Tabs.Add(tab);
            _viewModel.ActiveTab = tab;
            ShowTabInEditor(tab);
            UpdateAxamlPreviewButton();
            UpdateEditorStatusBar();

            _viewModel.StatusText = $"Opened: {Path.GetFileName(filePath)}";
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Error opening file: {ex.Message}";
        }
    }

    /// <summary>
    /// Push a tab's content into the editor.
    /// If the editor isn't ready yet, stores the tab as pending — it will be
    /// applied automatically once InitializeInsaitEditor() completes.
    /// Waits for TextMate to be installed before setting content so that
    /// syntax highlighting is applied correctly on first open.
    /// </summary>
    private void ShowTabInEditor(EditorTab tab)
    {
        if (_insaitEditor == null)
        {
            _pendingTab = tab;
            return;
        }

        // Update welcome/empty screen visibility (depends on whether this is a start tab)
        UpdateWelcomeScreenVisibility();

        // Welcome tab — just show the overlay page, don't push anything to the editor
        if (tab.IsWelcomeTab)
        {
            UpdateTabButtonStyles();
            UpdateEditorStatusBar();
            return;
        }

        // Capture local reference to avoid closure issues
        var editor = _insaitEditor;

        // Set file path first so the editor knows the language for highlighting.
        // Unsaved tabs still need a stable Roslyn identity, so fall back to the tab name.
        editor.SetFilePath(!string.IsNullOrWhiteSpace(tab.FilePath) ? tab.FilePath : tab.FileName);

        // Set project context so all project .cs files are available for Roslyn
        editor.SetProjectContext(GetRoslynProjectContextPath(tab.FilePath));

        // Push content with language hint
        editor.SetContent(tab.Content, tab.Language);

        // Restore cursor position from the tab's saved state
        if (tab.CursorLine > 0 || tab.CursorColumn > 0)
            editor.GoToLine(tab.CursorLine, tab.CursorColumn);

        ApplyProblemsFilter();
        UpdateProblemsTabStyles();
        ScheduleAxamlPreviewRefresh();

        // Update tab visual styles (active + error/warning indicators)
        UpdateTabButtonStyles();
        UpdateEditorStatusBar();
    }

    // ═══════════════════════════════════════════════════════════
    //  Cancel build
    // ═══════════════════════════════════════════════════════════

    // ═══════════════════════════════════════════════════════════
    //  Restore NuGet packages
    // ═══════════════════════════════════════════════════════════

  

    // ═══════════════════════════════════════════════════════════
    //  Get current project path (resolves to .csproj/etc.)
    // ═══════════════════════════════════════════════════════════

    private string? GetCurrentProjectPath()
    {
        var path = _projectPath ?? _viewModel.CurrentProjectPath;
        if (string.IsNullOrEmpty(path)) return null;

        // If it's already a project/solution file return as-is
        if (File.Exists(path))
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".csproj" or ".fsproj" or ".vbproj" or ".sln" or ".slnx")
                return path;
        }

        // Search in directory for project/solution files
        if (Directory.Exists(path))
        {
            var slnx = Directory.GetFiles(path, "*.slnx", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (slnx != null) return slnx;

            var sln = Directory.GetFiles(path, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (sln != null) return sln;

            var csproj = Directory.GetFiles(path, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (csproj != null) return csproj;

            var fsproj = Directory.GetFiles(path, "*.fsproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (fsproj != null) return fsproj;
        }

        return path;
    }

    private string? GetRoslynProjectContextPath(string? filePath)
    {
        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            var dir = Path.GetDirectoryName(filePath);
            while (!string.IsNullOrWhiteSpace(dir))
            {
                try
                {
                    var csproj = Directory.GetFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (!string.IsNullOrEmpty(csproj))
                        return Path.GetDirectoryName(csproj);
                }
                catch
                {
                    // Ignore directory probe errors and keep walking upward.
                }

                dir = Path.GetDirectoryName(dir);
            }
        }

        var currentPath = GetCurrentProjectPath();
        return NuGetReferenceResolver.ResolveProjectDirectory(currentPath)
               ?? (File.Exists(currentPath) ? Path.GetDirectoryName(currentPath) : currentPath);
    }

    // ═══════════════════════════════════════════════════════════
    //  Get target directory for new items (based on selection)
    // ═══════════════════════════════════════════════════════════

    private string GetTargetDirectory()
    {
        var item = GetSelectedTreeItem();

        if (item != null)
        {
            if (item.IsDirectory)
                return item.FullPath;

            var dir = Path.GetDirectoryName(item.FullPath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                return dir;
        }

        // Fallback: project directory
        var projectDir = GetWorkspaceRootDirectory();
        if (!string.IsNullOrEmpty(projectDir))
        {
            if (Directory.Exists(projectDir))
                return projectDir;
            var pd = Path.GetDirectoryName(projectDir);
            if (!string.IsNullOrEmpty(pd) && Directory.Exists(pd))
                return pd;
        }

        return string.Empty;
    }

    private bool HasActiveWorkspace()
    {
        var workspaceRoot = GetWorkspaceRootDirectory();
        return !string.IsNullOrWhiteSpace(workspaceRoot) && Directory.Exists(workspaceRoot);
    }

    private bool TryGetWritableTargetDirectory(out string targetDir)
    {
        targetDir = GetTargetDirectory();

        if (!HasActiveWorkspace() || string.IsNullOrWhiteSpace(targetDir) || !Directory.Exists(targetDir))
        {
            _viewModel.StatusText = "No active project or solution. Create or open one first.";
            return false;
        }

        return true;
    }

    private void ActivateFileTreeService()
    {
        _isFileTreeServiceActive = true;
        _viewModel.RefreshTreeAction = () =>
        {
            if (!_isFileTreeServiceActive)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (_isFileTreeServiceActive)
                    RefreshFileTree();
            });
        };
    }

    private void DeactivateFileTreeService()
    {
        _isFileTreeServiceActive = false;
        _viewModel.RefreshTreeAction = null;
        _viewModel.StopFileWatcher();
    }

    private async Task LoadWorkspaceDirectoryAsync(string directory)
    {
        ActivateFileTreeService();
        ImageProjectManifestService.EnsureManifest(directory);
        _projectPath = directory;
        _viewModel.CurrentProjectPath = directory;
        _viewModel.FileTreeItems.Clear();
        await _viewModel.LoadProjectFolderAsync(directory);
        await Dispatcher.UIThread.InvokeAsync(EnsureExplorerRootExpanded);
        await Dispatcher.UIThread.InvokeAsync(UpdatePrimaryImageProjectFileMarkers);
        UpdateTitle();
        UpdateGitPanel(directory);
    }

    private string? ResolveWorkspacePrimaryImageProjectFile()
    {
        var workspaceRoot = GetWorkspaceRootDirectory();
        if (string.IsNullOrWhiteSpace(workspaceRoot) || !Directory.Exists(workspaceRoot))
            return null;

        return ImageProjectManifestService.EnsureManifest(workspaceRoot);
    }

    private string ResolvePreferredImageProjectMainPath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return filePath;

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            var configuredMainFile = ImageProjectManifestService.EnsureManifest(directory, ResolveMainAxamlPath(filePath));
            if (!string.IsNullOrWhiteSpace(configuredMainFile) && File.Exists(configuredMainFile))
                return configuredMainFile;
        }

        return ResolveMainAxamlPath(filePath);
    }

    private void UpdatePrimaryImageProjectFileMarkers()
    {
        var primaryFile = ResolveWorkspacePrimaryImageProjectFile();
        FileTreeItem.SetPrimaryImageProjectFilePath(primaryFile);
        foreach (var rootItem in _viewModel.FileTreeItems)
            UpdatePrimaryImageProjectFileMarkers(rootItem, primaryFile);
    }

    private void UpdatePrimaryImageProjectFileMarkers(FileTreeItem item, string? primaryFile)
    {
        item.IsPrimaryImageProjectFile = !item.IsDirectory
            && !string.IsNullOrWhiteSpace(primaryFile)
            && File.Exists(item.FullPath)
            && PathsEqual(item.FullPath, primaryFile);

        foreach (var child in item.Children)
            UpdatePrimaryImageProjectFileMarkers(child, primaryFile);
    }

    private void EnsureExplorerRootExpanded()
    {
        foreach (var rootItem in _viewModel.FileTreeItems)
        {
            rootItem.IsExpanded = true;

            if (rootItem.ItemType != FileTreeItemType.Solution)
                continue;

            var directProjectNodes = rootItem.Children
                .Where(child => child.IsDirectory && child.ItemType == FileTreeItemType.Project)
                .ToList();

            if (directProjectNodes.Count == 1)
                directProjectNodes[0].IsExpanded = true;
        }
    }

  
    private async Task<bool> TryDeleteDirectoryWithRetriesAsync(string path, int attempts = 6, int delayMs = 200)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return true;

        Exception? lastError = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                Directory.Delete(path, true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lastError = ex;

                GC.Collect();
                GC.WaitForPendingFinalizers();

                if (attempt < attempts)
                    await Task.Delay(delayMs);
            }
        }

        if (lastError != null)
            _viewModel.StatusText = "Error deleting workspace folder: " + lastError.Message;

        return false;
    }

    /// <summary>
    /// Returns true when the workspace directory contains no user files —
    /// only standard build / IDE artefact directories (bin, obj, .vs, .git, etc.).
    /// Used to decide whether to auto-delete the workspace root after the user
    /// deletes all visible project items.
    /// </summary>
    internal static bool IsWorkspaceEffectivelyEmpty(string workspaceRoot)
    {
        if (!Directory.Exists(workspaceRoot)) return true;
        return !HasUserFilesInDirectory(workspaceRoot);
    }

    private static readonly HashSet<string> _buildArtifactDirNames =
        new(StringComparer.OrdinalIgnoreCase)
        { "bin", "obj", ".vs", ".git", ".github", ".idea", ".vscode", "node_modules" };

    private static readonly HashSet<string> _workspaceHiddenFileNames =
        new(StringComparer.OrdinalIgnoreCase)
        { ".gitignore", ".gitattributes", ".editorconfig" };

    private static bool HasUserFilesInDirectory(string directory)
    {
        try
        {
            // Any file at this level counts as a user file
            if (Directory.EnumerateFiles(directory).Any())
                return true;

            // Recurse into non-ignored subdirectories
            foreach (var subDir in Directory.EnumerateDirectories(directory))
            {
                var dirName = Path.GetFileName(subDir);
                if (_buildArtifactDirNames.Contains(dirName)) continue;
                if (HasUserFilesInDirectory(subDir)) return true;
            }
        }
        catch { /* ignore access / io errors during the check */ }

        return false;
    }

    internal static bool HasVisibleWorkspaceFiles(string workspaceRoot)
    {
        if (!Directory.Exists(workspaceRoot)) return false;
        return HasVisibleWorkspaceFilesRecursive(workspaceRoot);
    }

    private static bool HasVisibleWorkspaceFilesRecursive(string directory)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var fileName = Path.GetFileName(file);
                if (string.IsNullOrWhiteSpace(fileName))
                    continue;

                if (fileName.StartsWith(".", StringComparison.Ordinal) ||
                    _workspaceHiddenFileNames.Contains(fileName) ||
                    fileName.EndsWith(".user", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith(".suo", StringComparison.OrdinalIgnoreCase) ||
                    fileName.EndsWith(".DotSettings.user", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return true;
            }

            foreach (var subDir in Directory.EnumerateDirectories(directory))
            {
                var dirName = Path.GetFileName(subDir);
                if (string.IsNullOrWhiteSpace(dirName))
                    continue;

                if (dirName.StartsWith(".", StringComparison.Ordinal) || _buildArtifactDirNames.Contains(dirName))
                    continue;

                if (HasVisibleWorkspaceFilesRecursive(subDir))
                    return true;
            }
        }
        catch
        {
            // Ignore IO / access errors when evaluating visual emptiness.
        }

        return false;
    }


    private string? GetWorkspaceRootDirectory()
    {
        var path = _projectPath ?? _viewModel.CurrentProjectPath;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        if (Directory.Exists(path))
            return NormalizePath(path);

        if (File.Exists(path))
        {
            var directory = Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(directory) ? null : NormalizePath(directory);
        }

        var fallbackDirectory = Path.GetDirectoryName(path);
        return string.IsNullOrWhiteSpace(fallbackDirectory) ? null : NormalizePath(fallbackDirectory);
    }

    private static string NormalizePath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(NormalizePath(left), NormalizePath(right), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPathInsideDirectory(string path, string directory)
    {
        var normalizedPath = NormalizePath(path);
        var normalizedDirectory = NormalizePath(directory);

        return normalizedPath.StartsWith(normalizedDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
               normalizedPath.StartsWith(normalizedDirectory + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private void CloseTabsInsidePath(string path)
    {
        foreach (var tab in _viewModel.Tabs.ToList())
        {
            if (string.IsNullOrWhiteSpace(tab.FilePath))
                continue;

            if (PathsEqual(tab.FilePath, path) || IsPathInsideDirectory(tab.FilePath, path))
                _viewModel.CloseTab(tab);
        }
    }

    private void ClearWorkspaceState(string statusText)
    {
        foreach (var tab in _viewModel.Tabs.ToList())
            _viewModel.CloseTab(tab);

        _viewModel.FileTreeItems.Clear();
        _viewModel.CurrentProjectPath = null;
        _projectPath = null;
        FileTreeItem.SetAllowedRootPaths(null);

        UpdateTitle();
        UpdateWelcomeScreenVisibility();

        if (_terminalControl != null)
            _terminalControl.WorkingDirectory = Environment.CurrentDirectory;

        _viewModel.StatusText = statusText;

        DeactivateFileTreeService();
    }

    // ═══════════════════════════════════════════════════════════
    //  Get the currently selected file-tree item (single)
    // ═══════════════════════════════════════════════════════════

    private FileTreeItem? GetSelectedTreeItem()
    {
        return GetSelectedTreeItems().FirstOrDefault();
    }

    // ═══════════════════════════════════════════════════════════
    //  Get ALL currently selected file-tree items (multi)
    // ═══════════════════════════════════════════════════════════

    private List<FileTreeItem> GetSelectedTreeItems()
    {
        var result = new List<FileTreeItem>();

        // Try the TreeView SelectedItems first (works for multi-select mode)
        var tree = this.FindControl<TreeView>("FileTreeView");
        if (tree?.SelectedItems != null)
        {
            foreach (var obj in tree.SelectedItems)
            {
                if (obj is FileTreeItem fi && fi.IsSelectableInTree)
                    result.Add(fi);
            }

            if (_contextMenuTargetItem != null)
            {
                if (IsSelectableTreeItem(_contextMenuTargetItem) && result.Any(item =>
                        ReferenceEquals(item, _contextMenuTargetItem) ||
                        PathsEqual(item.FullPath, _contextMenuTargetItem.FullPath)))
                {
                    return result.Distinct().ToList();
                }

                return new List<FileTreeItem> { _contextMenuTargetItem };
            }

            if (result.Count > 0)
                return result.Distinct().ToList();
        }

        // Fallback — walk view-model tree for IsSelected == true
        CollectSelectedInTree(_viewModel.FileTreeItems, result);

        if (_contextMenuTargetItem != null)
        {
            if (IsSelectableTreeItem(_contextMenuTargetItem) && result.Any(item =>
                    ReferenceEquals(item, _contextMenuTargetItem) ||
                    PathsEqual(item.FullPath, _contextMenuTargetItem.FullPath)))
            {
                return result.Distinct().ToList();
            }

            return new List<FileTreeItem> { _contextMenuTargetItem };
        }

        return result;
    }

    private static void CollectSelectedInTree(ObservableCollection<FileTreeItem> items, List<FileTreeItem> result)
    {
        foreach (var item in items)
        {
            if (item.IsSelected && item.IsSelectableInTree) result.Add(item);
            CollectSelectedInTree(item.Children, result);
        }
    }

    private static FileTreeItem? FindSelectedInTree(FileTreeItem item)
    {
        if (item.IsSelected && item.IsSelectableInTree) return item;
        foreach (var child in item.Children)
        {
            var found = FindSelectedInTree(child);
            if (found != null) return found;
        }
        return null;
    }

    // ═══════════════════════════════════════════════════════════
    //  Language detection helper
    // ═══════════════════════════════════════════════════════════

    private static string GetLanguageForFile(string filePath)
    {
        var name = Path.GetFileName(filePath).ToLowerInvariant();

        // Handle special filenames without extensions
        if (name is "dockerfile" or ".gitignore" or ".dockerignore" or ".env"
            or ".editorconfig" or "makefile" or "cmakelists.txt")
            return "plaintext";

        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".cs" => "csharp",
            ".axaml" => "xml",
            ".xaml" => "xml",
            ".xml" => "xml",
            ".json" => "json",
            ".yaml" or ".yml" => "yaml",
            ".js" => "javascript",
            ".ts" => "typescript",
            ".html" => "html",
            ".css" => "css",
            ".md" => "markdown",
            ".sh" => "shell",
            ".bat" or ".cmd" => "bat",
            ".ps1" => "powershell",
            ".py" => "python",
            ".fs" => "fsharp",
            ".vb" => "vb",
            ".sql" => "sql",
            ".csproj" or ".fsproj" or ".vbproj" => "xml",
            ".sln" or ".slnx" => "plaintext",
            ".txt" or ".log" or ".csv" or ".cfg" or ".ini" or ".conf" => "plaintext",
            ".gitattributes" or ".gitmodules" => "plaintext",
            ".props" or ".targets" => "xml",
            ".razor" or ".cshtml" => "html",
            ".scss" or ".sass" or ".less" => "css",
            ".jsx" or ".tsx" => "javascript",
            ".rs" => "rust",
            ".go" => "go",
            ".java" => "java",
            ".cpp" or ".c" or ".h" or ".hpp" => "cpp",
            ".rb" => "ruby",
            ".php" => "php",
            ".swift" => "swift",
            ".kt" or ".kts" => "kotlin",
            ".toml" => "toml",
            _ => "plaintext"
        };
    }

    // ═══════════════════════════════════════════════════════════
    //  Image Project — Run & Render PNG (toolbar handlers)
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Public entry point for WelcomeWindow after creating a new image
    /// project: the folder is already loaded as the workspace via the
    /// <see cref="MainWindow(string?, string?)"/> constructor; this method
    /// additionally opens the given AXAML file in the editor.
    /// </summary>
    public void OpenImageProjectFile(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
        try { OpenFileInEditor(filePath); }
        catch { /* non-fatal — project tree is still usable */ }
    }    /// <summary>
    /// Hidden reusable host that renders the user's AXAML into a bitmap.
    /// Must be added to the visual tree (even off-screen) so layout works.
    /// </summary>
    private AxamlLiveHost? _imageRenderHost;

    private AxamlLiveHost GetOrCreateRenderHost()
    {
        if (_imageRenderHost != null) return _imageRenderHost;

        _imageRenderHost = new AxamlLiveHost
        {
            Width = 1,
            Height = 1,
            Opacity = 0,
            IsHitTestVisible = false
        };

        // Parent it to the window's visual tree so measurement works.
        if (this.Content is Control root)
        {
            if (root is Panel p) p.Children.Add(_imageRenderHost);
            else if (root is Decorator dec && dec.Child is Panel p2) p2.Children.Add(_imageRenderHost);
        }

        return _imageRenderHost;
    }

    private async System.Threading.Tasks.Task<string?> GetCurrentEditorTextAsync()
    {
        if (_insaitEditor == null) return null;
        try { return await _insaitEditor.GetContentAsync(); }
        catch { return _viewModel.ActiveTab?.Content; }
    }

    /// <summary>
    /// Image-project part tokens and the matching placeholder names in the
    /// main XAML/AXAML composition file.
    /// </summary>
    private static readonly (string Token, string PartName)[] ImageProjectPartDescriptors =
    {
        (".Top",    "TopPart"),
        (".Middle", "MiddlePart"),
        (".Bottom", "BottomPart"),
    };

    private static readonly string[] ImageProjectMarkupExtensions = { ".axaml", ".xaml" };

    private static bool IsImageProjectMarkupExtension(string? extension)
        => !string.IsNullOrWhiteSpace(extension) &&
           ImageProjectMarkupExtensions.Any(known => string.Equals(known, extension, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> EnumeratePreferredMarkupExtensions(string preferredExtension)
    {
        if (IsImageProjectMarkupExtension(preferredExtension))
            yield return preferredExtension;

        foreach (var extension in ImageProjectMarkupExtensions)
        {
            if (!string.Equals(extension, preferredExtension, StringComparison.OrdinalIgnoreCase))
                yield return extension;
        }
    }

    private static IEnumerable<(string Path, string PlaceholderName)> EnumerateCompositePartPaths(string mainFilePath)
    {
        var dir = Path.GetDirectoryName(mainFilePath);
        var stem = Path.GetFileNameWithoutExtension(mainFilePath);
        var extension = Path.GetExtension(mainFilePath);
        if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(stem) || !IsImageProjectMarkupExtension(extension))
            yield break;

        foreach (var (token, placeholderName) in ImageProjectPartDescriptors)
            yield return (Path.Combine(dir, stem + token + extension), placeholderName);
    }

    /// <summary>
    /// Given any file path inside an image project (main or any of the 3 parts),
    /// returns the path of the main XAML/AXAML file (the one with no .Top/.Middle/.Bottom token).
    /// Returns the input path unchanged if it doesn't look like a part.
    /// </summary>
    private static string ResolveMainAxamlPath(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return filePath;
        var dir  = Path.GetDirectoryName(filePath);
        var extension = Path.GetExtension(filePath);
        var stem = Path.GetFileNameWithoutExtension(filePath);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(stem) || !IsImageProjectMarkupExtension(extension))
            return filePath;

        foreach (var (token, _) in ImageProjectPartDescriptors)
        {
            if (!stem.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                continue;

            var mainStem = stem.Substring(0, stem.Length - token.Length);
            foreach (var candidateExtension in EnumeratePreferredMarkupExtensions(extension))
            {
                var mainCandidate = Path.Combine(dir, mainStem + candidateExtension);
                if (File.Exists(mainCandidate))
                    return mainCandidate;
            }

            return Path.Combine(dir, mainStem + extension);
        }

        return filePath;
    }

    /// <summary>
    /// Returns the most up-to-date text for the given file path:
    /// dirty content from an open editor tab takes precedence; otherwise reads from disk.
    /// </summary>
    private async System.Threading.Tasks.Task<string?> GetUpToDateTextForFileAsync(string filePath)
    {
        if (string.IsNullOrEmpty(filePath)) return null;

        // 1) Active tab — pull live from the editor surface (may be unsaved).
        var active = _viewModel.ActiveTab;
        if (active != null && string.Equals(active.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
        {
            var live = await GetCurrentEditorTextAsync();
            if (!string.IsNullOrWhiteSpace(live)) return live;
        }

        // 2) Any other open tab with unsaved edits.
        foreach (var tab in _viewModel.Tabs)
        {
            if (string.Equals(tab.FilePath, filePath, StringComparison.OrdinalIgnoreCase) && tab.IsDirty)
                return tab.Content;
        }

        // 3) Disk.
        try { return File.Exists(filePath) ? await File.ReadAllTextAsync(filePath) : null; }
        catch { return null; }
    }

    /// <summary>
     /// If the given file is the "main" of a 4-file image project (sibling
     /// *.Top.* / *.Middle.* / *.Bottom.* exist), returns a composed
     /// XAML string where the three named placeholders of the main file are
    /// filled with the root element of each part. Live, unsaved edits in open
    /// tabs are honoured. Returns <paramref name="mainText"/> unchanged when
    /// the file is not part of a composite project.
    /// </summary>
    private async System.Threading.Tasks.Task<string> ComposeCompositeAxamlAsync(string mainText, string? mainFilePath)
    {
        if (string.IsNullOrEmpty(mainFilePath)) return mainText;
        try
        {
            var partPaths = EnumerateCompositePartPaths(mainFilePath).ToList();
            if (partPaths.Count == 0) return mainText;

            var doc = XDocument.Parse(mainText, LoadOptions.PreserveWhitespace);
            if (doc.Root == null) return mainText;

            var injectedAnyPart = false;

            foreach (var (path, ctl) in partPaths)
            {
                var partText = await GetUpToDateTextForFileAsync(path);
                if (string.IsNullOrWhiteSpace(partText)) continue;

                if (InjectPartFromXaml(doc, ctl, partText))
                    injectedAnyPart = true;
            }

            return injectedAnyPart
                ? doc.ToString(SaveOptions.DisableFormatting)
                : mainText;
        }
        catch
        {
            return mainText;
        }
    }

    private static bool InjectPartFromXaml(XDocument doc, string contentControlName, string partXaml)
    {
        var target = FindNamedPlaceholder(doc, contentControlName);
        if (target == null) return false;

        var partRoot = TryCreateComposablePartRoot(partXaml);
        if (partRoot == null) return false;

        StripNamespaceDeclarationsRecursively(partRoot);

        target.RemoveNodes();
        target.Add(partRoot);
        return true;
    }

    private static XElement? FindNamedPlaceholder(XDocument doc, string placeholderName)
    {
        return doc.Descendants().FirstOrDefault(el =>
            el.Attributes().Any(a =>
                a.Name.LocalName == "Name" &&
                string.Equals(a.Value, placeholderName, StringComparison.Ordinal)));
    }

    private static XElement? TryCreateComposablePartRoot(string partXaml)
    {
        XDocument partDoc;
        try
        {
            partDoc = XDocument.Parse(partXaml, LoadOptions.PreserveWhitespace);
        }
        catch
        {
            return null;
        }

        if (partDoc.Root == null)
            return null;

        StripCompileTimeMarkup(partDoc.Root);

        var preparedRoot = partDoc.Root.Name.LocalName switch
        {
            "Window" or "UserControl" => RewriteComposableContainerRoot(partDoc.Root),
            "ContentControl" => ExtractPrimaryContentElement(partDoc.Root) ?? new XElement(partDoc.Root),
            _ => new XElement(partDoc.Root),
        };

        return preparedRoot;
    }

    private static XElement RewriteComposableContainerRoot(XElement root)
    {
        XNamespace avalonia = "https://github.com/avaloniaui";

        var nsDecls = root.Attributes().Where(a => a.IsNamespaceDeclaration).ToList();
        var styleEls = root.Elements().Where(e => e.Name.LocalName.EndsWith(".Styles", StringComparison.Ordinal)).ToList();
        var resourceEls = root.Elements().Where(e => e.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal)).ToList();
        var bgEls = root.Elements().Where(e => e.Name.LocalName.EndsWith(".Background", StringComparison.Ordinal)).ToList();
        var children = root.Elements().Where(e => !e.Name.LocalName.Contains('.')).ToList();

        var border = new XElement(avalonia + "Border");
        foreach (var nsDecl in nsDecls)
            border.Add(new XAttribute(nsDecl));

        foreach (var attrName in new[]
        {
            "Width", "Height", "MinWidth", "MinHeight", "MaxWidth", "MaxHeight",
            "Background", "Padding", "Margin", "HorizontalAlignment", "VerticalAlignment"
        })
        {
            CopyAttributeIfPresent(root, border, attrName);
        }

        if (styleEls.Count > 0)
        {
            var styles = new XElement(avalonia + "Border.Styles");
            foreach (var styleEl in styleEls)
                foreach (var child in styleEl.Elements())
                    styles.Add(new XElement(child));
            border.Add(styles);
        }

        var allResources = resourceEls.SelectMany(r => r.Elements()).ToList();
        if (allResources.Count > 0)
        {
            var resources = new XElement(avalonia + "Border.Resources");
            foreach (var resource in allResources)
                resources.Add(new XElement(resource));
            border.Add(resources);
        }

        foreach (var bgEl in bgEls)
        {
            var renamed = new XElement(avalonia + "Border.Background");
            foreach (var child in bgEl.Elements())
                renamed.Add(new XElement(child));
            border.Add(renamed);
        }

        if (children.Count == 1)
        {
            border.Add(new XElement(children[0]));
        }
        else if (children.Count > 1)
        {
            var grid = new XElement(avalonia + "Grid");
            foreach (var child in children)
                grid.Add(new XElement(child));
            border.Add(grid);
        }

        return border;
    }

    private static XElement? ExtractPrimaryContentElement(XElement root)
        => root.Elements().FirstOrDefault(e => !e.Name.LocalName.Contains('.')) is { } child
            ? new XElement(child)
            : null;

    private static void StripCompileTimeMarkup(XElement root)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        XNamespace d = "http://schemas.microsoft.com/expression/blend/2008";

        root.Attribute(x + "Class")?.Remove();
        root.Attribute(mc + "Ignorable")?.Remove();

        foreach (var attr in root.Attributes().Where(a => a.Name.Namespace == d).ToList())
            attr.Remove();
    }

    private static void StripNamespaceDeclarationsRecursively(XElement element)
    {
        foreach (var attr in element.Attributes().Where(a => a.IsNamespaceDeclaration).ToList())
            attr.Remove();

        foreach (var child in element.Elements())
            StripNamespaceDeclarationsRecursively(child);
    }

    private static void CopyAttributeIfPresent(XElement source, XElement target, string localName)
    {
        var attr = source.Attributes().FirstOrDefault(a => a.Name.LocalName == localName);
        if (attr != null)
            target.SetAttributeValue(attr.Name, attr.Value);
    }

    /// <summary>
    /// ▶ Run — opens an AXAML preview window for the **main** image-project
    /// file (composing in the Top/Middle/Bottom parts), regardless of which
    /// of the four files is currently active in the editor.
    /// </summary>
    private async void RunImage_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SwitchToolWindowPanel("build");
        try
        {
            var tab = _viewModel.ActiveTab;
            var payload = await BuildAxamlPreviewPayloadAsync(tab);
            if (payload == null)
            {
                var activePath = !string.IsNullOrWhiteSpace(tab?.FilePath) ? tab.FilePath : tab?.FileName;
                _viewModel.StatusText = "Run: cannot resolve a primary AXAML render target";
                AppendPreviewLog("Preview failed: cannot resolve a primary AXAML render target.");
                AddBottomPanelDiagnostic("AXAML-PREVIEW", "Cannot resolve a primary AXAML render target for preview.", activePath);
                return;
            }

            ShowOrUpdateAxamlPreviewWindow(payload.Value.MainPath, payload.Value.Content, activate: true);
            _viewModel.StatusText = $"Run: preview opened ({Path.GetFileName(payload.Value.MainPath)})";
            AppendPreviewLog($"Opened live preview for '{Path.GetFileName(payload.Value.MainPath)}'.");
            UpdatePreviewWorkspaceInfo();
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Run failed: {ex.Message}";
            AppendPreviewLog($"Preview failed: {ex.Message}");
            AddBottomPanelDiagnostic("AXAML-PREVIEW", ex.Message, _viewModel.ActiveTab?.FilePath);
        }
    }

    /// <summary>
    /// 🖼 Render PNG — renders the **main** image-project AXAML (with all
    /// parts composed in) into a single PNG saved next to the main file.
    /// Works whether the user is currently editing the main or any part.
    /// </summary>
    private async void RenderPng_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SwitchToolWindowPanel("run");
        try
        {
            var tab = _viewModel.ActiveTab;

            // Resolve the main AXAML to render.
            string? mainPath = !string.IsNullOrEmpty(tab?.FilePath) && AxamlDiagnosticService.IsAxamlFile(tab!.FilePath)
                ? ResolvePreferredImageProjectMainPath(tab.FilePath)
                : ResolveWorkspacePrimaryImageProjectFile();

            string? mainText = !string.IsNullOrEmpty(mainPath)
                ? await GetUpToDateTextForFileAsync(mainPath)
                : tab != null && AxamlDiagnosticService.IsAxamlFile(tab.FileName)
                    ? await GetCurrentEditorTextAsync()
                    : null;

            if (string.IsNullOrWhiteSpace(mainText))
            {
                _viewModel.StatusText = "Render PNG: nothing to render";
                AppendRunOutput($"[{DateTime.Now:HH:mm:ss}] Render aborted: nothing to render.{Environment.NewLine}");
                UpdateExportSummary(status: "Nothing to render");
                return;
            }

            // Resolve output PNG path.
            string outputPath;
            if (!string.IsNullOrEmpty(mainPath) && File.Exists(mainPath))
            {
                outputPath = Path.ChangeExtension(mainPath, ".png");
            }
            else
            {
                var sp = TopLevel.GetTopLevel(this)?.StorageProvider;
                if (sp == null)
                {
                    _viewModel.StatusText = "Render PNG: no storage provider";
                    AppendRunOutput($"[{DateTime.Now:HH:mm:ss}] Render failed: no storage provider.{Environment.NewLine}");
                    UpdateExportSummary(status: "Storage provider unavailable");
                    return;
                }
                var file = await sp.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title             = "Save icon PNG",
                    DefaultExtension  = "png",
                    SuggestedFileName = "icon.png",
                    FileTypeChoices   = new[]
                    {
                        new Avalonia.Platform.Storage.FilePickerFileType("PNG Image")
                        {
                            Patterns = new[] { "*.png" }
                        }
                    }
                });
                if (file == null) return;
                outputPath = file.Path.LocalPath;
            }

            // Determine canvas size: prefer viewmodel, fall back to 512×512.
            int w = _viewModel.CanvasWidth  > 0 ? _viewModel.CanvasWidth  : 512;
            int h = _viewModel.CanvasHeight > 0 ? _viewModel.CanvasHeight : 512;

            // Compose Top/Middle/Bottom into the main (uses live edits).
            var composed = await ComposeCompositeAxamlAsync(mainText!, mainPath);

            var host = GetOrCreateRenderHost();
            var bmp = await host.LoadAndRenderAsync(
                composed,
                new Avalonia.PixelSize(w, h),
                new Avalonia.Vector(96, 96),
                mainPath);

            if (bmp == null)
            {
                var error = host.LastError ?? "unknown error";
                _viewModel.StatusText = $"Render PNG failed: {error}";
                AppendRunOutput($"[{DateTime.Now:HH:mm:ss}] Render failed: {error}{Environment.NewLine}");
                UpdateExportSummary(status: "Render failed", width: w, height: h);
                AddBottomPanelDiagnostic("AXAML-EXPORT", error, mainPath);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            await using (var fs = File.Create(outputPath))
            {
                bmp.Save(fs);
            }

            _viewModel.StatusText =
                $"Saved {w}×{h} PNG → {outputPath}" +
                (mainPath != null ? $"  (rendered {Path.GetFileName(mainPath)})" : "");
            AppendRunOutput($"[{DateTime.Now:HH:mm:ss}] Saved {w}×{h} PNG → {outputPath}{Environment.NewLine}");
            UpdateExportSummary(outputPath, "PNG exported successfully", w, h);

            // Show the result in the existing image viewer (if available).
            try
            {
                var viewer = new ImageViewerWindow(outputPath);
                viewer.Show(this);
            }
            catch { /* viewer optional */ }
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Render PNG failed: {ex.Message}";
            AppendRunOutput($"[{DateTime.Now:HH:mm:ss}] Render failed: {ex.Message}{Environment.NewLine}");
            UpdateExportSummary(status: "Render failed");
            AddBottomPanelDiagnostic("AXAML-EXPORT", ex.Message, _viewModel.ActiveTab?.FilePath);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  UI Update Helpers
    // ═══════════════════════════════════════════════════════════

    private void UpdateTabButtonStyles()
    {
        foreach (var tab in _viewModel.Tabs)
        {
            // This method would update tab button styles based on diagnostic state
            // Implementation depends on how tabs are styled in the UI
        }
    }

    private void UpdateProblemsTabStyles()
    {
        // Update the Problems tab button style based on diagnostic counts
        var tabButton = this.FindControl<Button>("ProblemsTabButton");
        if (tabButton == null) return;

        bool hasErrors = _viewModel.ErrorsCount > 0;
        bool hasWarnings = _viewModel.WarningsCount > 0;

        if (hasErrors)
        {
            tabButton.Classes.Add("has-errors");
            tabButton.Classes.Remove("has-warnings");
        }
        else if (hasWarnings)
        {
            tabButton.Classes.Remove("has-errors");
            tabButton.Classes.Add("has-warnings");
        }
        else
        {
            tabButton.Classes.Remove("has-errors");
            tabButton.Classes.Remove("has-warnings");
        }
    }
}

