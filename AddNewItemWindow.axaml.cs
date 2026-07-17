using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator;

public partial class AddNewItemWindow : Window
{
    private sealed class ItemTemplateDefinition
    {
        public ItemTemplateDefinition(string key, string buttonName, string defaultName, string descriptionKey, bool usesCanvasSize, bool supportsCompanionParts)
        {
            Key = key;
            ButtonName = buttonName;
            DefaultName = defaultName;
            DescriptionKey = descriptionKey;
            UsesCanvasSize = usesCanvasSize;
            SupportsCompanionParts = supportsCompanionParts;
        }

        public string Key { get; }
        public string ButtonName { get; }
        public string DefaultName { get; }
        public string DescriptionKey { get; }
        public bool UsesCanvasSize { get; }
        public bool SupportsCompanionParts { get; }
    }

    private static readonly ItemTemplateDefinition[] TemplateDefinitions =
    {
        new("imageproject", "ProjectBundleItem", "NewIcon", "AddItem.Description.ImageProjectSet", true, false),
        new("imagemain", "MainImageItem", "NewIcon", "AddItem.Description.ImageMain", true, true),
        new("imagetop", "TopPartItem", "NewIcon", "AddItem.Description.ImageTop", true, false),
        new("imagemiddle", "MiddlePartItem", "NewIcon", "AddItem.Description.ImageMiddle", true, false),
        new("imagebottom", "BottomPartItem", "NewIcon", "AddItem.Description.ImageBottom", true, false),
        new("imageaxaml", "StandaloneIconItem", "StandaloneIcon", "AddItem.Description.StandaloneIcon", true, false),
        new("fragment", "VisualFragmentItem", "NewFragment", "AddItem.Description.VisualFragment", true, false),
        new("json", "JsonItem", "palette", "AddItem.Description.JsonFile", false, false),
        new("markdown", "MarkdownItem", "notes", "AddItem.Description.MarkdownFile", false, false),
        new("text", "TextItem", "notes", "AddItem.Description.TextFile", false, false),
    };

    private static readonly Dictionary<string, ItemTemplateDefinition> TemplateMap =
        TemplateDefinitions.ToDictionary(definition => definition.Key, StringComparer.OrdinalIgnoreCase);

    private readonly string _targetDirectory;
    private string _selectedItemType = "imageproject";

    public string? CreatedFilePath { get; private set; }

    public AddNewItemWindow() : this(Environment.CurrentDirectory)
    {
    }

    public AddNewItemWindow(string targetDirectory, string? defaultNamespace = null)
    {
        _ = defaultNamespace;
        InitializeComponent();

        _targetDirectory = targetDirectory;

        var locationText = this.FindControl<TextBlock>("LocationPreviewText");
        if (locationText != null)
            locationText.Text = _targetDirectory;

        ApplyLocalization();
        UpdateSelectionVisuals();
        UpdateDefaultName();
        UpdateUiState();
    }

