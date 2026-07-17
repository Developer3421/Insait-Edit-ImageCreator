using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Insait_Edit_ImageCreator;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator;

public partial class WelcomeWindow : Window
{
    private readonly RecentProjectsService _recentProjectsService;
    private ObservableCollection<RecentProjectItem> _recentProjects;
    private ObservableCollection<RecentProjectItem> _filteredProjects;

    public WelcomeWindow()
    {
        InitializeComponent();

        _recentProjectsService = new RecentProjectsService();
        _recentProjects = new ObservableCollection<RecentProjectItem>();
        _filteredProjects = new ObservableCollection<RecentProjectItem>();

        LoadRecentProjects();
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { ApplyLocalization(); LoadRecentProjects(); });
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        var appTitle = "Insait Edit ImageCreator";
        Title = $"{L("Welcome.WindowLabel")} - {appTitle}";

        var titleBarText = this.FindControl<TextBlock>("WelcomeTitleBarText");
        if (titleBarText != null) titleBarText.Text = L("Welcome.WindowLabel");

        var headerText = this.FindControl<TextBlock>("WelcomeHeaderText");
        if (headerText != null) headerText.Text = L("Welcome.Title");

        var subtitle = this.FindControl<TextBlock>("WelcomeSubtitleText");
        if (subtitle != null) subtitle.Text = L("Welcome.Subtitle");
        var version = this.FindControl<TextBlock>("WelcomeVersionText");
        if (version != null) version.Text = L("Welcome.Version");

        var newIconProjTitle = this.FindControl<TextBlock>("NewIconProjectTitle");
        if (newIconProjTitle != null) newIconProjTitle.Text = L("Welcome.NewIconProject");
        var newIconProjDesc = this.FindControl<TextBlock>("NewIconProjectDesc");
        if (newIconProjDesc != null) newIconProjDesc.Text = L("Welcome.NewIconProjectDesc");

        var openTitle = this.FindControl<TextBlock>("OpenTitle");
        if (openTitle != null) openTitle.Text = L("Welcome.Open");
        var openDesc = this.FindControl<TextBlock>("OpenDesc");
        if (openDesc != null) openDesc.Text = L("Welcome.OpenDesc");

        var cloneTitle = this.FindControl<TextBlock>("CloneTitle");
        if (cloneTitle != null) cloneTitle.Text = L("Welcome.CloneRepository");
        var cloneDesc = this.FindControl<TextBlock>("CloneDesc");
        if (cloneDesc != null) cloneDesc.Text = L("Welcome.CloneRepositoryDesc");

        var docLink = this.FindControl<Button>("DocLink");
        if (docLink != null) docLink.Content = L("Welcome.Documentation");
        var ghLink = this.FindControl<Button>("GitHubLink");
        if (ghLink != null) ghLink.Content = L("Welcome.GitHub");

        // ClearAllButton — оновлюємо текстову мітку всередині StackPanel
        var clearListText = this.FindControl<TextBlock>("ClearListText");
        if (clearListText != null) clearListText.Text = L("Welcome.ClearList");

        var searchBox = this.FindControl<TextBox>("SearchBox");
        if (searchBox != null) searchBox.PlaceholderText = L("Welcome.SearchRecent");

        var recentHeader = this.FindControl<TextBlock>("RecentProjectsHeader");
        if (recentHeader != null) recentHeader.Text = L("Welcome.RecentProjects");

