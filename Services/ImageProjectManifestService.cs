using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Insait_Edit_ImageCreator.Services;

/// <summary>
/// Stores image-project metadata inside the project folder.
/// The manifest is intentionally dot-prefixed so the internal explorer keeps it hidden.
/// </summary>
public static class ImageProjectManifestService
{
    public const string ManifestFileName = ".insait-image-project.json";

    public static bool IsMarkupFile(string? path)
    {
        var extension = Path.GetExtension(path ?? string.Empty);
        return string.Equals(extension, ".axaml", StringComparison.OrdinalIgnoreCase)
               || string.Equals(extension, ".xaml", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCompositePartFile(string? path)
    {
        var stem = Path.GetFileNameWithoutExtension(path ?? string.Empty);
        return stem.EndsWith(".Top", StringComparison.OrdinalIgnoreCase)
               || stem.EndsWith(".Middle", StringComparison.OrdinalIgnoreCase)
               || stem.EndsWith(".Bottom", StringComparison.OrdinalIgnoreCase);
    }

    public static string GetManifestPath(string projectDirectory)
        => Path.Combine(projectDirectory, ManifestFileName);

    public static string? EnsureManifest(string projectDirectory, string? preferredMainFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory) || !Directory.Exists(projectDirectory))
            return null;

        var fullProjectDirectory = NormalizePath(projectDirectory);
        preferredMainFilePath = NormalizePreferredMainFilePath(fullProjectDirectory, preferredMainFilePath);

        TryReadManifest(fullProjectDirectory, out var configuredMainFilePath);
        if (!string.IsNullOrWhiteSpace(configuredMainFilePath))
            return configuredMainFilePath;

        var mainFileToPersist = preferredMainFilePath ?? FindEntryFileCore(fullProjectDirectory);
        if (string.IsNullOrWhiteSpace(mainFileToPersist))
            return null;

        SaveMainFile(fullProjectDirectory, mainFileToPersist);
        return mainFileToPersist;
    }

    public static Task<string?> EnsureManifestAsync(string projectDirectory, string? preferredMainFilePath = null)
        => Task.FromResult(EnsureManifest(projectDirectory, preferredMainFilePath));

    public static string? LoadMainFilePath(string projectDirectory)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory) || !Directory.Exists(projectDirectory))
            return null;

        TryReadManifest(projectDirectory, out var configuredMainFilePath);
        return configuredMainFilePath;
    }

    public static void SaveMainFile(string projectDirectory, string mainFilePath)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory))
            throw new ArgumentException("Project directory is required.", nameof(projectDirectory));
        if (string.IsNullOrWhiteSpace(mainFilePath))
            throw new ArgumentException("Main file path is required.", nameof(mainFilePath));

        var fullProjectDirectory = Path.GetFullPath(projectDirectory);
        var fullMainFilePath = Path.GetFullPath(mainFilePath);

        if (!Directory.Exists(fullProjectDirectory))
            Directory.CreateDirectory(fullProjectDirectory);
        if (!File.Exists(fullMainFilePath))
            throw new FileNotFoundException("Main AXAML file was not found.", fullMainFilePath);
        if (!IsMarkupFile(fullMainFilePath))
            throw new InvalidOperationException("Only .axaml or .xaml files can be marked as the main image-project file.");
        if (!IsPathInsideDirectory(fullMainFilePath, fullProjectDirectory))
            throw new InvalidOperationException("The main AXAML file must be inside the current image-project folder.");

        var manifest = new ImageProjectManifest
        {
            Version = 1,
            MainFile = Path.GetRelativePath(fullProjectDirectory, fullMainFilePath).Replace('\\', '/'),
            UpdatedUtc = DateTime.UtcNow
        };

        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(GetManifestPath(fullProjectDirectory), json);
    }

    public static async Task SaveMainFileAsync(string projectDirectory, string mainFilePath)
    {
        SaveMainFile(projectDirectory, mainFilePath);
        await Task.CompletedTask;
    }

    public static string? FindEntryFile(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return null;

        return EnsureManifest(directory);
    }

    private static void TryReadManifest(string projectDirectory, out string? configuredMainFilePath)
    {
        configuredMainFilePath = null;

        try
        {
            var manifestPath = GetManifestPath(projectDirectory);
            if (!File.Exists(manifestPath))
                return;

            var json = File.ReadAllText(manifestPath);
            var manifest = JsonSerializer.Deserialize<ImageProjectManifest>(json);
            if (manifest == null)
                return;

            var relativePath = manifest.MainFile.Trim();
            if (string.IsNullOrWhiteSpace(relativePath))
                return;

            var candidate = Path.GetFullPath(Path.Combine(projectDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!IsPathInsideDirectory(candidate, projectDirectory))
                return;

            if (!File.Exists(candidate) || !IsMarkupFile(candidate))
                return;

            configuredMainFilePath = candidate;
        }
        catch
        {
            configuredMainFilePath = null;
        }
    }

    private static string? NormalizePreferredMainFilePath(string projectDirectory, string? preferredMainFilePath)
    {
        if (string.IsNullOrWhiteSpace(preferredMainFilePath))
            return null;

        try
        {
            var normalized = Path.GetFullPath(preferredMainFilePath);
            if (!File.Exists(normalized) || !IsMarkupFile(normalized))
                return null;

            return IsPathInsideDirectory(normalized, projectDirectory)
                ? normalized
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindEntryFileCore(string directory)
    {
        foreach (var pattern in new[] { "*.axaml", "*.xaml" })
        {
            var candidate = Directory.GetFiles(directory, pattern, SearchOption.TopDirectoryOnly)
                .Where(path => !IsCompositePartFile(path))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate;
        }

        foreach (var pattern in new[] { "*.axaml", "*.xaml" })
        {
            var candidate = Directory.GetFiles(directory, pattern, SearchOption.AllDirectories)
                .Where(path => !IsCompositePartFile(path))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate;
        }

        foreach (var pattern in new[] { "*.axaml", "*.xaml" })
        {
            var candidate = Directory.GetFiles(directory, pattern, SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate;
        }

        return Directory.GetFiles(directory, "*.*", SearchOption.AllDirectories)
            .Where(IsMarkupFile)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }


    private static bool IsPathInsideDirectory(string path, string directory)
    {
        var normalizedPath = NormalizePath(path);
        var normalizedDirectory = NormalizePath(directory);

        return normalizedPath.StartsWith(normalizedDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
               || normalizedPath.StartsWith(normalizedDirectory + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
        => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private sealed class ImageProjectManifest
    {
        public int Version { get; set; }
        public string MainFile { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; }
    }
}


