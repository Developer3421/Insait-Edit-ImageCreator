using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator;

public partial class MenuWindow : Window
{
    private readonly MainWindow _mainWindow;
    private readonly Dictionary<string, Button> _categoryButtons = new();

    public MenuWindow()
    {
        InitializeComponent();
        _mainWindow = null!;
    }

    public MenuWindow(MainWindow mainWindow)
    {
        InitializeComponent();
        _mainWindow = mainWindow;

        Title = LocalizationService.Get("Menu.Title");
        var titleText = this.FindControl<TextBlock>("MenuTitleText");
        if (titleText != null)
            titleText.Text = LocalizationService.Get("Menu.Title");

        // Restore focus to main window when this window closes
        this.Closed += (_, _) => _mainWindow.Activate();

        InitializeCategories();
        ShowCategory("File");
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

    private void InitializeCategories()
    {
        var categoriesPanel = this.FindControl<StackPanel>("CategoriesPanel");
        if (categoriesPanel == null) return;

        var categories = new[]
        {
            ("📁", "File", LocalizationService.Get("Menu.File")),
            ("✏️", "Edit", LocalizationService.Get("Menu.Edit")),
            ("👁️", "View", LocalizationService.Get("Menu.View")),
            ("🖼️", "Image", LocalizationService.Get("Menu.Image")),
            ("🔧", "Tools", LocalizationService.Get("Menu.Tools")),
            ("🌐", "Language", LocalizationService.Get("Lang.Language")),
            ("ℹ️", "About", LocalizationService.Get("Menu.AboutCat")),
            ("📧", "Complaint", LocalizationService.Get("Menu.AiComplaintCat")),
        };

        foreach (var (icon, key, label) in categories)
        {
            var btn = new Button
            {
                Classes = { "menu-category" },
                Content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = icon,
                            FontSize = 16,
                            FontFamily = new FontFamily("Segoe UI Emoji"),
                            Margin = new Thickness(0, 0, 10, 0),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = label,
                            FontSize = 13,
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                        }
                    }
                }
            };