        var emptyStateTitle = this.FindControl<TextBlock>("EmptyStateTitle");
        if (emptyStateTitle != null) emptyStateTitle.Text = L("RecentProjectsWindow.EmptyTitle");
        var emptyStateSubtitle = this.FindControl<TextBlock>("EmptyStateSubtitle");
        if (emptyStateSubtitle != null) emptyStateSubtitle.Text = L("RecentProjectsWindow.EmptySubtitle");
    }

    private void LoadRecentProjects()
    {
        _recentProjects.Clear();
        var projects = _recentProjectsService.GetRecentProjects();

        foreach (var project in projects)
        {
            _recentProjects.Add(project);
        }

        UpdateFilteredProjects();
        UpdateEmptyState();
    }

    private void UpdateFilteredProjects(string? filter = null)
    {
        _filteredProjects.Clear();

        var projects = string.IsNullOrWhiteSpace(filter)
            ? _recentProjects
            : _recentProjects.Where(p =>
                p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                p.Path.Contains(filter, StringComparison.OrdinalIgnoreCase));

        foreach (var project in projects)
        {
            _filteredProjects.Add(project);
        }

        var list = this.FindControl<ItemsControl>("RecentProjectsList");
        if (list != null)
        {
            list.ItemsSource = _filteredProjects;
        }

        UpdateEmptyState();
    }

    private void UpdateEmptyState()
    {
        var emptyState = this.FindControl<StackPanel>("EmptyState");
        var list = this.FindControl<ItemsControl>("RecentProjectsList");

        if (emptyState != null && list != null)
        {
            var isEmpty = !_filteredProjects.Any();
            emptyState.IsVisible = isEmpty;
            list.IsVisible = !isEmpty;
        }
    }

    #region Title Bar

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    #endregion

    #region Action Buttons

    private async void NewIconProject_Click(object? sender, RoutedEventArgs e)
    {
        var win = new NewProjectWindow();
        var result = await win.ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result))
        {
            OpenProjectAndShowMainWindow(result);
        }
    }

    private async Task PickFolderAndCreateIconProjectAsync()
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;

        // Pre-compute a default parent folder (user "source/repos" if it exists, else Desktop).
        var defaultParent = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "source", "repos");
        if (!Directory.Exists(defaultParent))
            defaultParent = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        // Ask the user for folder + name in a SINGLE dialog.
        var result = await ShowNewImageProjectDialogAsync(defaultParent, "NewIcon");
        if (result == null) return;

        var (parentFolder, projectName) = result.Value;
        if (string.IsNullOrWhiteSpace(projectName) || string.IsNullOrWhiteSpace(parentFolder))
            return;

        try
        {
            Directory.CreateDirectory(parentFolder);
            var templates     = new FileTemplateService();
            var mainAxamlPath = await templates.CreateImageProjectAsync(parentFolder, projectName, size: 512);

            // Open MainWindow on the PROJECT FOLDER so the file tree picks up
            // all four AXAML files (main + Top/Middle/Bottom), then open the main.
            var projectDir = Path.GetDirectoryName(mainAxamlPath) ?? parentFolder;
            _recentProjectsService.AddRecentProject(projectDir);

            var mainWindow = new MainWindow(projectDir);
            mainWindow.Show();

            // Open the main AXAML after the window is ready.
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => mainWindow.OpenImageProjectFile(mainAxamlPath),
                Avalonia.Threading.DispatcherPriority.Background);

            Close();
        }
        catch
        {
            // Fallback: open the parent folder so the user can retry.
            OpenProjectAndShowMainWindow(parentFolder);
        }
    }

    /// <summary>
    /// Single dialog that asks the user for both the parent folder and the
    /// image-project name. Built programmatically — no new AXAML/.cs files.
    /// Returns (folder, name) on OK, null on Cancel.
    /// </summary>
    private async Task<(string Folder, string Name)?> ShowNewImageProjectDialogAsync(
        string defaultFolder, string defaultName)
    {
        var tcs = new TaskCompletionSource<(string, string)?>();

        var folderBox = new TextBox { Text = defaultFolder, MinWidth = 340 };
        var nameBox   = new TextBox { Text = MakeUniqueProjectName(defaultFolder, defaultName) };
        var browseBtn = new Button  { Content = "Browse…", Margin = new Thickness(6, 0, 0, 0) };

        // Preview label — live-updates as the user types.
        var previewText = new TextBlock
        {
            FontSize   = 11,
            Margin     = new Thickness(0, 4, 0, 0),
            Foreground = new SolidColorBrush(Color.Parse("#FF9E90B0"))
        };
        void UpdatePreview()
        {
            var folder = folderBox.Text?.Trim() ?? "";
            var name   = nameBox.Text?.Trim()   ?? "";
            previewText.Text = string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(name)
                ? "Pick a folder and a project name."
                : $"Will create: {Path.Combine(folder, name)}\\{name}.axaml  (+ {name}.Top.axaml, {name}.Middle.axaml, {name}.Bottom.axaml)";
        }
        folderBox.TextChanged += (_, _) => UpdatePreview();
        nameBox.TextChanged   += (_, _) => UpdatePreview();
        UpdatePreview();

        var folderRow = new DockPanel();
        DockPanel.SetDock(browseBtn, Dock.Right);
        folderRow.Children.Add(browseBtn);
        folderRow.Children.Add(folderBox);

        var okBtn     = new Button { Content = "Create",  Width = 96, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancelBtn = new Button { Content = "Cancel",  Width = 96, IsCancel = true };

        var buttons = new StackPanel
        {
            Orientation         = Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Margin              = new Thickness(0, 16, 0, 0)
        };
        buttons.Children.Add(okBtn);
        buttons.Children.Add(cancelBtn);

        var layout = new StackPanel { Margin = new Thickness(18), Spacing = 6 };
        layout.Children.Add(new TextBlock
        {
            Text       = "New Image Project",
            FontSize   = 18,
            FontWeight = FontWeight.SemiBold,
            Margin     = new Thickness(0, 0, 0, 10)
        });
        layout.Children.Add(new TextBlock { Text = "Location:", FontWeight = FontWeight.SemiBold });
        layout.Children.Add(folderRow);
        layout.Children.Add(new TextBlock { Text = "Project name:", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        layout.Children.Add(nameBox);
        layout.Children.Add(previewText);
        layout.Children.Add(buttons);

        var dialog = new Window
        {
            Title                     = "New Image Project",
            Width                     = 560,
            Height                    = 260,
            CanResize                 = false,
            WindowStartupLocation     = WindowStartupLocation.CenterOwner,
            Content                   = layout,
            Background                = new SolidColorBrush(Color.Parse("#FF1F1A24")),
            Foreground                = new SolidColorBrush(Color.Parse("#FFF0E8F4"))
        };

        browseBtn.Click += async (_, _) =>
        {
            var tl = GetTopLevel(dialog);
            if (tl == null) return;
            var start = Directory.Exists(folderBox.Text?.Trim() ?? "") ? folderBox.Text!.Trim() : defaultFolder;
            var folders = await tl.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title         = "Select parent folder",
                AllowMultiple = false,
                SuggestedStartLocation = Directory.Exists(start)
                    ? await tl.StorageProvider.TryGetFolderFromPathAsync(start)
                    : null
            });
            if (folders.Count > 0)
            {
                folderBox.Text = folders[0].Path.LocalPath;
                nameBox.Text   = MakeUniqueProjectName(folderBox.Text!, defaultName);
                UpdatePreview();
            }
        };

        okBtn.Click += (_, _) =>
        {
            var folder = folderBox.Text?.Trim();
            var name   = nameBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(name))
            {
                previewText.Foreground = new SolidColorBrush(Color.Parse("#FFF38BA8"));
                previewText.Text = "Folder and name are required.";
                return;
            }
            tcs.TrySetResult((folder, name));
            dialog.Close();
        };

        cancelBtn.Click += (_, _) =>
        {
            tcs.TrySetResult(null);
            dialog.Close();
        };

        dialog.Closed += (_, _) => tcs.TrySetResult(tcs.Task.IsCompleted ? tcs.Task.Result : null);

        await dialog.ShowDialog(this);
        return await tcs.Task;
    }

    private static string MakeUniqueProjectName(string parentFolder, string baseName)
    {
        if (string.IsNullOrWhiteSpace(parentFolder) || !Directory.Exists(parentFolder))
            return baseName;

        var name    = baseName;
        var counter = 1;
        while (Directory.Exists(Path.Combine(parentFolder, name)))
            name = $"{baseName}{counter++}";
        return name;
    }

    private async void OpenProject_Click(object? sender, RoutedEventArgs e)
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Image (AXAML icon)",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("AXAML Image") { Patterns = new[] { "*.axaml", "*.xaml" } },
                new FilePickerFileType("All Files")   { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count > 0)
        {
            var filePath = files[0].Path.LocalPath;
            OpenProjectAndShowMainWindow(filePath);
        }
    }

    private async void CloneRepository_Click(object? sender, RoutedEventArgs e)
    {
        var cloneWindow = new CloneRepositoryWindow();
        var result = await cloneWindow.ShowDialog<string?>(this);

        if (!string.IsNullOrEmpty(result))
        {
            // Prefer the main image-project entry file; fall back to the folder itself.
            var imageFile = FindImageProjectEntryFile(result);
            OpenProjectAndShowMainWindow(imageFile ?? result);
        }
    }

    private static bool IsImageProjectMarkupFile(string path)
    {
        var extension = Path.GetExtension(path);
        return string.Equals(extension, ".axaml", StringComparison.OrdinalIgnoreCase)
               || string.Equals(extension, ".xaml", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveMainImageProjectFile(string filePath)
    {
        if (!File.Exists(filePath) || !IsImageProjectMarkupFile(filePath))
            return filePath;

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            var configured = ImageProjectManifestService.EnsureManifest(directory, filePath);
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
                return configured;
        }

        var extension = Path.GetExtension(filePath);
        var stem = Path.GetFileNameWithoutExtension(filePath);

        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(stem))
            return filePath;

        foreach (var token in new[] { ".Top", ".Middle", ".Bottom" })
        {
            if (!stem.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                continue;

            var mainStem = stem.Substring(0, stem.Length - token.Length);
            foreach (var candidateExtension in new[] { extension, extension.Equals(".axaml", StringComparison.OrdinalIgnoreCase) ? ".xaml" : ".axaml" })
            {
                var candidate = Path.Combine(directory, mainStem + candidateExtension);
                if (File.Exists(candidate))
                    return candidate;
            }

            return Path.Combine(directory, mainStem + extension);
        }

        return filePath;
    }

    private static string? FindImageProjectEntryFile(string directory)
    {
        return ImageProjectManifestService.FindEntryFile(directory);
    }

    #endregion

    #region Recent Projects

    private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        var searchBox = sender as TextBox;
        UpdateFilteredProjects(searchBox?.Text);
    }

    private void ClearRecent_Click(object? sender, RoutedEventArgs e)
    {
        _recentProjectsService.ClearRecentProjects();
        LoadRecentProjects();
    }

    private void RecentProject_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string path)
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                OpenProjectAndShowMainWindow(path);
            }
            else
            {
                // Project no longer exists - ask to remove
                // For now, just remove it
                _recentProjectsService.RemoveRecentProject(path);
                LoadRecentProjects();
            }
        }
    }

    #endregion

    #region Footer Links

    private void Documentation_Click(object? sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/Developer3421/InsaitIDECScharpDocumentation");
    }

    private void GitHub_Click(object? sender, RoutedEventArgs e)
    {
        OpenUrl("https://github.com/Developer3421/Insait-Edit-C-Sharp");
    }


    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore errors opening URL
        }
    }

    #endregion

    #region Helpers

    private void OpenProjectAndShowMainWindow(string projectPath)
    {
        if (TryResolveImageProjectOpenTarget(projectPath, out var workspacePath, out var fileToOpen))
        {
            _recentProjectsService.AddRecentProject(workspacePath);

            var imageWindow = new MainWindow(workspacePath);
            imageWindow.Show();

            if (!string.IsNullOrWhiteSpace(fileToOpen) && File.Exists(fileToOpen))
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(
                    () => imageWindow.OpenImageProjectFile(fileToOpen),
                    Avalonia.Threading.DispatcherPriority.Background);
            }

            Close();
            return;
        }

        // Fallback for non-image legacy paths.
        _recentProjectsService.AddRecentProject(projectPath);

        var mainWindow = new MainWindow(projectPath);
        mainWindow.Show();

        // Close welcome window
        Close();
    }

    private static bool TryResolveImageProjectOpenTarget(string projectPath, out string workspacePath, out string? fileToOpen)
    {
        workspacePath = projectPath;
        fileToOpen = null;

        if (string.IsNullOrWhiteSpace(projectPath))
            return false;

        if (Directory.Exists(projectPath))
        {
            var fullDirectory = Path.GetFullPath(projectPath);
            workspacePath = fullDirectory;
            fileToOpen = FindImageProjectEntryFile(fullDirectory);
            return !string.IsNullOrWhiteSpace(fileToOpen);
        }

        if (!File.Exists(projectPath) || !IsImageProjectMarkupFile(projectPath))
            return false;

        var normalizedFile = ResolveMainImageProjectFile(Path.GetFullPath(projectPath));
        var directory = Path.GetDirectoryName(normalizedFile) ?? Path.GetDirectoryName(projectPath);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return false;

        workspacePath = directory;
        fileToOpen = File.Exists(normalizedFile) ? normalizedFile : projectPath;
        return true;
    }

    #endregion
}

/// <summary>
/// Represents a recent project item for display
/// </summary>
public class RecentProjectItem
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Icon { get; set; } = "📁";
    public IBrush IconBackground { get; set; } = new SolidColorBrush(Color.Parse("#30CBA6F7"));
    public string LastOpened { get; set; } = string.Empty;
    public string ProjectType { get; set; } = string.Empty;
}

