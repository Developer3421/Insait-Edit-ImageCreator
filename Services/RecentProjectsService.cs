using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Media;

namespace Insait_Edit_ImageCreator.Services;

/// <summary>
/// Service for managing recent projects
/// </summary>
public class RecentProjectsService
{
    private const int MaxRecentProjects = 20;
    private readonly string _recentProjectsPath;
    private List<RecentProjectData> _recentProjects;

    public RecentProjectsService()
    {
        var appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InsaitEditImageCreator");

        Directory.CreateDirectory(appDataPath);
        _recentProjectsPath = Path.Combine(appDataPath, "recent_projects.json");

        _recentProjects = LoadFromFile();
    }

    /// <summary>
    /// Gets all recent projects
    /// </summary>
    public IEnumerable<RecentProjectItem> GetRecentProjects()
    {
        // Clean up non-existent projects
        _recentProjects = _recentProjects
            .Where(p => File.Exists(p.Path) || Directory.Exists(p.Path))
            .ToList();

        SaveToFile();

        return _recentProjects
            .OrderByDescending(p => p.LastOpened)
            .Select(ConvertToDisplayItem);
    }

    /// <summary>
    /// Adds a project to recent list
    /// </summary>
    public void AddRecentProject(string path)
    {
        // Remove if already exists
        _recentProjects.RemoveAll(p =>
            p.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

        // Add to beginning
        _recentProjects.Insert(0, new RecentProjectData
        {
            Path = path,
            LastOpened = DateTime.Now
        });

        // Trim to max
        if (_recentProjects.Count > MaxRecentProjects)
        {
            _recentProjects = _recentProjects.Take(MaxRecentProjects).ToList();
        }

        SaveToFile();
    }

    /// <summary>
    /// Removes a project from recent list
    /// </summary>
    public void RemoveRecentProject(string path)
    {
        _recentProjects.RemoveAll(p =>
            p.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        SaveToFile();
    }

    /// <summary>
    /// Clears all recent projects
    /// </summary>
    public void ClearRecentProjects()
    {
        _recentProjects.Clear();
        SaveToFile();
    }

    private List<RecentProjectData> LoadFromFile()
    {
        try
        {
            if (File.Exists(_recentProjectsPath))
            {
                var json = File.ReadAllText(_recentProjectsPath);
                return JsonSerializer.Deserialize<List<RecentProjectData>>(json) ?? new List<RecentProjectData>();
            }
        }
        catch
        {
            // Ignore errors loading file
        }

        return new List<RecentProjectData>();
    }

    private void SaveToFile()
    {
        try
        {
            var json = JsonSerializer.Serialize(_recentProjects, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(_recentProjectsPath, json);
        }
        catch
        {
            // Ignore errors saving file
        }
    }

    private RecentProjectItem ConvertToDisplayItem(RecentProjectData data)
    {
        var name = Path.GetFileNameWithoutExtension(data.Path);
        var extension = Path.GetExtension(data.Path).ToLowerInvariant();
        var projectType = GetProjectType(extension);
        var (icon, color) = GetIconAndColor(extension);

        return new RecentProjectItem
        {
            Name = name,
            Path = data.Path,
            Icon = icon,
            IconBackground = new SolidColorBrush(Color.Parse(color)),
            LastOpened = FormatLastOpened(data.LastOpened),
            ProjectType = projectType
        };
    }

    private string GetProjectType(string extension)
    {
        var L = (Func<string, string>)LocalizationService.Get;
        return extension switch
        {
            ".sln" => L("RecentProjects.Type.Solution"),
            ".slnx" => L("RecentProjects.Type.SolutionSlnx"),
            ".csproj" => L("RecentProjects.Type.CSharpProject"),
            ".fsproj" => L("RecentProjects.Type.FSharpProject"),
            ".vbproj" => L("RecentProjects.Type.VbNetProject"),
            _ => Directory.Exists(extension) ? L("RecentProjects.Type.Folder") : L("RecentProjects.Type.File")
        };
    }

    private (string icon, string color) GetIconAndColor(string extension)
    {
        return extension switch
        {
            ".sln" => ("🗂️", "#30CBA6F7"),      // Purple tint
            ".slnx" => ("🗂️", "#30CBA6F7"),     // Purple tint (same as .sln)
            ".csproj" => ("⚡", "#30A6E3A1"),    // Green tint
            ".fsproj" => ("🔷", "#3089B4FA"),    // Blue tint
            ".vbproj" => ("🔶", "#30FAB387"),    // Orange tint
            _ => ("📁", "#30CBA6F7")
        };
    }

    private string FormatLastOpened(DateTime lastOpened)
    {
        var L = (Func<string, string>)LocalizationService.Get;
        var diff = DateTime.Now - lastOpened;

        if (diff.TotalMinutes < 1) return L("RecentProjects.Time.JustNow");
        if (diff.TotalMinutes < 60) return string.Format(L("RecentProjects.Time.MinutesAgo"), (int)diff.TotalMinutes);
        if (diff.TotalHours < 24) return string.Format(L("RecentProjects.Time.HoursAgo"), (int)diff.TotalHours);
        if (diff.TotalDays < 7) return string.Format(L("RecentProjects.Time.DaysAgo"), (int)diff.TotalDays);
        if (diff.TotalDays < 30) return string.Format(L("RecentProjects.Time.WeeksAgo"), (int)(diff.TotalDays / 7));
        if (diff.TotalDays < 365) return lastOpened.ToString("MMM d");

        return lastOpened.ToString("MMM d, yyyy");
    }
}

/// <summary>
/// Data model for storing recent project info
/// </summary>
public class RecentProjectData
{
    public string Path { get; set; } = string.Empty;
    public DateTime LastOpened { get; set; }
}

