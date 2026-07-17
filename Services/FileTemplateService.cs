using System;
using System.IO;
using System.Threading.Tasks;

namespace Insait_Edit_ImageCreator.Services;

/// <summary>
/// Service for generating code templates
/// </summary>
public class FileTemplateService
{
    /// <summary>
    /// Create a new C# class file
    /// </summary>
    public async Task<string> CreateClassAsync(string directory, string className, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateClass(className, ns);
        var filePath = Path.Combine(directory, $"{className}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# interface file
    /// </summary>
    public async Task<string> CreateInterfaceAsync(string directory, string interfaceName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateInterface(interfaceName, ns);
        var filePath = Path.Combine(directory, $"{interfaceName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# record file
    /// </summary>
    public async Task<string> CreateRecordAsync(string directory, string recordName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateRecord(recordName, ns);
        var filePath = Path.Combine(directory, $"{recordName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# struct file
    /// </summary>
    public async Task<string> CreateStructAsync(string directory, string structName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateStruct(structName, ns);
        var filePath = Path.Combine(directory, $"{structName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# enum file
    /// </summary>
    public async Task<string> CreateEnumAsync(string directory, string enumName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateEnum(enumName, ns);
        var filePath = Path.Combine(directory, $"{enumName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new Avalonia Window
    /// </summary>
    public async Task<string> CreateAvaloniaWindowAsync(string directory, string windowName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        
        // Create AXAML file
        var axamlContent = GenerateAvaloniaWindow(windowName, ns);
        var axamlPath = Path.Combine(directory, $"{windowName}.axaml");
        await File.WriteAllTextAsync(axamlPath, axamlContent);

        // Create code-behind file
        var codeContent = GenerateAvaloniaWindowCodeBehind(windowName, ns);
        var codePath = Path.Combine(directory, $"{windowName}.axaml.cs");
        await File.WriteAllTextAsync(codePath, codeContent);

        return axamlPath;
    }

    /// <summary>
    /// Create a new Avalonia UserControl
    /// </summary>
    public async Task<string> CreateAvaloniaUserControlAsync(string directory, string controlName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        
        // Create AXAML file
        var axamlContent = GenerateAvaloniaUserControl(controlName, ns);
        var axamlPath = Path.Combine(directory, $"{controlName}.axaml");
        await File.WriteAllTextAsync(axamlPath, axamlContent);

        // Create code-behind file
        var codeContent = GenerateAvaloniaUserControlCodeBehind(controlName, ns);
        var codePath = Path.Combine(directory, $"{controlName}.axaml.cs");
        await File.WriteAllTextAsync(codePath, codeContent);

        return axamlPath;
    }

    /// <summary>
    /// Create a new JSON file
    /// </summary>
    public async Task<string> CreateJsonFileAsync(string directory, string fileName)
    {
        if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            fileName += ".json";

        var content = "{\n  \n}";
        var filePath = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new Markdown file.
    /// </summary>
    public async Task<string> CreateMarkdownFileAsync(string directory, string fileName)
    {
        if (!fileName.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            fileName += ".md";

        var title = Path.GetFileNameWithoutExtension(fileName);
        var content = $"# {title}\n\n";
        var filePath = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new plain text file.
    /// </summary>
    public async Task<string> CreateTextFileAsync(string directory, string fileName)
    {
        if (!fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            fileName += ".txt";

        var filePath = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(filePath, string.Empty);
        return filePath;
    }

    /// <summary>
    /// Create a new XML file
    /// </summary>
    public async Task<string> CreateXmlFileAsync(string directory, string fileName)
    {
        if (!fileName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            fileName += ".xml";

        var content = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root>\n  \n</root>";
        var filePath = Path.Combine(directory, fileName);
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# delegate file
    /// </summary>
    public async Task<string> CreateDelegateAsync(string directory, string delegateName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateDelegate(delegateName, ns);
        var filePath = Path.Combine(directory, $"{delegateName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a new C# exception file
    /// </summary>
    public async Task<string> CreateExceptionAsync(string directory, string exceptionName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateException(exceptionName, ns);
        var filePath = Path.Combine(directory, $"{exceptionName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a global usings file
    /// </summary>
    public async Task<string> CreateGlobalUsingsAsync(string directory)
    {
        var content = GenerateGlobalUsings();
        var filePath = Path.Combine(directory, "GlobalUsings.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create an MVC Controller
    /// </summary>
    public async Task<string> CreateControllerAsync(string directory, string controllerName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateController(controllerName, ns);
        var filePath = Path.Combine(directory, $"{controllerName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create an API Controller
    /// </summary>
    public async Task<string> CreateApiControllerAsync(string directory, string controllerName, string? namespaceName = null)
    {
        var ns = namespaceName ?? GetNamespaceFromPath(directory);
        var content = GenerateApiController(controllerName, ns);
        var filePath = Path.Combine(directory, $"{controllerName}.cs");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    private string GetNamespaceFromPath(string path)
    {
        var dir = new DirectoryInfo(path);
        while (dir != null)
        {
            var csprojFiles = dir.GetFiles("*.csproj");
            if (csprojFiles.Length > 0)
            {
                var baseName = Path.GetFileNameWithoutExtension(csprojFiles[0].Name).Replace("-", "_").Replace(" ", "_");
                
                var relativePath = Path.GetRelativePath(dir.FullName, path);
                if (relativePath != "." && !string.IsNullOrEmpty(relativePath))
                {
                    var subNamespace = relativePath
                        .Replace(Path.DirectorySeparatorChar, '.')
                        .Replace("-", "_")
                        .Replace(" ", "_");
                    return $"{baseName}.{subNamespace}";
                }
                return baseName;
            }
            dir = dir.Parent;
        }
        return "MyNamespace";
    }

    private string GenerateClass(string name, string ns)
    {
        return $@"namespace {ns};

/// <summary>
/// {name} class
/// </summary>
public class {name}
{{
    public {name}()
    {{
    }}
}}
";
    }

    private string GenerateInterface(string name, string ns)
    {
        // Ensure interface name follows convention (starts with 'I')
        var interfaceName = name.StartsWith('I') ? name : $"I{name}";

        return $@"namespace {ns};

/// <summary>
/// Defines the contract for {interfaceName}.
/// </summary>
public interface {interfaceName}
{{
    /// <summary>
    /// Gets a value indicating whether this instance is active.
    /// </summary>
    bool IsActive {{ get; }}

    /// <summary>
    /// Initializes the instance.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Occurs when a property value changes.
    /// </summary>
    event EventHandler? PropertyChanged;
}}
";
    }

    private string GenerateRecord(string name, string ns)
    {
        return $@"namespace {ns};

/// <summary>
/// {name} record
/// </summary>
public record {name}
{{
}}
";
    }

    private string GenerateStruct(string name, string ns)
    {
        return $@"namespace {ns};

/// <summary>
/// {name} struct
/// </summary>
public struct {name}
{{
}}
";
    }

    private string GenerateEnum(string name, string ns)
    {
        return $@"namespace {ns};

/// <summary>
/// {name} enumeration
/// </summary>
public enum {name}
{{
    None = 0,
}}
";
    }

    private string GenerateAvaloniaWindow(string name, string ns)
    {
        return $@"<Window xmlns=""https://github.com/avaloniaui""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        xmlns:d=""http://schemas.microsoft.com/expression/blend/2008""
        xmlns:mc=""http://schemas.openxmlformats.org/markup-compatibility/2006""
        mc:Ignorable=""d"" d:DesignWidth=""800"" d:DesignHeight=""450""
        x:Class=""{ns}.{name}""
        Title=""{name}"">
    <Grid>
        
    </Grid>
</Window>
";
    }

    private string GenerateAvaloniaWindowCodeBehind(string name, string ns)
    {
        return $@"using Avalonia.Controls;

namespace {ns};

public partial class {name} : Window
{{
    public {name}()
    {{
        InitializeComponent();
    }}
}}
";
    }

    private string GenerateAvaloniaUserControl(string name, string ns)
    {
        return $@"<UserControl xmlns=""https://github.com/avaloniaui""
             xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
             xmlns:d=""http://schemas.microsoft.com/expression/blend/2008""
             xmlns:mc=""http://schemas.openxmlformats.org/markup-compatibility/2006""
             mc:Ignorable=""d"" d:DesignWidth=""800"" d:DesignHeight=""450""
             x:Class=""{ns}.{name}"">
    <Grid>
        
    </Grid>
</UserControl>
";
    }

    private string GenerateAvaloniaUserControlCodeBehind(string name, string ns)
    {
        return $@"using Avalonia.Controls;

namespace {ns};

public partial class {name} : UserControl
{{
    public {name}()
    {{
        InitializeComponent();
    }}
}}
";
    }

    private string GenerateDelegate(string name, string ns)
    {
        return $@"namespace {ns};

/// <summary>
/// {name} delegate
/// </summary>
public delegate void {name}(object sender, EventArgs e);
";
    }

    private string GenerateException(string name, string ns)
    {
        return $@"using System;

namespace {ns};

/// <summary>
/// {name} exception
/// </summary>
[Serializable]
public class {name} : Exception
{{
    public {name}()
    {{
    }}

    public {name}(string message) : base(message)
    {{
    }}

    public {name}(string message, Exception innerException) : base(message, innerException)
    {{
    }}
}}
";
    }

    private string GenerateGlobalUsings()
    {
        return @"// Global using directives

global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.Threading.Tasks;
";
    }

    private string GenerateController(string name, string ns)
    {
        return $@"using Microsoft.AspNetCore.Mvc;

namespace {ns};

public class {name} : Controller
{{
    public IActionResult Index()
    {{
        return View();
    }}
}}
";
    }

    private string GenerateApiController(string name, string ns)
    {
        return $@"using Microsoft.AspNetCore.Mvc;

namespace {ns};

[ApiController]
[Route(""api/[controller]"")]
public class {name} : ControllerBase
{{
    [HttpGet]
    public IActionResult Get()
    {{
        return Ok();
    }}

    [HttpGet(""{{id}}"")]
    public IActionResult Get(int id)
    {{
        return Ok();
    }}

    [HttpPost]
    public IActionResult Post([FromBody] object value)
    {{
        return CreatedAtAction(nameof(Get), new {{ id = 1 }}, value);
    }}

    [HttpPut(""{{id}}"")]
    public IActionResult Put(int id, [FromBody] object value)
    {{
        return NoContent();
    }}

    [HttpDelete(""{{id}}"")]
    public IActionResult Delete(int id)
    {{
        return NoContent();
    }}
}}
";
    }

    // ── Image Project (AXAML → PNG) ────────────────────────────────────

    /// <summary>
    /// Create a new Image AXAML file — an icon built out of Avalonia elements.
    /// The file is a standalone root Border with no x:Class so it can be
    /// loaded directly by <see cref="Insait_Edit_ImageCreator.AxamlLiveHost"/>.
    /// </summary>
    public async Task<string> CreateImageAxamlAsync(string directory, string imageName, int size = 512)
    {
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        var safeName = NormalizeImageItemName(imageName);
        var content  = GenerateImageAxaml(safeName, ClampImageSize(size));
        var filePath = Path.Combine(directory, $"{safeName}.axaml");
        await File.WriteAllTextAsync(filePath, content);
        return filePath;
    }

    /// <summary>
    /// Create a reusable AXAML fragment for image composition.
    /// </summary>
    public async Task<string> CreateImageFragmentAxamlAsync(string directory, string fragmentName, int size = 512)
    {
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        var safeName = NormalizeImageItemName(fragmentName);
        var filePath = Path.Combine(directory, $"{safeName}.axaml");
        await File.WriteAllTextAsync(filePath, GenerateImageFragmentAxaml(safeName, ClampImageSize(size)));
        return filePath;
    }

    /// <summary>Default AXAML icon template — a blue circle with a white capital letter.</summary>
    public static string GenerateImageAxaml(string imageName, int size = 512)
    {
        size = ClampImageSize(size);
        var initial = (imageName.Length > 0 ? imageName[0] : 'A').ToString().ToUpperInvariant();
        var fontPx  = Math.Max(24, (int)(size * 0.47));
        var dotPx   = Math.Max(16, (int)(size * 0.78));

        return $@"<Border xmlns=""https://github.com/avaloniaui""
        Width=""{size}"" Height=""{size}"" Background=""Transparent"">
  <!-- Compose your icon out of Avalonia elements. -->
  <Grid>
    <Ellipse Width=""{dotPx}"" Height=""{dotPx}"" Fill=""#3B82F6""/>
    <TextBlock Text=""{initial}"" FontSize=""{fontPx}"" FontWeight=""Bold"" Foreground=""White""
               HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
  </Grid>
</Border>
";
    }

    /// <summary>Reusable visual fragment template for image parts and overlays.</summary>
    public static string GenerateImageFragmentAxaml(string fragmentName, int size = 512)
    {
        size = ClampImageSize(size);
        var label = string.IsNullOrWhiteSpace(fragmentName) ? "Fragment" : fragmentName;
        var fontPx = Math.Max(14, (int)(size * 0.08));
        var corner = Math.Max(12, (int)(size * 0.05));
        var margin = Math.Max(12, (int)(size * 0.08));

        return $@"<!-- {label}.axaml — reusable visual fragment for image composition. -->
<Grid xmlns=""https://github.com/avaloniaui""
      Width=""{size}"" Height=""{size}""
      Background=""Transparent"">
  <Border Margin=""{margin}""
          CornerRadius=""{corner}""
          BorderBrush=""#50FFFFFF""
          BorderThickness=""2""
          Background=""#10000000""/>
  <TextBlock Text=""{label}""
             FontSize=""{fontPx}""
             Foreground=""#CCFFFFFF""
             HorizontalAlignment=""Center""
             VerticalAlignment=""Center""/>
</Grid>
";
    }

    // ── Multi-part Image Project (4 AXAML files) ───────────────────────

    /// <summary>
    /// Creates a new image project in <paramref name="parentFolder"/> made of
    /// four AXAML files (main + Top / Middle / Bottom parts). Returns the
    /// absolute path of the main AXAML file.
    /// </summary>
    public async Task<string> CreateImageProjectAsync(string parentFolder, string projectName, int size = 512)
    {
        if (string.IsNullOrWhiteSpace(projectName))
            throw new ArgumentException("Project name required", nameof(projectName));

        var safeName  = NormalizeImageItemName(projectName);
        var projectDir = Path.Combine(parentFolder, safeName);
        Directory.CreateDirectory(projectDir);

        return await CreateImageProjectFilesAsync(projectDir, safeName, size);
    }

    /// <summary>
    /// Create a four-file image project directly in an existing directory.
    /// Returns the absolute path of the main AXAML file.
    /// </summary>
    public async Task<string> CreateImageProjectFilesAsync(string directory, string projectName, int size = 512)
    {
        if (string.IsNullOrWhiteSpace(projectName))
            throw new ArgumentException("Project name required", nameof(projectName));

        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        var safeName = NormalizeImageItemName(projectName);
        var mainPath = await CreateImageProjectMainFileAsync(directory, safeName, size);
        await CreateImageProjectPartFileAsync(directory, safeName, "Top", size);
        await CreateImageProjectPartFileAsync(directory, safeName, "Middle", size);
        await CreateImageProjectPartFileAsync(directory, safeName, "Bottom", size);
        await ImageProjectManifestService.SaveMainFileAsync(directory, mainPath);
        return mainPath;
    }

    /// <summary>
    /// Create the main composition AXAML file for an image project.
    /// </summary>
    public async Task<string> CreateImageProjectMainFileAsync(string directory, string projectName, int size = 512)
    {
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        var safeName = NormalizeImageItemName(projectName);
        var (topPx, _, bottomPx) = CalculateImagePartHeights(size);
        var mainPath = Path.Combine(directory, $"{safeName}.axaml");
        await File.WriteAllTextAsync(mainPath, GenerateImageProjectMainAxaml(safeName, ClampImageSize(size), topPx, bottomPx));
        return mainPath;
    }

    /// <summary>
    /// Create a single image project part AXAML file (Top / Middle / Bottom).
    /// </summary>
    public async Task<string> CreateImageProjectPartFileAsync(string directory, string projectName, string partName, int size = 512)
    {
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        var safeName = NormalizeImageItemName(projectName);
        var template = GetImagePartTemplate(partName, size);
        var partPath = Path.Combine(directory, $"{safeName}.{template.PartName}.axaml");
        await File.WriteAllTextAsync(partPath, GenerateImagePartAxaml(safeName, template.PartName, ClampImageSize(size), template.PartHeight, template.Fill, template.Glyph));
        return partPath;
    }

    /// <summary>
    /// Main AXAML — a lightweight Window with three named placeholders
    /// (TopPart / MiddlePart / BottomPart) that the runtime composer fills
    /// with the contents of the sibling .Top.axaml / .Middle.axaml / .Bottom.axaml files.
    /// </summary>
    public static string GenerateImageProjectMainAxaml(string projectName, int size, int topPx, int bottomPx)
    {
        size = ClampImageSize(size);
        return $@"<!-- {projectName}.axaml — main composition.
     Parts are loaded from sibling files:
        {projectName}.Top.axaml
        {projectName}.Middle.axaml
        {projectName}.Bottom.axaml
     The three named ContentControls below are filled at runtime. -->
<Window xmlns=""https://github.com/avaloniaui""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Width=""{size}"" Height=""{size}""
        MinWidth=""{size}"" MinHeight=""{size}""
        Background=""Transparent""
        Title=""{projectName}""
        CanResize=""False""
        ShowInTaskbar=""False""
        WindowDecorations=""None"">
  <DockPanel LastChildFill=""True"">
    <ContentControl x:Name=""TopPart""    DockPanel.Dock=""Top""    Height=""{topPx}""/>
    <ContentControl x:Name=""BottomPart"" DockPanel.Dock=""Bottom"" Height=""{bottomPx}""/>
    <ContentControl x:Name=""MiddlePart""/>
  </DockPanel>
</Window>
";
    }

    /// <summary>Single-part AXAML template (Top / Middle / Bottom).</summary>
    public static string GenerateImagePartAxaml(
        string projectName, string partName, int canvasSize, int partHeight, string fill, string glyph)
    {
        canvasSize = ClampImageSize(canvasSize);
        partHeight = Math.Max(1, partHeight);
        var fontPx = Math.Max(16, (int)(partHeight * 0.6));
        return $@"<!-- {projectName}.{partName}.axaml — ""{partName}"" part of the composition. -->
<Grid xmlns=""https://github.com/avaloniaui""
      Width=""{canvasSize}"" Height=""{partHeight}""
      Background=""{fill}"">
  <TextBlock Text=""{glyph}"" FontSize=""{fontPx}"" Foreground=""White""
             HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
</Grid>
";
    }

    private static string MakeSafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var trimmed = name.Trim();
        var buf = new char[trimmed.Length];
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            bool bad = false;
            for (int j = 0; j < invalid.Length; j++)
                if (invalid[j] == c) { bad = true; break; }
            buf[i] = bad ? '_' : c;
        }
        var safe = new string(buf).Trim();
        return string.IsNullOrEmpty(safe) ? "Untitled" : safe;
    }

    private static string NormalizeImageItemName(string name)
    {
        var safe = MakeSafeFileName(name);

        foreach (var extension in new[] { ".axaml", ".xaml" })
        {
            if (safe.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                safe = safe.Substring(0, safe.Length - extension.Length);
                break;
            }
        }

        foreach (var suffix in new[] { ".Top", ".Middle", ".Bottom" })
        {
            if (safe.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                safe = safe.Substring(0, safe.Length - suffix.Length);
                break;
            }
        }

        return string.IsNullOrWhiteSpace(safe) ? "Untitled" : safe;
    }

    private static int ClampImageSize(int size)
        => Math.Clamp(size, 16, 4096);

    private static (int Top, int Middle, int Bottom) CalculateImagePartHeights(int size)
    {
        size = ClampImageSize(size);
        var top = (int)Math.Round(size * 0.25);
        var bottom = (int)Math.Round(size * 0.25);
        var middle = Math.Max(1, size - top - bottom);
        return (top, middle, bottom);
    }

    private static (string PartName, int PartHeight, string Fill, string Glyph) GetImagePartTemplate(string partName, int size)
    {
        var normalized = partName.Trim();
        var heights = CalculateImagePartHeights(size);

        return normalized.ToLowerInvariant() switch
        {
            "top" => ("Top", heights.Top, "#FFFFC09F", "▲"),
            "middle" => ("Middle", heights.Middle, "#FF3B82F6", "●"),
            "bottom" => ("Bottom", heights.Bottom, "#FFA6E3A1", "▼"),
            _ => throw new ArgumentException("Part name must be Top, Middle or Bottom.", nameof(partName))
        };
    }
}