    private void ApplyLocalization()
    {
        var localize = (Func<string, string>)LocalizationService.Get;

        Title = localize("AddItem.Title");
        SetText("TitleBarText", localize("AddItem.Title"));
        SetText("ProjectFilesHeader", localize("AddItem.ProjectFiles"));
        SetText("VisualAssetsHeader", localize("AddItem.VisualAssets"));
        SetText("SupportingFilesHeader", localize("AddItem.SupportingFiles"));
        SetText("NameLabel", localize("AddItem.Name"));
        SetText("SizeLabel", localize("AddItem.Size"));
        SetText("SizeHelpText", localize("AddItem.SizeHelp"));
        SetText("DescriptionLabel", localize("AddItem.Description"));
        SetText("PreviewLabel", localize("AddItem.Preview"));
        SetText("LocationLabel", localize("AddItem.Location"));
        SetText("CompanionPartsText", localize("AddItem.IncludeCompanionParts"));

        SetButtonContent("ProjectBundleItem", "🧱", localize("AddItem.ImageProjectSet"));
        SetButtonContent("MainImageItem", "🪟", localize("AddItem.ImageMain"));
        SetButtonContent("TopPartItem", "🔺", localize("AddItem.ImageTop"));
        SetButtonContent("MiddlePartItem", "🔵", localize("AddItem.ImageMiddle"));
        SetButtonContent("BottomPartItem", "🔻", localize("AddItem.ImageBottom"));
        SetButtonContent("StandaloneIconItem", "🎯", localize("AddItem.StandaloneIcon"));
        SetButtonContent("VisualFragmentItem", "🧩", localize("AddItem.VisualFragment"));
        SetButtonContent("JsonItem", "🧾", localize("AddItem.JsonFile"));
        SetButtonContent("MarkdownItem", "📝", localize("AddItem.MarkdownFile"));
        SetButtonContent("TextItem", "📄", localize("AddItem.TextFile"));

        var cancelButton = this.FindControl<Button>("CancelButton");
        if (cancelButton != null)
            cancelButton.Content = localize("AddItem.Cancel");

        var createButton = this.FindControl<Button>("CreateButton");
        if (createButton != null)
            createButton.Content = localize("AddItem.Add");
    }

    private void SetText(string controlName, string text)
    {
        var textBlock = this.FindControl<TextBlock>(controlName);
        if (textBlock != null)
            textBlock.Text = text;
    }

    private void SetButtonContent(string buttonName, string emoji, string text)
    {
        var button = this.FindControl<Button>(buttonName);
        if (button != null)
            button.Content = $"{emoji} {text}";
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ItemType_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not string itemType || !TemplateMap.ContainsKey(itemType))
            return;

