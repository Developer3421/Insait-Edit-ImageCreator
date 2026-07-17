using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator;

public partial class NewProjectWindow : Window
{
    private readonly string _defaultLocation;
    private readonly string? _currentSolutionPath;
    private string _selectedTemplate = "image-project";

    public string? CreatedProjectPath { get; private set; }

    public NewProjectWindow() : this(null)
    {
    }

    public NewProjectWindow(string? currentSolutionPath)
    {
        InitializeComponent();

        _currentSolutionPath = currentSolutionPath;

        _defaultLocation = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "source", "repos");

        var locationBox = this.FindControl<TextBox>("LocationBox");
        if (locationBox != null)
        {
            if (!string.IsNullOrEmpty(_currentSolutionPath))
            {
                var slnDir = Path.GetDirectoryName(_currentSolutionPath);
                locationBox.Text = !string.IsNullOrEmpty(slnDir) ? slnDir : _defaultLocation;
            }
            else
            {
                locationBox.Text = _defaultLocation;
            }
        }

        UpdateProjectPathPreview();
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        var l = (Func<string, string>)LocalizationService.Get;
        Title = l("NewProject.Title");
        var titleBar = this.FindControl<TextBlock>("TitleBarText");
        if (titleBar != null) titleBar.Text = l("NewProject.Title");
        var configure = this.FindControl<TextBlock>("ConfigureText");
        if (configure != null) configure.Text = l("NewProject.Configure");
        var projLabel = this.FindControl<TextBlock>("ProjectNameLabel");
        if (projLabel != null) projLabel.Text = l("NewProject.ProjectName");
        var locLabel = this.FindControl<TextBlock>("LocationLabel");
        if (locLabel != null) locLabel.Text = l("NewProject.Location");
        var gitRepo = this.FindControl<TextBlock>("CreateGitRepoText");
        if (gitRepo != null) gitRepo.Text = l("NewProject.CreateGitRepo");
        var browseBtn = this.FindControl<Button>("BrowseButton");
        if (browseBtn != null) browseBtn.Content = l("Common.Browse");
        var cancelBtn = this.FindControl<Button>("CancelButton");
        if (cancelBtn != null) cancelBtn.Content = l("NewProject.Cancel");
        var createBtn = this.FindControl<Button>("CreateButton");
        if (createBtn != null) createBtn.Content = l("NewProject.Create");
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void BrowseLocation_Click(object? sender, RoutedEventArgs e)
    {
        var topLevel = GetTopLevel(this);
        if (topLevel == null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Location",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            var locationBox = this.FindControl<TextBox>("LocationBox");
            if (locationBox != null)
            {
                locationBox.Text = folders[0].Path.LocalPath;
            }
            UpdateProjectPathPreview();
        }
    }

    private void UpdateProjectPathPreview()
    {
        var projectNameBox = this.FindControl<TextBox>("ProjectNameBox");
        var locationBox = this.FindControl<TextBox>("LocationBox");
        var previewText = this.FindControl<TextBlock>("ProjectPathPreview");

        if (projectNameBox == null || locationBox == null || previewText == null)
            return;

        var projectName = projectNameBox.Text ?? "MyImageProject";
        var location = locationBox.Text ?? _defaultLocation;

        var projectDir = Path.Combine(location, projectName);
        var mainAxamlPath = Path.Combine(projectDir, $"{projectName}.axaml");
        previewText.Text = $"Will create: {mainAxamlPath} (+ {projectName}.Top.axaml, {projectName}.Middle.axaml, {projectName}.Bottom.axaml)";
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Template_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string template)
        {
            _selectedTemplate = template;

            var templates = new[] { "ImageProjectTemplate", "AvaloniaTemplate",
                                    "FSharpConsoleTemplate", "FSharpEmptyTemplate",
                                    "WinFormsTemplate", "CSharpEmptyTemplate" };
            foreach (var name in templates)
            {
                var btn = this.FindControl<Button>(name);
                if (btn != null)
                {
                    btn.Classes.Remove("selected");
                }
            }
            button.Classes.Add("selected");
        }
    }

    public void SelectTemplate(string template)
    {
        _selectedTemplate = template;

        var templateToButton = new Dictionary<string, string>
        {
            { "image-project", "ImageProjectTemplate" },
            { "avalonia", "AvaloniaTemplate" },
            { "fsharp-console", "FSharpConsoleTemplate" },
            { "fsharp-empty", "FSharpEmptyTemplate" },
            { "winforms", "WinFormsTemplate" },
            { "csharp-empty", "CSharpEmptyTemplate" },
        };

        var templates = new[] { "ImageProjectTemplate", "AvaloniaTemplate",
                                "FSharpConsoleTemplate", "FSharpEmptyTemplate",
                                "WinFormsTemplate", "CSharpEmptyTemplate" };
        foreach (var name in templates)
        {
            var btn = this.FindControl<Button>(name);
            if (btn != null)
            {
                btn.Classes.Remove("selected");
            }
        }

        if (templateToButton.TryGetValue(template, out var buttonName))
        {
            var btn = this.FindControl<Button>(buttonName);
            if (btn != null)
            {
                btn.Classes.Add("selected");
            }
        }
    }

    private async void Create_Click(object? sender, RoutedEventArgs e)
    {
        var projectNameBox = this.FindControl<TextBox>("ProjectNameBox");
        var locationBox = this.FindControl<TextBox>("LocationBox");
        var createGit = this.FindControl<CheckBox>("CreateGitRepo");
        var previewText = this.FindControl<TextBlock>("ProjectPathPreview");

        if (projectNameBox == null || locationBox == null) return;

        var projectName = projectNameBox.Text?.Trim() ?? "MyImageProject";
        var location = locationBox.Text?.Trim() ?? _defaultLocation;

        if (string.IsNullOrWhiteSpace(projectName))
        {
            return;
        }

        try
        {
            var templates = new FileTemplateService();
            var mainAxamlPath = await templates.CreateImageProjectAsync(location, projectName, size: 512);

            if (!string.IsNullOrEmpty(mainAxamlPath))
            {
                // Initialize git if requested
                if (createGit?.IsChecked == true)
                {
                    var projectCreationGitService = new ProjectCreationGitService();
                    var gitSetupResult = await projectCreationGitService.EnsureRepositoryWithInitialCommitAsync(
                        Path.GetDirectoryName(mainAxamlPath) ?? location);
                    if (!gitSetupResult.Success)
                    {
                        Debug.WriteLine($"Git setup failed: {gitSetupResult.Error}");
                    }
                }

                CreatedProjectPath = mainAxamlPath;
                Close(mainAxamlPath);
            }
            else
            {
                if (previewText != null)
                    previewText.Text = "Error: Failed to create image project";
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error creating image project: {ex.Message}");
            if (previewText != null)
                previewText.Text = $"Error: {ex.Message}";
        }
    }
}