            btn.Click += (_, _) => ShowCategory(key);
            _categoryButtons[key] = btn;
            categoriesPanel.Children.Add(btn);
        }

        // Set first category as active
        if (_categoryButtons.ContainsKey("File"))
        {
            _categoryButtons["File"].Classes.Add("active");
        }
    }

    private void ShowCategory(string categoryName)
    {
        // Update active button
        foreach (var kvp in _categoryButtons)
        {
            kvp.Value.Classes.Remove("active");
        }
        if (_categoryButtons.ContainsKey(categoryName))
        {
            _categoryButtons[categoryName].Classes.Add("active");
        }

        // Update content
        var contentPanel = this.FindControl<StackPanel>("ContentPanel");
        if (contentPanel == null) return;

        contentPanel.Children.Clear();

        switch (categoryName)
        {
            case "File":
                CreateFileContent(contentPanel);
                break;
            case "Edit":
                CreateEditContent(contentPanel);
                break;
            case "View":
                CreateViewContent(contentPanel);
                break;
            case "Image":
                CreateImageContent(contentPanel);
                break;
            case "Tools":
                CreateToolsContent(contentPanel);
                break;
            case "Language":
                CreateLanguageContent(contentPanel);
                break;
            case "About":
                CreateAboutContent(contentPanel);
                break;
            case "Complaint":
                CreateComplaintContent(contentPanel);
                break;
        }
    }

    private void CreateFileContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.ImageProjects"));
        AddMenuItem(panel, LocalizationService.Get("Menu.NewImageProject"), "Ctrl+Shift+N", async () => await _mainWindow.ExecuteMenuAction("NewImageProject"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenImageProject"), "Ctrl+Shift+O", async () => await _mainWindow.ExecuteMenuAction("OpenImageProject"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenFolder"), "", async () => await _mainWindow.ExecuteMenuAction("OpenFolder"));
        AddMenuItem(panel, LocalizationService.Get("Menu.RecentProjects"), "", async () => await _mainWindow.ExecuteMenuAction("OpenRecentProjects"));

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("Menu.ProjectFiles"));
        AddMenuItem(panel, LocalizationService.Get("Menu.AddNewItem"), "", async () => await _mainWindow.ExecuteMenuAction("AddNewItem"));
        AddMenuItem(panel, LocalizationService.Get("Menu.NewFile"), "Ctrl+N", async () => await _mainWindow.ExecuteMenuAction("NewFile"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenFile"), "Ctrl+O", async () => await _mainWindow.ExecuteMenuAction("OpenFile"));

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("Menu.Save"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Save"), "Ctrl+S", async () => await _mainWindow.ExecuteMenuAction("Save"));
        AddMenuItem(panel, LocalizationService.Get("Menu.SaveAs"), "", async () => await _mainWindow.ExecuteMenuAction("SaveAs"));
        AddMenuItem(panel, LocalizationService.Get("Menu.SaveAll"), "Ctrl+Shift+S", async () => await _mainWindow.ExecuteMenuAction("SaveAll"));
    }

    private void CreateEditContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.UndoRedo"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Undo"), "Ctrl+Z", async () => await _mainWindow.ExecuteMenuAction("Undo"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Redo"), "Ctrl+Y", async () => await _mainWindow.ExecuteMenuAction("Redo"));

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("Menu.FindReplace"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Find"), "Ctrl+F", async () => await _mainWindow.ExecuteMenuAction("Find"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Replace"), "Ctrl+H", async () => await _mainWindow.ExecuteMenuAction("Replace"));
        AddMenuItem(panel, LocalizationService.Get("Menu.FindInFiles"), "Ctrl+Shift+F", async () => await _mainWindow.ExecuteMenuAction("FindInFiles"));

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("Menu.Code"));
        AddMenuItem(panel, LocalizationService.Get("Menu.FormatDocument"), "", async () => await _mainWindow.ExecuteMenuAction("FormatDocument"));
    }

    private void CreateViewContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.Panels"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Explorer"), "Ctrl+Shift+E", async () => await _mainWindow.ExecuteMenuAction("ShowExplorer"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Search"), "Ctrl+P", async () => await _mainWindow.ExecuteMenuAction("ShowSearch"));
        AddMenuItem(panel, LocalizationService.Get("Menu.SourceControl"), "Ctrl+Shift+G", async () => await _mainWindow.ExecuteMenuAction("ShowSourceControl"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Problems"), "", async () => await _mainWindow.ExecuteMenuAction("ShowProblems"));

        AddSeparator(panel);

        AddHeader(panel, LocalizationService.Get("Menu.FocusLayout"));
        AddMenuItem(panel, LocalizationService.Get("Menu.ToggleLeftPanel"), "Ctrl+Shift+E", async () => await _mainWindow.ExecuteMenuAction("ToggleLeftPanel"));
        AddMenuItem(panel, LocalizationService.Get("Menu.ToggleAIPanel"), "Ctrl+Shift+I", async () => await _mainWindow.ExecuteMenuAction("ToggleRightPanel"));
        AddMenuItem(panel, LocalizationService.Get("Menu.ZenMode"), "Ctrl+Shift+Z", async () => await _mainWindow.ExecuteMenuAction("ToggleZenMode"));

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("Menu.Window"));
        AddMenuItem(panel, LocalizationService.Get("Menu.Minimize"), "", async () => await _mainWindow.ExecuteMenuAction("Minimize"));
        AddMenuItem(panel, LocalizationService.Get("Menu.MaximizeRestore"), "", async () => await _mainWindow.ExecuteMenuAction("ToggleMaximize"));
    }

    private void CreateImageContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.Preview"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenLivePreview"), "F5", async () => await _mainWindow.ExecuteMenuAction("OpenLivePreview"));
        AddMenuItem(panel, LocalizationService.Get("Menu.PreviewAxaml"), "Ctrl+Shift+P", async () => await _mainWindow.ExecuteMenuAction("PreviewAxaml"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenPreviewPanel"), "", async () => await _mainWindow.ExecuteMenuAction("OpenPreviewPanel"));

        AddSeparator(panel);

        AddHeader(panel, LocalizationService.Get("Menu.Export"));
        AddMenuItem(panel, LocalizationService.Get("Menu.RenderPng"), "Ctrl+Shift+R", async () => await _mainWindow.ExecuteMenuAction("RenderPng"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenExportPanel"), "", async () => await _mainWindow.ExecuteMenuAction("OpenExportPanel"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenExportedImage"), "", async () => await _mainWindow.ExecuteMenuAction("OpenLastExportedImage"));
        AddMenuItem(panel, LocalizationService.Get("Menu.OpenExportFolder"), "", async () => await _mainWindow.ExecuteMenuAction("OpenLastExportFolder"));

        AddSeparator(panel);

        AddHeader(panel, LocalizationService.Get("Menu.Analysis"));
        AddMenuItem(panel, LocalizationService.Get("Menu.AnalyzeCode"), "Ctrl+Shift+A", async () => await _mainWindow.ExecuteMenuAction("Analyze"));
    }


    private void CreateToolsContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.ToolsHeader"));
        AddMenuItem(panel, LocalizationService.Get("Menu.RefreshFileTree"), "", async () => await _mainWindow.ExecuteMenuAction("RefreshFileTree"));
        AddMenuItem(panel, LocalizationService.Get("Menu.RecentProjects"), "", async () => await _mainWindow.ExecuteMenuAction("OpenRecentProjects"));
    }


    private void CreateLanguageContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Lang.Language"));

        var languages = new[]
        {
            (LocalizationService.AppLanguage.English,   "🇬🇧", LocalizationService.Get("Lang.English")),
            (LocalizationService.AppLanguage.Ukrainian,  "🇺🇦", LocalizationService.Get("Lang.Ukrainian")),
            (LocalizationService.AppLanguage.German,     "🇩🇪", LocalizationService.Get("Lang.German")),
            (LocalizationService.AppLanguage.Russian,    "🇷🇺", LocalizationService.Get("Lang.Russian")),
            (LocalizationService.AppLanguage.Turkish,    "🇹🇷", LocalizationService.Get("Lang.Turkish")),
        };

        foreach (var (lang, flag, label) in languages)
        {
            // A standard language is only "active" when no custom language is loaded
            var isActive = LocalizationService.CurrentLanguage == lang
                           && GitHubCopilotService.LoadedLanguageName == null;
            var text = $"{flag}  {label}" + (isActive ? "  ✓" : "");
            AddMenuItem(panel, text, "", () =>
            {
                LocalizationService.CurrentLanguage = lang;
                Close();
            });
        }

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("GitHub.CustomLanguages"));

        // List custom languages from the translations folder
        var customLangs = GitHubCopilotService.GetAvailableCustomLanguages();
        foreach (var langName in customLangs)
        {
            var name = langName;
            var isLoaded = GitHubCopilotService.LoadedLanguageName == name;
            var label = $"🌐  {name}" + (isLoaded ? "  ✓" : "");
            AddMenuItem(panel, label, "", () =>
            {
                GitHubCopilotService.LoadCustomDictionary(name);
                LocalizationService.SaveCustomLanguageName(name);
                LocalizationService.NotifyLanguageChanged();
                Close();
            });
        }

        AddMenuItem(panel, $"➕  {LocalizationService.Get("GitHub.AddCustomLanguage")}", "", async () =>
        {
            var dialog = new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = LocalizationService.Get("GitHub.SelectAxamlFile"),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new Avalonia.Platform.Storage.FilePickerFileType("AXAML files")
                    {
                        Patterns = new[] { "*.axaml" }
                    }
                }
            };

            var files = await _mainWindow.StorageProvider.OpenFilePickerAsync(dialog);
            if (files.Count > 0)
            {
                var path = files[0].Path.LocalPath;
                var imported = GitHubCopilotService.ImportDictionaryFile(path);
                if (imported != null)
                {
                    GitHubCopilotService.LoadCustomDictionary(imported);
                    LocalizationService.SaveCustomLanguageName(imported);
                    LocalizationService.NotifyLanguageChanged();
                }
            }

            Close();
        });

        // Sync option — available when a custom language is loaded
        if (GitHubCopilotService.LoadedLanguageName != null)
        {
            var langName = GitHubCopilotService.LoadedLanguageName;
            AddMenuItem(panel, $"🔄  {LocalizationService.Get("GitHub.SyncDictionary")}", "", async () =>
            {
                try
                {
                    var count = await GitHubCopilotService.SyncFromEnglishAsync(langName);
                    var msg = count > 0
                        ? string.Format(LocalizationService.Get("GitHub.SyncedDone"), count)
                        : LocalizationService.Get("GitHub.SyncedUpToDate");
                    _mainWindow.SetStatusText(msg);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Menu] Sync failed: {ex.Message}");
                }
                Close();
            });
        }

        AddSeparator(panel);
        AddHeader(panel, LocalizationService.Get("GitHub.ControlPanel"));

        AddMenuItem(panel, $"🚀  {LocalizationService.Get("GitHub.LaunchCopilot")}", "", async () =>
        {
            try { await GitHubCopilotService.EnsureEnglishDictionaryAsync(); } catch { /* non-fatal */ }
            GitHubCopilotService.LaunchCopilotCli();
            Close();
        });


        AddMenuItem(panel, $"📂  {LocalizationService.Get("GitHub.OpenTranslationsFolder")}", "", async () =>
        {
            try { await GitHubCopilotService.EnsureEnglishDictionaryAsync(); } catch { /* non-fatal */ }
            GitHubCopilotService.OpenTranslationsFolder();
            Close();
        });
    }

    private void CreateAboutContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.AboutHeader"));
        AddMenuItem(panel, LocalizationService.Get("Menu.AboutInsait"), "", async () => await _mainWindow.ExecuteMenuAction("ShowAbout"));
    }

    private void CreateComplaintContent(StackPanel panel)
    {
        AddHeader(panel, LocalizationService.Get("Menu.AiComplaintCat"));
        AddMenuItem(panel, LocalizationService.Get("Menu.AiComplaint"), "", async () => await _mainWindow.ExecuteMenuAction("Aicomplaint"));
    }

    private void AddHeader(StackPanel panel, string text)
    {
        panel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#FFFAB387")),
            Margin = new Thickness(0, panel.Children.Count == 0 ? 2 : 6, 0, 2)
        });
    }

    private void AddSeparator(StackPanel panel)
    {
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.Parse("#FF3D3D4D")),
            Margin = new Thickness(0, 5, 0, 5)
        });
    }

    private void AddMenuItem(StackPanel panel, string text, string shortcut, Action action)
        => AddMenuItem(panel, text, shortcut, () =>
        {
            action();
            return Task.CompletedTask;
        });

    private void AddMenuItem(StackPanel panel, string text, string shortcut, Func<Task> action)
    {
        var btn = new Button
        {
            Classes = { "menu-item" }
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };

        var textBlock = new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.Parse("#FFCDD6F4")),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        Grid.SetColumn(textBlock, 0);
        grid.Children.Add(textBlock);

        if (!string.IsNullOrEmpty(shortcut))
        {
            var shortcutBlock = new TextBlock
            {
                Text = shortcut,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.Parse("#FF9399B2")),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 0, 0)
            };
            Grid.SetColumn(shortcutBlock, 1);
            grid.Children.Add(shortcutBlock);
        }

        btn.Content = grid;
        btn.Click += async (_, _) =>
        {
            await action();
            Close();
        };

        panel.Children.Add(btn);
    }
}