        _selectedItemType = itemType;
        UpdateSelectionVisuals();
        UpdateDefaultName();
        UpdateUiState();
    }

    private void UpdateSelectionVisuals()
    {
        foreach (var definition in TemplateDefinitions)
        {
            var button = this.FindControl<Button>(definition.ButtonName);
            if (button == null)
                continue;

            if (string.Equals(definition.Key, _selectedItemType, StringComparison.OrdinalIgnoreCase))
                button.Classes.Add("selected");
            else
                button.Classes.Remove("selected");
        }
    }

    private void UpdateDefaultName()
    {
        var nameBox = this.FindControl<TextBox>("ItemNameBox");
        if (nameBox == null)
            return;

        nameBox.Text = GetCurrentDefinition().DefaultName;
    }

    private void UpdateUiState()
    {
        ClearValidation();

        var definition = GetCurrentDefinition();
        var sizePanel = this.FindControl<Control>("SizePanel");
        if (sizePanel != null)
            sizePanel.IsVisible = definition.UsesCanvasSize;

        var companionPanel = this.FindControl<Control>("CompanionPartsPanel");
        if (companionPanel != null)
            companionPanel.IsVisible = definition.SupportsCompanionParts;

        UpdateDescription();
        UpdatePreview();
    }

    private void UpdateDescription()
    {
        var description = this.FindControl<TextBlock>("DescriptionText");
        if (description != null)
            description.Text = LocalizationService.Get(GetCurrentDefinition().DescriptionKey);
    }

    private void ItemName_Changed(object? sender, TextChangedEventArgs e)
    {
        ClearValidation();
        UpdatePreview();
    }

    private void SizeBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        ClearValidation();
    }

    private void CompanionPartsChanged(object? sender, RoutedEventArgs e)
    {
        ClearValidation();
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        var preview = this.FindControl<TextBlock>("FilePreviewText");
        if (preview == null)
            return;

        var baseName = GetNormalizedName();
        var previewLines = BuildPreviewFileNames(baseName);
        preview.Text = string.Join(Environment.NewLine, previewLines);
    }

    private List<string> BuildPreviewFileNames(string baseName)
    {
        return _selectedItemType switch
        {
            "imageproject" => BuildImageProjectFileNames(baseName),
            "imagemain" => ShouldCreateCompanionParts() ? BuildImageProjectFileNames(baseName) : new List<string> { $"{baseName}.axaml" },
            "imagetop" => new List<string> { $"{baseName}.Top.axaml" },
            "imagemiddle" => new List<string> { $"{baseName}.Middle.axaml" },
            "imagebottom" => new List<string> { $"{baseName}.Bottom.axaml" },
            "imageaxaml" => new List<string> { $"{baseName}.axaml" },
            "fragment" => new List<string> { $"{baseName}.axaml" },
            "json" => new List<string> { $"{baseName}.json" },
            "markdown" => new List<string> { $"{baseName}.md" },
            "text" => new List<string> { $"{baseName}.txt" },
            _ => new List<string> { baseName }
        };
    }

    private static List<string> BuildImageProjectFileNames(string baseName)
    {
        return new List<string>
        {
            $"{baseName}.axaml",
            $"{baseName}.Top.axaml",
            $"{baseName}.Middle.axaml",
            $"{baseName}.Bottom.axaml"
        };
    }

    private List<string> GetPlannedFilePaths(string baseName)
    {
        return BuildPreviewFileNames(baseName)
            .Select(fileName => Path.Combine(_targetDirectory, fileName))
            .ToList();
    }

    private async void Create_Click(object? sender, RoutedEventArgs e)
    {
        ClearValidation();

        var baseName = GetNormalizedName();
        if (string.IsNullOrWhiteSpace(baseName))
        {
            ShowValidation(LocalizationService.Get("AddItem.Error.InvalidName"));
            return;
        }

        var plannedPaths = GetPlannedFilePaths(baseName);
        var existingPath = plannedPaths.FirstOrDefault(File.Exists);
        if (!string.IsNullOrEmpty(existingPath))
        {
            ShowValidation($"{LocalizationService.Get("AddItem.Error.FileExists")} {Path.GetFileName(existingPath)}");
            return;
        }

        try
        {
            var templates = new FileTemplateService();
            var size = GetCanvasSize();

            CreatedFilePath = _selectedItemType switch
            {
                "imageproject" => await templates.CreateImageProjectFilesAsync(_targetDirectory, baseName, size),
                "imagemain" => await CreateMainCompositionAsync(templates, baseName, size),
                "imagetop" => await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Top", size),
                "imagemiddle" => await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Middle", size),
                "imagebottom" => await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Bottom", size),
                "imageaxaml" => await templates.CreateImageAxamlAsync(_targetDirectory, baseName, size),
                "fragment" => await templates.CreateImageFragmentAxamlAsync(_targetDirectory, baseName, size),
                "json" => await templates.CreateJsonFileAsync(_targetDirectory, baseName),
                "markdown" => await templates.CreateMarkdownFileAsync(_targetDirectory, baseName),
                "text" => await templates.CreateTextFileAsync(_targetDirectory, baseName),
                _ => null
            };

            await EnsureImageProjectManifestAsync(baseName);

            if (!string.IsNullOrEmpty(CreatedFilePath))
                Close(CreatedFilePath);
        }
        catch (Exception ex)
        {
            ShowValidation($"{LocalizationService.Get("AddItem.Error.Unexpected")} {ex.Message}");
        }
    }

    private async Task<string> CreateMainCompositionAsync(FileTemplateService templates, string baseName, int size)
    {
        var mainPath = await templates.CreateImageProjectMainFileAsync(_targetDirectory, baseName, size);
        if (ShouldCreateCompanionParts())
        {
            await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Top", size);
            await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Middle", size);
            await templates.CreateImageProjectPartFileAsync(_targetDirectory, baseName, "Bottom", size);
        }

        return mainPath;
    }

    private async Task EnsureImageProjectManifestAsync(string baseName)
    {
        if (string.IsNullOrWhiteSpace(_targetDirectory) || !Directory.Exists(_targetDirectory))
            return;

        string? preferredMainFile = _selectedItemType switch
        {
            "imageproject" or "imagemain" => CreatedFilePath,
            "imagetop" or "imagemiddle" or "imagebottom" => ResolveSiblingMainFilePath(baseName),
            _ => null
        };

        if (preferredMainFile == null && _selectedItemType is not ("imageproject" or "imagemain" or "imagetop" or "imagemiddle" or "imagebottom"))
            return;

        await ImageProjectManifestService.EnsureManifestAsync(_targetDirectory, preferredMainFile);
    }

    private string? ResolveSiblingMainFilePath(string baseName)
    {
        foreach (var extension in new[] { ".axaml", ".xaml" })
        {
            var candidate = Path.Combine(_targetDirectory, baseName + extension);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private ItemTemplateDefinition GetCurrentDefinition()
        => TemplateMap.TryGetValue(_selectedItemType, out var definition)
            ? definition
            : TemplateDefinitions[0];

    private bool ShouldCreateCompanionParts()
    {
        var checkBox = this.FindControl<CheckBox>("CompanionPartsCheck");
        return checkBox?.IsChecked == true && GetCurrentDefinition().SupportsCompanionParts;
    }

    private int GetCanvasSize()
    {
        var sizeBox = this.FindControl<TextBox>("SizeBox");
        if (!GetCurrentDefinition().UsesCanvasSize || sizeBox == null)
            return 512;

        if (!int.TryParse(sizeBox.Text?.Trim(), out var size))
            size = 512;

        size = Math.Clamp(size, 16, 4096);
        var normalizedSize = size.ToString();
        if (!string.Equals(sizeBox.Text, normalizedSize, StringComparison.Ordinal))
            sizeBox.Text = normalizedSize;

        return size;
    }

    private string GetNormalizedName()
    {
        var rawName = this.FindControl<TextBox>("ItemNameBox")?.Text;
        var fallback = GetCurrentDefinition().DefaultName;
        var candidate = string.IsNullOrWhiteSpace(rawName) ? fallback : rawName.Trim();

        candidate = _selectedItemType switch
        {
            "imageproject" or "imagemain" or "imagetop" or "imagemiddle" or "imagebottom" => StripImageProjectSuffixes(candidate),
            "imageaxaml" or "fragment" => StripSuffix(candidate, ".axaml", ".xaml"),
            "json" => StripSuffix(candidate, ".json"),
            "markdown" => StripSuffix(candidate, ".md", ".markdown"),
            "text" => StripSuffix(candidate, ".txt"),
            _ => candidate
        };

        candidate = MakeSafeFileStem(candidate);
        return string.IsNullOrWhiteSpace(candidate) ? fallback : candidate;
    }

    private static string StripImageProjectSuffixes(string value)
    {
        value = StripSuffix(value, ".axaml", ".xaml");
        value = StripSuffix(value, ".Top", ".Middle", ".Bottom");
        return value;
    }

    private static string StripSuffix(string value, params string[] suffixes)
    {
        var result = value ?? string.Empty;
        foreach (var suffix in suffixes)
        {
            if (result.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                result = result.Substring(0, result.Length - suffix.Length);
                break;
            }
        }

        return result;
    }

    private static string MakeSafeFileStem(string? value)
    {
        var source = (value ?? string.Empty).Trim();
        if (source.Length == 0)
            return string.Empty;

        var invalidChars = Path.GetInvalidFileNameChars();
        var buffer = new char[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            var current = source[i];
            buffer[i] = invalidChars.Contains(current) ? '_' : current;
        }

        return new string(buffer).Trim();
    }

    private void ShowValidation(string message)
    {
        var validationText = this.FindControl<TextBlock>("ValidationText");
        if (validationText != null)
        {
            validationText.Text = message;
            validationText.IsVisible = !string.IsNullOrWhiteSpace(message);
        }
    }

    private void ClearValidation()
    {
        var validationText = this.FindControl<TextBlock>("ValidationText");
        if (validationText != null)
        {
            validationText.Text = string.Empty;
            validationText.IsVisible = false;
        }
    }
}

