// ============================================================
//  MainWindow.Handlers.cs  — partial class
//  Build / Run / Save / AI / Dialog handlers
// ============================================================
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Insait_Edit_ImageCreator.Services;
using Insait_Edit_ImageCreator.Controls;
using Insait_Edit_ImageCreator.Models;
using Insait_Edit_ImageCreator.Terminal;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Insait_Edit_ImageCreator;

// Single definition of the enum for the whole partial class.
public enum SaveConfirmationResult { Save, DontSave, Cancel }

public partial class MainWindow
{
    private AxamlPreviewWindow? _activeAxamlPreviewWindow;
    private string? _activeAxamlPreviewMainPath;
    private DispatcherTimer? _axamlPreviewRefreshTimer;
    private string _activeToolWindowPanel = "build";
    private string? _lastExportedImagePath;
    private string _lastExportStatus = "Waiting for export";
    private readonly List<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> _projectAnalysisDiagnostics = new();
    private readonly List<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> _liveEditorDiagnostics = new();
    private readonly List<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> _liveAxamlRuntimeDiagnostics = new();
    private static readonly Regex AxamlRuntimeLineRegex = new(@"line\s+(?<line>\d+)\s*,\s*position\s+(?<column>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // ═══════════════════════════════════════════════════════════
    //  Build service wiring (stub — build removed for icon generator)
    // ═══════════════════════════════════════════════════════════
    private void InitializeBuildService()
    {
        // Build/Publish removed — icon generator uses AXAML validation only
    }

    private void UpdateBuildOutput()
    {
        var t = this.FindControl<SelectableTextBlock>("BuildOutputText");
        if (t != null) t.Text = _buildOutput.ToString();
        this.FindControl<ScrollViewer>("BuildOutputScrollViewer")?.ScrollToEnd();
    }

    private void ClearRunOutput()
    {
        var runText = this.FindControl<SelectableTextBlock>("RunOutputText");
        if (runText != null) runText.Text = string.Empty;
    }

    private void AppendRunOutput(string output)
    {
        var runText = this.FindControl<SelectableTextBlock>("RunOutputText");
        if (runText != null)
        {
            if (string.Equals(runText.Text, "Export log will appear here...", StringComparison.Ordinal))
                runText.Text = output;
            else
                runText.Text += output;
        }
        this.FindControl<ScrollViewer>("RunOutputScrollViewer")?.ScrollToEnd();
    }

    private void UpdateBuildButtons()
    {
        var b = this.FindControl<Button>("BuildProjectButton");
        var c = this.FindControl<Button>("CancelBuildButton");
        if (b != null) b.IsEnabled = !_isBuildInProgress;
        if (c != null) c.IsVisible = _isBuildInProgress;
    }

    // ═══════════════════════════════════════════════════════════
    //  Terminal
    // ═══════════════════════════════════════════════════════════
    private void InitializeTerminal()
    {
        var container = this.FindControl<Border>("TerminalContainer");
        if (container == null) return;
        _terminalControl = new InsaitTerminalPanel();
        container.Child = _terminalControl;
        _terminalControl.WorkingDirectory = _projectPath ?? Environment.CurrentDirectory;

        // Register with session manager
        TerminalSessionManager.Instance.ActivePanel = _terminalControl;
    }

    // ═══════════════════════════════════════════════════════════
    //  Tool-window panel switching
    // ═══════════════════════════════════════════════════════════
    private void SwitchToolWindowPanel(string panelName)
    {
        string[] panels = { "TerminalContainer", "ProblemsPanel", "BuildPanel", "RunPanel" };
        string[] buttons = { "TerminalTabButton", "ProblemsTabButton", "BuildTabButton", "RunTabButton" };

        foreach (var p in panels) this.FindControl<Control>(p)?.SetValue(IsVisibleProperty, false);
        foreach (var b in buttons) SetPanelTabActive(b, false);

        var (panel, btn, normalized) = panelName switch
        {
            "terminal" => ("TerminalContainer", "TerminalTabButton", "terminal"),
            "problems" => ("ProblemsPanel", "ProblemsTabButton", "problems"),
            "build" => ("BuildPanel", "BuildTabButton", "build"),
            "run" => ("RunPanel", "RunTabButton", "run"),
            _ => ("BuildPanel", "BuildTabButton", "build")
        };
        _activeToolWindowPanel = normalized;
        this.FindControl<Control>(panel)?.SetValue(IsVisibleProperty, true);
        SetPanelTabActive(btn, true);
        UpdateBottomPanelActionUi();

        // Always ensure the bottom panel rows are visible when switching tabs
        EnsureBottomPanelVisible();
    }

    private void UpdateBottomPanelActionUi()
    {
        var primaryIcon = this.FindControl<TextBlock>("BottomPanelPrimaryActionIcon");
        var clearIcon = this.FindControl<TextBlock>("BottomPanelClearActionIcon");
        var primaryButton = this.FindControl<Button>("NewTerminalButton");
        var clearButton = this.FindControl<Button>("ClearTerminalButton");

        if (primaryIcon == null || clearIcon == null || primaryButton == null || clearButton == null)
            return;

        switch (_activeToolWindowPanel)
        {
            case "problems":
                primaryIcon.Text = "🔍";
                clearIcon.Text = "🗑️";
                ToolTip.SetTip(primaryButton, "Run diagnostics");
                ToolTip.SetTip(clearButton, "Clear diagnostics");
                break;
            case "run":
                primaryIcon.Text = "🖼";
                clearIcon.Text = "🧹";
                ToolTip.SetTip(primaryButton, "Render PNG");
                ToolTip.SetTip(clearButton, "Clear export log");
                break;
            case "terminal":
                primaryIcon.Text = "💻";
                clearIcon.Text = "🗑️";
                ToolTip.SetTip(primaryButton, "Open external terminal");
                ToolTip.SetTip(clearButton, "Clear terminal");
                break;
            default:
                primaryIcon.Text = "🎨";
                clearIcon.Text = "🧹";
                ToolTip.SetTip(primaryButton, "Open live preview");
                ToolTip.SetTip(clearButton, "Clear preview log");
                break;
        }
    }

    private void AppendPreviewLog(string message)
    {
        _buildOutput.Append('[')
            .Append(DateTime.Now.ToString("HH:mm:ss"))
            .Append("] ")
            .AppendLine(message);
        UpdateBuildOutput();
    }

    private void ResetPreviewLogPlaceholderIfEmpty()
    {
        if (_buildOutput.Length == 0)
        {
            var text = this.FindControl<SelectableTextBlock>("BuildOutputText");
            if (text != null)
                text.Text = "Preview activity will appear here...";
        }
    }

    private void ResetExportLogPlaceholderIfEmpty()
    {
        var runText = this.FindControl<SelectableTextBlock>("RunOutputText");
        if (runText != null && string.IsNullOrWhiteSpace(runText.Text))
            runText.Text = "Export log will appear here...";
    }

    private void ClearPreviewLog()
    {
        _buildOutput.Clear();
        UpdateBuildOutput();
        ResetPreviewLogPlaceholderIfEmpty();
    }

    private void ClearExportLog()
    {
        ClearRunOutput();
        ResetExportLogPlaceholderIfEmpty();
    }

    private void UpdatePreviewWorkspaceInfo()
    {
        var fileText = this.FindControl<TextBlock>("PreviewWorkspacePrimaryFileText");
        var compositeText = this.FindControl<TextBlock>("PreviewWorkspaceCompositeText");
        var canvasText = this.FindControl<TextBlock>("PreviewWorkspaceCanvasText");

        if (fileText == null || compositeText == null || canvasText == null)
            return;

        var tab = _viewModel.ActiveTab;
        var filePath = tab?.FilePath;
        var ext = Path.GetExtension(filePath ?? string.Empty).ToLowerInvariant();

        var primaryPath = !string.IsNullOrWhiteSpace(filePath) && ext is ".axaml" or ".xaml"
            ? ResolvePreferredImageProjectMainPath(filePath)
            : ResolveWorkspacePrimaryImageProjectFile();

        if (string.IsNullOrWhiteSpace(primaryPath) || !File.Exists(primaryPath))
        {
            fileText.Text = "Open an .axaml file to start previewing.";
            compositeText.Text = "Single AXAML render";
            canvasText.Text = $"{Math.Max(_viewModel.CanvasWidth, 1)} × {Math.Max(_viewModel.CanvasHeight, 1)} px";
            return;
        }

        var hasCompositeParts = EnumerateCompositePartPaths(primaryPath)
            .Any(part => File.Exists(part.Path));

        fileText.Text = !string.IsNullOrWhiteSpace(filePath) && string.Equals(primaryPath, filePath, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileName(primaryPath)
            : !string.IsNullOrWhiteSpace(filePath) && ext is ".axaml" or ".xaml"
                ? $"{Path.GetFileName(filePath)} → main: {Path.GetFileName(primaryPath)}"
                : $"Primary: {Path.GetFileName(primaryPath)}";
        compositeText.Text = hasCompositeParts
            ? "Composite image project (Top / Middle / Bottom parts will be merged)"
            : "Single AXAML render";
        canvasText.Text = $"{Math.Max(_viewModel.CanvasWidth, 1)} × {Math.Max(_viewModel.CanvasHeight, 1)} px";
    }

    private void UpdateExportSummary(string? outputPath = null, string? status = null, int? width = null, int? height = null)
    {
        if (!string.IsNullOrWhiteSpace(outputPath))
            _lastExportedImagePath = outputPath;
        if (!string.IsNullOrWhiteSpace(status))
            _lastExportStatus = status;

        var fileText = this.FindControl<TextBlock>("ExportLastFileText");
        var sizeText = this.FindControl<TextBlock>("ExportLastSizeText");
        var statusText = this.FindControl<TextBlock>("ExportStatusText");

        if (fileText != null)
            fileText.Text = !string.IsNullOrWhiteSpace(_lastExportedImagePath)
                ? _lastExportedImagePath
                : "No exported PNG yet.";

        if (sizeText != null)
            sizeText.Text = width.HasValue && height.HasValue
                ? $"{width.Value} × {height.Value} px"
                : "—";

        if (statusText != null)
            statusText.Text = _lastExportStatus;
    }

    private void AddBottomPanelDiagnostic(string code, string message, string? filePath, Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity severity = Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Error)
    {
        var path = filePath ?? string.Empty;
        _viewModel.Problems.Add(new Insait_Edit_ImageCreator.ViewModels.DiagnosticItem
        {
            Code = code,
            Message = message,
            FilePath = path,
            FileName = !string.IsNullOrWhiteSpace(path) ? Path.GetFileName(path) : "AXAML",
            Line = 1,
            Column = 1,
            Severity = severity
        });

        UpdateTabDiagnosticIndicators();
    }

    private void ReplaceProjectAnalysisDiagnostics(IEnumerable<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> diagnostics)
    {
        _projectAnalysisDiagnostics.Clear();
        _projectAnalysisDiagnostics.AddRange(diagnostics);
        RefreshCombinedProblems();
    }

    private void ReplaceLiveEditorDiagnostics(IEnumerable<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> diagnostics)
    {
        _liveEditorDiagnostics.Clear();
        _liveEditorDiagnostics.AddRange(diagnostics);
        RefreshCombinedProblems();
    }

    private void ClearAllProblemSources()
    {
        _projectAnalysisDiagnostics.Clear();
        _liveEditorDiagnostics.Clear();
        _liveAxamlRuntimeDiagnostics.Clear();
        _viewModel.Problems.Clear();
        ApplyProblemsFilter();
        UpdateDiagnosticMatrixPanel();
        UpdateTabDiagnosticIndicators();
    }

    private void RefreshCombinedProblems()
    {
        var combined = _projectAnalysisDiagnostics
            .Concat(_liveEditorDiagnostics)
            .Concat(_liveAxamlRuntimeDiagnostics)
            .GroupBy(d => $"{d.FilePath}\u001f{d.Line}\u001f{d.Column}\u001f{d.Code}\u001f{d.Message}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(d => d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Error ? 0 : d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Warning ? 1 : d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Info ? 2 : 3)
            .ThenBy(d => d.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Line)
            .ThenBy(d => d.Column)
            .ToList();

        _viewModel.Problems.Clear();
        foreach (var diagnostic in combined)
            _viewModel.Problems.Add(diagnostic);

        UpdateDiagnosticMatrixPanel();
        UpdateTabDiagnosticIndicators();
    }

    private void ReplaceLiveAxamlRuntimeDiagnostics(IEnumerable<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem> diagnostics)
    {
        _liveAxamlRuntimeDiagnostics.Clear();
        _liveAxamlRuntimeDiagnostics.AddRange(diagnostics);
        RefreshCombinedProblems();
    }

    private void UpdateDiagnosticMatrixPanel()
    {
        var panel = this.FindControl<DiagnosticMatrixPanel>("ProblemsMatrixPanel");
        panel?.SetSummary(DiagnosticSeverityMatrix.Summarize(_viewModel.Problems));
    }

    private void EnsureAxamlPreviewRefreshTimer()
    {
        if (_axamlPreviewRefreshTimer != null)
            return;

        _axamlPreviewRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _axamlPreviewRefreshTimer.Tick += async (_, _) =>
        {
            _axamlPreviewRefreshTimer.Stop();
            await ValidateActiveAxamlRuntimeAsync();
            await RefreshActiveAxamlPreviewAsync();
        };
    }

    private void ScheduleAxamlPreviewRefresh()
    {
        var activeTab = _viewModel.ActiveTab;
        var fileIdentity = !string.IsNullOrWhiteSpace(activeTab?.FilePath) ? activeTab.FilePath : activeTab?.FileName;
        if (!AxamlDiagnosticService.IsAxamlFile(fileIdentity))
        {
            if (_liveAxamlRuntimeDiagnostics.Count > 0)
                ReplaceLiveAxamlRuntimeDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            return;
        }

        EnsureAxamlPreviewRefreshTimer();
        _axamlPreviewRefreshTimer!.Stop();
        _axamlPreviewRefreshTimer.Start();
    }

    private async Task RefreshActiveAxamlPreviewAsync(bool activate = false)
    {
        var activeTab = _viewModel.ActiveTab;
        if (activeTab == null)
            return;

        var payload = await BuildAxamlPreviewPayloadAsync(activeTab);
        if (payload == null)
            return;

        if (_activeAxamlPreviewWindow is { IsVisible: true } || activate)
            ShowOrUpdateAxamlPreviewWindow(payload.Value.MainPath, payload.Value.Content, activate);
    }

    private async Task ValidateActiveAxamlRuntimeAsync()
    {
        var activeTab = _viewModel.ActiveTab;
        var fileIdentity = !string.IsNullOrWhiteSpace(activeTab?.FilePath) ? activeTab.FilePath : activeTab?.FileName;
        if (activeTab == null || !AxamlDiagnosticService.IsAxamlFile(fileIdentity))
        {
            ReplaceLiveAxamlRuntimeDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            return;
        }

        var payload = await BuildAxamlPreviewPayloadAsync(activeTab);
        if (payload == null)
        {
            ReplaceLiveAxamlRuntimeDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            return;
        }

        var host = GetOrCreateRenderHost();
        host.LoadXaml(payload.Value.Content, payload.Value.MainPath);

        if (host.IsLiveRender || string.IsNullOrWhiteSpace(host.LastError))
        {
            ReplaceLiveAxamlRuntimeDiagnostics(Array.Empty<Insait_Edit_ImageCreator.ViewModels.DiagnosticItem>());
            return;
        }

        var line = 1;
        var column = 1;
        var match = AxamlRuntimeLineRegex.Match(host.LastError);
        if (match.Success)
        {
            _ = int.TryParse(match.Groups["line"].Value, out line);
            _ = int.TryParse(match.Groups["column"].Value, out column);
            line = Math.Max(line, 1);
            column = Math.Max(column, 1);
        }

        ReplaceLiveAxamlRuntimeDiagnostics(new[]
        {
            new Insait_Edit_ImageCreator.ViewModels.DiagnosticItem
            {
                Code = "AXAML-RUNTIME",
                Message = host.LastError,
                FilePath = payload.Value.MainPath,
                FileName = Path.GetFileName(payload.Value.MainPath),
                Line = line,
                Column = column,
                Severity = Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Error
            }
        });
    }

    private void ShowOrUpdateAxamlPreviewWindow(string mainPath, string content, bool activate)
    {
        if (_activeAxamlPreviewWindow is { IsVisible: true })
        {
            _activeAxamlPreviewWindow.UpdateDocument(mainPath, content);
            if (activate)
                _activeAxamlPreviewWindow.Activate();
        }
        else
        {
            var preview = new AxamlPreviewWindow(mainPath, content);
            preview.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activeAxamlPreviewWindow, preview))
                {
                    _activeAxamlPreviewWindow = null;
                    _activeAxamlPreviewMainPath = null;
                }
            };

            _activeAxamlPreviewWindow = preview;
            preview.Show(this);
        }

        _activeAxamlPreviewMainPath = mainPath;
    }

    private void OpenPathInExplorer(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            return;

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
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

    private void SetPanelTabActive(string name, bool active)
    {
        var btn = this.FindControl<Button>(name);
        if (btn == null) return;
        if (active) btn.Classes.Add("active"); else btn.Classes.Remove("active");
    }

    // ═══════════════════════════════════════════════════════════
    //  Cursor position
    // ═══════════════════════════════════════════════════════════
    private void UpdateCursorPositionDisplay(int line, int column)
    {
        var tb = this.FindControl<TextBlock>("CursorPositionText");
        if (tb == null) return;

        var sel = _insaitEditor?.GetSelectionInfo() ?? default;
        if (sel.HasSelection)
        {
            tb.Text = sel.LineCount > 1
                ? string.Format(LocalizationService.Get("StatusBar.Selection.CharsLines"), sel.CharCount, sel.LineCount)
                : string.Format(LocalizationService.Get("StatusBar.Selection.Chars"), sel.CharCount);
        }
        else
        {
            tb.Text = $"Ln {line}, Col {column}";
        }
    }

    private void UpdateEditorStatusBar()
    {
        var tab = _viewModel.ActiveTab;

        var encodingText = this.FindControl<TextBlock>("EncodingText");
        var lineEndingsText = this.FindControl<TextBlock>("LineEndingsText");
        var languageModeText = this.FindControl<TextBlock>("LanguageModeText");

        if (tab == null || tab.IsWelcomeTab)
        {
            if (encodingText != null) encodingText.Text = "UTF-8";
            if (lineEndingsText != null) lineEndingsText.Text = "CRLF";
            if (languageModeText != null) languageModeText.Text = "Plain Text";
            UpdateCursorPositionDisplay(1, 1);
            return;
        }

        if (encodingText != null) encodingText.Text = GetEncodingDisplayName(tab.EncodingKind);
        if (lineEndingsText != null) lineEndingsText.Text = GetLineEndingDisplayName(tab.LineEnding);
        if (languageModeText != null) languageModeText.Text = GetLanguageDisplayName(tab.Language);
        UpdateCursorPositionDisplay(tab.CursorLine, tab.CursorColumn);
    }

    private static string GetEncodingDisplayName(string encodingKind) => encodingKind switch
    {
        "utf8bom" => "UTF-8 BOM",
        "utf16le" => "UTF-16 LE",
        "utf16be" => "UTF-16 BE",
        "utf32le" => "UTF-32 LE",
        "utf32be" => "UTF-32 BE",
        _ => "UTF-8"
    };

    private static string GetLineEndingDisplayName(string lineEnding) => lineEnding switch
    {
        "\n" => "LF",
        "\r" => "CR",
        _ => "CRLF"
    };

    private static string GetLanguageDisplayName(string language) => language switch
    {
        "csharp" => "C#",
        "xml" => "XML",
        "json" => "JSON",
        "yaml" => "YAML",
        "javascript" => "JavaScript",
        "typescript" => "TypeScript",
        "markdown" => "Markdown",
        "powershell" => "PowerShell",
        "python" => "Python",
        "html" => "HTML",
        "css" => "CSS",
        "shell" => "Shell",
        "plaintext" => "Plain Text",
        _ => string.IsNullOrWhiteSpace(language) ? "Plain Text" : language
    };

    private static Encoding CreateEncodingFromKind(string encodingKind) => encodingKind switch
    {
        "utf8bom" => new UTF8Encoding(true),
        "utf16le" => new UnicodeEncoding(false, true),
        "utf16be" => new UnicodeEncoding(true, true),
        "utf32le" => new UTF32Encoding(false, true),
        "utf32be" => new UTF32Encoding(true, true),
        _ => new UTF8Encoding(false)
    };

    private static string DetectEncodingKindFromBom(Stream stream)
    {
        Span<byte> preamble = stackalloc byte[4];
        var bytesRead = stream.Read(preamble);
        stream.Position = 0;

        if (bytesRead >= 3 && preamble[0] == 0xEF && preamble[1] == 0xBB && preamble[2] == 0xBF)
            return "utf8bom";
        if (bytesRead >= 4 && preamble[0] == 0xFF && preamble[1] == 0xFE && preamble[2] == 0x00 && preamble[3] == 0x00)
            return "utf32le";
        if (bytesRead >= 4 && preamble[0] == 0x00 && preamble[1] == 0x00 && preamble[2] == 0xFE && preamble[3] == 0xFF)
            return "utf32be";
        if (bytesRead >= 2 && preamble[0] == 0xFF && preamble[1] == 0xFE)
            return "utf16le";
        if (bytesRead >= 2 && preamble[0] == 0xFE && preamble[1] == 0xFF)
            return "utf16be";
        return "utf8";
    }

    private static string DetectLineEnding(string text)
    {
        if (text.Contains("\r\n", StringComparison.Ordinal))
            return "\r\n";
        if (text.Contains("\n", StringComparison.Ordinal))
            return "\n";
        if (text.Contains("\r", StringComparison.Ordinal))
            return "\r";
        return Environment.NewLine;
    }

    private static (bool UsesTabs, int IndentSize) DetectIndentationStyle(string text)
    {
        var lines = text.Split('\n');
        var spaceIndents = new Dictionary<int, int>();
        var tabIndentedLines = 0;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var indentLength = 0;
            var spacesCount = 0;
            var tabsCount = 0;

            foreach (var ch in line)
            {
                if (ch == ' ')
                {
                    indentLength++;
                    spacesCount++;
                }
                else if (ch == '\t')
                {
                    indentLength++;
                    tabsCount++;
                }
                else
                {
                    break;
                }
            }

            if (indentLength == 0)
                continue;

            if (tabsCount > 0 && spacesCount == 0)
            {
                tabIndentedLines++;
                continue;
            }

            if (spacesCount > 0 && tabsCount == 0)
            {
                if (!spaceIndents.ContainsKey(spacesCount))
                    spaceIndents[spacesCount] = 0;
                spaceIndents[spacesCount]++;
            }
        }

        if (tabIndentedLines > spaceIndents.Values.Sum())
            return (true, 4);

        var indentSize = spaceIndents.OrderByDescending(x => x.Value).ThenBy(x => x.Key).FirstOrDefault().Key;
        return (false, indentSize <= 0 ? 4 : indentSize);
    }

    private (string Content, string EncodingKind, string LineEnding, bool UsesTabs, int IndentSize) ReadFileWithMetadata(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var encodingKind = DetectEncodingKindFromBom(fs);
        using var reader = new StreamReader(fs, CreateEncodingFromKind(encodingKind), detectEncodingFromByteOrderMarks: true);
        var content = reader.ReadToEnd();
        var lineEnding = DetectLineEnding(content);
        var (usesTabs, indentSize) = DetectIndentationStyle(content);
        return (content, encodingKind, lineEnding, usesTabs, indentSize);
    }

    private static string PrepareTextForSave(string text, string lineEnding)
    {
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
        return lineEnding == "\n" ? normalized : normalized.Replace("\n", lineEnding, StringComparison.Ordinal);
    }

    private async Task SaveTabToDiskAsync(EditorTab tab, string? explicitPath = null)
    {
        var path = explicitPath ?? tab.FilePath;
        if (string.IsNullOrWhiteSpace(path))
            return;

        var contentToSave = PrepareTextForSave(tab.Content, tab.LineEnding);
        await File.WriteAllTextAsync(path, contentToSave, CreateEncodingFromKind(tab.EncodingKind));
        tab.IsDirty = false;
    }

    private EditorTab? GetEditableActiveTab(string actionName)
    {
        var tab = _viewModel.ActiveTab;
        if (tab == null || tab.IsWelcomeTab)
        {
            _viewModel.StatusText = $"Open a file to {actionName}.";
            return null;
        }

        return tab;
    }

    private static string ConvertIndentation(string text, bool useTabs, int indentSize)
    {
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
        var lines = normalized.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var prefixLength = 0;
            var visualWidth = 0;

            foreach (var ch in line)
            {
                if (ch == ' ')
                {
                    prefixLength++;
                    visualWidth++;
                }
                else if (ch == '\t')
                {
                    prefixLength++;
                    visualWidth += indentSize - (visualWidth % indentSize);
                }
                else
                {
                    break;
                }
            }

            if (prefixLength == 0)
                continue;

            var replacementPrefix = useTabs
                ? new string('\t', visualWidth / indentSize) + new string(' ', visualWidth % indentSize)
                : new string(' ', visualWidth);

            lines[i] = replacementPrefix + line[prefixLength..];
        }

        return string.Join("\n", lines);
    }

    private async Task<string?> ShowSelectionDialogAsync(string title, string prompt, IReadOnlyList<(string Label, string Value)> options, string selectedValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 380,
            Height = 90 + options.Count * 46,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowDecorations = WindowDecorations.BorderOnly,
            Background = new SolidColorBrush(Color.Parse("#FF1F1A24"))
        };

        string? result = null;

        var stack = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10
        };

        stack.Children.Add(new TextBlock
        {
            Text = prompt,
            Foreground = new SolidColorBrush(Color.Parse("#FFF0E8F4")),
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });

        foreach (var (label, value) in options)
        {
            var button = new Button
            {
                Content = label,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                Background = value == selectedValue
                    ? new SolidColorBrush(Color.Parse("#FFFFC09F"))
                    : new SolidColorBrush(Color.Parse("#FF2A2230")),
                Foreground = value == selectedValue
                    ? new SolidColorBrush(Color.Parse("#FF1F1A24"))
                    : new SolidColorBrush(Color.Parse("#FFF0E8F4")),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            button.Click += (_, _) =>
            {
                result = value;
                dialog.Close();
            };
            stack.Children.Add(button);
        }

        dialog.Content = stack;
        await dialog.ShowDialog(this);
        return result;
    }

    // ═══════════════════════════════════════════════════════════
    //  Save
    // ═══════════════════════════════════════════════════════════
    private async Task SaveCurrentFileAsync()
    {
        if (_viewModel.ActiveTab == null) return;
        var tab = _viewModel.ActiveTab;
        if (string.IsNullOrEmpty(tab.FilePath)) { await SaveCurrentFileAsAsync(); return; }
        try
        {
            if (_insaitEditor != null) tab.Content = await _insaitEditor.GetContentAsync();
            await SaveTabToDiskAsync(tab);
            tab.IsDirty = false; _insaitEditor?.MarkAsSaved();
            _viewModel.StatusText = $"Saved: {tab.FileName}";
            UpdateEditorStatusBar();
        }
        catch (Exception ex) { _viewModel.StatusText = $"Error saving: {ex.Message}"; }
    }

    private async Task SaveCurrentFileAsAsync()
    {
        var tl = GetTopLevel(this);
        if (tl == null) return;
        var file = await tl.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save File As",
            DefaultExtension = "cs",
            FileTypeChoices = new List<FilePickerFileType>
            {
                new("C# Files")    { Patterns = new[] { "*.cs" } },
                new("AXAML Files") { Patterns = new[] { "*.axaml" } },
                new("All Files")   { Patterns = new[] { "*.*" } }
            }
        });
        if (file == null) return;
        try
        {
            if (_insaitEditor != null && _viewModel.ActiveTab != null)
                _viewModel.ActiveTab.Content = await _insaitEditor.GetContentAsync();
            if (_viewModel.ActiveTab != null)
            {
                await SaveTabToDiskAsync(_viewModel.ActiveTab, file.Path.LocalPath);
                _viewModel.ActiveTab.FilePath = file.Path.LocalPath;
                _viewModel.ActiveTab.FileName = Path.GetFileName(file.Path.LocalPath);
                _viewModel.ActiveTab.Language = GetLanguageForFile(file.Path.LocalPath);
                _viewModel.ActiveTab.IsDirty = false;
                ShowTabInEditor(_viewModel.ActiveTab);
            }
            _insaitEditor?.MarkAsSaved();
            _viewModel.StatusText = $"Saved as: {Path.GetFileName(file.Path.LocalPath)}";
            UpdateAxamlPreviewButton();
            UpdateEditorStatusBar();
        }
        catch (Exception ex) { _viewModel.StatusText = $"Error saving: {ex.Message}"; }
    }

    private async Task SaveAllFilesAsync()
    {
        if (_viewModel.ActiveTab != null && _insaitEditor != null && !_viewModel.ActiveTab.IsWelcomeTab)
            _viewModel.ActiveTab.Content = await _insaitEditor.GetContentAsync();

        foreach (var tab in _viewModel.Tabs.Where(t => t.IsDirty).ToList())
        {
            if (string.IsNullOrEmpty(tab.FilePath)) continue;
            try { await SaveTabToDiskAsync(tab); tab.IsDirty = false; }
            catch (Exception ex) { _viewModel.StatusText = $"Error saving {tab.FileName}: {ex.Message}"; }
        }
        _insaitEditor?.MarkAsSaved();
        _viewModel.StatusText = "All files saved";
        UpdateEditorStatusBar();
    }

    private async Task<SaveConfirmationResult> ShowSaveConfirmationDialogAsync(string fileName)
    {
        var dialog = new Window
        {
            Title = "Unsaved Changes",
            Width = 420,
            Height = 140,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            ShowInTaskbar = false,
            WindowDecorations = WindowDecorations.BorderOnly
        };
        var result = SaveConfirmationResult.Cancel;
        var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(20) };
        var msg = new TextBlock { Text = $"'{fileName}' has unsaved changes. Save before closing?", TextWrapping = TextWrapping.Wrap };
        var btns = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Spacing = 8 };
        var saveBtn = new Button { Content = "Save", Width = 80 };
        var dontBtn = new Button { Content = "Don't Save", Width = 100 };
        var cnclBtn = new Button { Content = "Cancel", Width = 80 };
        saveBtn.Click += (_, _) => { result = SaveConfirmationResult.Save; dialog.Close(); };
        dontBtn.Click += (_, _) => { result = SaveConfirmationResult.DontSave; dialog.Close(); };
        cnclBtn.Click += (_, _) => { result = SaveConfirmationResult.Cancel; dialog.Close(); };
        btns.Children.Add(saveBtn); btns.Children.Add(dontBtn); btns.Children.Add(cnclBtn);
        Grid.SetRow(msg, 0); Grid.SetRow(btns, 1);
        grid.Children.Add(msg); grid.Children.Add(btns);
        dialog.Content = grid;
        await dialog.ShowDialog(this);
        return result;
    }

    // ═══════════════════════════════════════════════════════════
    //  Solution / project finders
    // ═══════════════════════════════════════════════════════════
    private string? FindSolutionFile()
    {
        var dir = _projectPath ?? _viewModel.CurrentProjectPath;
        return string.IsNullOrEmpty(dir) ? null : FindSolutionFileFromPath(dir);
    }



    // All project-file extensions that the Properties window understands.
    // MSBuild-based (.csproj, .fsproj, .vbproj, .nfproj) get full editing;
    // others (.pyproj, .esproj, .njsproj, .sqlproj, …) open with basic info.
    private static readonly string[] _projectExtensions =
    {
        ".csproj", ".fsproj", ".vbproj", ".nfproj",
        ".pyproj", ".esproj", ".njsproj", ".sqlproj",
        ".vcxproj", ".wixproj", ".shproj",
    };

    private string? FindProjectFile(string directoryOrFile)
    {
        if (File.Exists(directoryOrFile))
        {
            var ext = Path.GetExtension(directoryOrFile).ToLowerInvariant();
            if (_projectExtensions.Contains(ext))
                return directoryOrFile;
        }

        var dir = File.Exists(directoryOrFile) ? Path.GetDirectoryName(directoryOrFile) : directoryOrFile;
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;

        // Search in priority order: C# first, then others
        foreach (var ext in _projectExtensions)
        {
            var found = Directory.GetFiles(dir, $"*{ext}", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (found != null) return found;
        }
        return null;
    }

    // ═══════════════════════════════════════════════════════════
    //  Build / Run / Clean — stubs (removed for icon generator)
    // ═══════════════════════════════════════════════════════════
    private Task BuildProjectAsync()
    {
        _viewModel.StatusText = "Build is not available in Insait Edit ImageCreator";
        return Task.CompletedTask;
    }

    private Task RebuildProjectAsync()
    {
        _viewModel.StatusText = "Rebuild is not available in Insait Edit ImageCreator";
        return Task.CompletedTask;
    }

    private Task CleanProjectAsync()
    {
        _viewModel.StatusText = "Clean is not available in Insait Edit ImageCreator";
        return Task.CompletedTask;
    }

    private Task RunProjectAsync()
    {
        _viewModel.StatusText = "Run is not available in Insait Edit ImageCreator";
        return Task.CompletedTask;
    }

    private Task RunProjectInDebugModeAsync()
    {
        _viewModel.StatusText = "Debug is not available in Insait Edit ImageCreator";
        return Task.CompletedTask;
    }

    private void StopRunningProcess()
    {
        _viewModel.StatusText = "Stopped";
    }

    private void UpdateRunConfigurationDisplay() { }

    private void OnRunOutput(object? sender, EventArgs e) { }
    private void OnRunCompleted(object? sender, EventArgs e) { }

    private async Task OpenSolutionAsync()
    {
        var tl = GetTopLevel(this);
        if (tl == null) return;
        var files = await tl.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Solution or Project",
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("Solution / Project Files") { Patterns = new[] { "*.sln", "*.slnx", "*.csproj", "*.fsproj", "*.nfproj", "*.vbproj" } },
                new("All Files") { Patterns = new[] { "*.*" } }
            }
        });
        if (files.Count > 0) { var fp = files[0].Path.LocalPath; _projectPath = fp; LoadProject(fp); UpdateTitle(); }
    }

    private async Task CreateNewSolutionAsync()
    {
        var result = await new NewSolutionWindow().ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result))
        {
            var dir = File.Exists(result) ? Path.GetDirectoryName(result) ?? result : result;
            await LoadWorkspaceDirectoryAsync(dir);
            UpdateTitle(); _viewModel.StatusText = $"Created solution: {Path.GetFileName(result)}";
        }
    }

    private async Task AddNewProjectToSolutionAsync()
    {
        var sln = FindSolutionFile();
        if (string.IsNullOrEmpty(sln)) { _viewModel.StatusText = "No solution found"; return; }
        var result = await new AddProjectToSolutionWindow(sln).ShowDialog<string?>(this);
        if (!string.IsNullOrEmpty(result)) { RefreshFileTree(); _viewModel.StatusText = $"Added project: {Path.GetFileNameWithoutExtension(result)}"; }
    }

    // ═══════════════════════════════════════════════════════════
    //  Layout Manager — unified panel show/hide logic
    //  Tracks every panel's visibility + size so that Zen Mode
    //  and individual toggles never desynchronise.
    // ═══════════════════════════════════════════════════════════

    // ── Runtime state (single source of truth) ───────────────
    private bool _leftPanelVisible = true;
    private bool _rightPanelVisible = true;
    private bool _bottomPanelVisible = true;
    private bool _activityBarVisible = true;

    // ── Saved dimensions (last non-zero values) ───────────────
    private double _leftPanelWidth = 250;
    private double _rightPanelWidth = 300;
    private double _bottomPanelHeight = 200;

    // ── Zen mode ─────────────────────────────────────────────
    private bool _isZenMode = false;

    // ── Grid / control accessors ──────────────────────────────
    private Grid? GetMainGrid() => this.FindControl<Grid>("MainContentGrid");
    private Grid? GetEditorGrid() => this.FindControl<Grid>("EditorGrid");
    private Border? GetSidePanel() => this.FindControl<Border>("SidePanelBorder");
    private Border? GetAIPanel() => this.FindControl<Border>("AIPanelBorder");
    private GridSplitter? LeftSplitter => this.FindControl<GridSplitter>("LeftPanelSplitter");
    private GridSplitter? RightSplitter => this.FindControl<GridSplitter>("RightPanelSplitter");
    private GridSplitter? BottomSplitter => this.FindControl<GridSplitter>("BottomPanelSplitter");

    // ── Low-level helpers ─────────────────────────────────────

    /// <summary>Apply left-panel visibility + column widths atomically.</summary>
    private void ApplyLeftPanel(bool visible)
    {
        var grid = GetMainGrid();
        if (grid == null || grid.ColumnDefinitions.Count < 2) return;

        if (visible && _leftPanelWidth < 50) _leftPanelWidth = 250;

        // Col 0 = SidePanel, Col 1 = LeftSplitter (activity bar removed)
        var col0 = grid.ColumnDefinitions[0];
        var col1 = grid.ColumnDefinitions[1];
        col0.MinWidth = 0;
        col1.MinWidth = 0;
        col0.Width = visible ? new GridLength(_leftPanelWidth) : new GridLength(0);
        col1.Width = visible ? new GridLength(5) : new GridLength(0);

        var border = GetSidePanel();
        var splitter = LeftSplitter;
        if (border != null) border.IsVisible = visible;
        if (splitter != null) splitter.IsVisible = visible;

        _leftPanelVisible = visible;
    }

    /// <summary>Activity bar removed — no-op kept for Zen mode compatibility.</summary>
    private void ApplyActivityBar(bool visible)
    {
        _activityBarVisible = visible;
    }

    /// <summary>Apply right-panel (AI) visibility + column widths atomically.</summary>
    private void ApplyRightPanel(bool visible)
    {
        var grid = GetMainGrid();
        if (grid == null || grid.ColumnDefinitions.Count < 5) return;

        if (visible && _rightPanelWidth < 50) _rightPanelWidth = 300;

        // Col 3 = RightSplitter, Col 4 = AIPanel (activity bar removed, so all shifted -1)
        var col3 = grid.ColumnDefinitions[3];
        var col4 = grid.ColumnDefinitions[4];
        col3.MinWidth = 0;
        col4.MinWidth = 0;
        col3.Width = visible ? new GridLength(5) : new GridLength(0);
        col4.Width = visible ? new GridLength(_rightPanelWidth) : new GridLength(0);

        var border = GetAIPanel();
        var splitter = RightSplitter;
        if (border != null) border.IsVisible = visible;
        if (splitter != null) splitter.IsVisible = visible;

        _rightPanelVisible = visible;
    }

    /// <summary>Apply bottom-panel visibility + row heights atomically.</summary>
    private void ApplyBottomPanel(bool visible)
    {
        var grid = GetEditorGrid();
        if (grid == null || grid.RowDefinitions.Count < 4) return;

        if (visible && _bottomPanelHeight < 30) _bottomPanelHeight = 200;

        var row2 = grid.RowDefinitions[2];
        var row3 = grid.RowDefinitions[3];
        row2.MinHeight = 0;
        row3.MinHeight = 0;
        row2.Height = visible ? new GridLength(5) : new GridLength(0);
        row3.Height = visible ? new GridLength(_bottomPanelHeight) : new GridLength(0);

        var splitter = BottomSplitter;
        if (splitter != null) splitter.IsVisible = visible;

        _bottomPanelVisible = visible;
    }

    /// <summary>Snapshot current real sizes from the live grid before hiding.</summary>
    private void SnapshotSizes()
    {
        var mg = GetMainGrid();
        var eg = GetEditorGrid();

        // Col 0 = SidePanel, Col 4 = AIPanel (5 columns total after activity bar removed)
        if (mg != null && mg.ColumnDefinitions.Count >= 5)
        {
            var lw = mg.ColumnDefinitions[0].ActualWidth;
            var rw = mg.ColumnDefinitions[4].ActualWidth;
            if (lw > 50) _leftPanelWidth = lw;
            if (rw > 50) _rightPanelWidth = rw;
        }
        if (eg != null && eg.RowDefinitions.Count >= 4)
        {
            var bh = eg.RowDefinitions[3].ActualHeight;
            if (bh > 30) _bottomPanelHeight = bh;
        }
    }

    // ── Public toggle methods ─────────────────────────────────

    /// <summary>Toggle left explorer/side panel.</summary>
    private void ToggleLeftPanel()
    {
        if (_leftPanelVisible) SnapshotSizes();
        ApplyLeftPanel(!_leftPanelVisible);
    }

    /// <summary>Toggle right AI panel.</summary>
    internal void ToggleAIPanel()
    {
        if (_rightPanelVisible) SnapshotSizes();
        ApplyRightPanel(!_rightPanelVisible);
    }

    /// <summary>Toggle bottom terminal/output panel.</summary>
    private void ToggleBottomPanel()
    {
        if (_bottomPanelVisible) SnapshotSizes();
        ApplyBottomPanel(!_bottomPanelVisible);
    }

    /// <summary>Ensure left panel is visible (restores if collapsed).</summary>
    private void EnsureLeftPanelVisible()
    {
        if (!_leftPanelVisible) ApplyLeftPanel(true);
    }

    /// <summary>Ensure bottom panel is visible with a minimum height.</summary>
    private void EnsureBottomPanelVisible()
    {
        if (!_bottomPanelVisible || _bottomPanelHeight < 30)
        {
            if (_bottomPanelHeight < 30) _bottomPanelHeight = 200;
            ApplyBottomPanel(true);
        }
        else
        {
            // Already logically visible; ensure rows are not physically zero
            // (e.g. after restore from Zen Mode before layout pass ran)
            var grid = GetEditorGrid();
            if (grid != null && grid.RowDefinitions.Count >= 4)
            {
                if (grid.RowDefinitions[3].Height.Value < 10)
                    grid.RowDefinitions[3].Height = new GridLength(_bottomPanelHeight);
                if (grid.RowDefinitions[2].Height.Value < 4)
                    grid.RowDefinitions[2].Height = new GridLength(5);
            }
            var sp = BottomSplitter;
            if (sp != null) sp.IsVisible = true;
        }
    }

    // ── Zen Mode ─────────────────────────────────────────────

    // Saved pre-zen panel visibility
    private bool _zenSavedLeft, _zenSavedRight, _zenSavedBottom, _zenSavedActivity;

    private void ToggleZenMode()
    {
        if (GetMainGrid() == null || GetEditorGrid() == null) return;

        _isZenMode = !_isZenMode;

        if (_isZenMode)
        {
            // Save current visibility before hiding
            _zenSavedLeft = _leftPanelVisible;
            _zenSavedRight = _rightPanelVisible;
            _zenSavedBottom = _bottomPanelVisible;
            _zenSavedActivity = _activityBarVisible;

            // Snapshot real sizes before collapsing
            SnapshotSizes();

            // Hide everything
            ApplyActivityBar(false);
            ApplyLeftPanel(false);
            ApplyRightPanel(false);
            ApplyBottomPanel(false);

            _viewModel.StatusText = LocalizationService.Get("Menu.ZenMode");
        }
        else
        {
            // Restore exactly what was visible before Zen mode
            ApplyActivityBar(_zenSavedActivity);
            ApplyLeftPanel(_zenSavedLeft);
            ApplyRightPanel(_zenSavedRight);
            ApplyBottomPanel(_zenSavedBottom);

            _viewModel.StatusText = LocalizationService.Get("Menu.MaximizeRestore");
        }
    }

    private string ResolveCurrentProjectWorkingDirectory()
    {
        var projectFolder = ResolveImageProjectFolder();
        if (!string.IsNullOrWhiteSpace(projectFolder) && Directory.Exists(projectFolder))
            return projectFolder;

        var workspaceRoot = GetWorkspaceRootDirectory();
        if (!string.IsNullOrWhiteSpace(workspaceRoot) && Directory.Exists(workspaceRoot))
            return workspaceRoot;

        return Environment.CurrentDirectory;
    }

    private async Task ExecuteAIChatCommandAsync()
    {
        var input = this.FindControl<TextBox>("AIChatInput");
        if (input == null) return;
        var cmd = input.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(cmd)) return;
        input.Text = string.Empty;
        AddAIMessage(cmd, isUser: true);

        _copilotCliService.WorkingDirectory = ResolveCurrentProjectWorkingDirectory();
        var result = await _copilotCliService.ExecuteAsync(cmd);
        AddAIMessage(result.Success ? result.Output : $"❌ {result.Output}", isUser: false);

        this.FindControl<ScrollViewer>("AIChatScrollViewer")?.ScrollToEnd();
    }

    private void AddAIMessage(string text, bool isUser)
    {
        var messages = this.FindControl<StackPanel>("AIChatMessages");
        if (messages == null) return;
        messages.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.Parse(isUser ? "#FF3D1D0A" : "#40DCC4FF")),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 4),
            MaxWidth = 280,
            HorizontalAlignment = isUser ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left,
            Child = new SelectableTextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = Brushes.White,
                SelectionBrush = new SolidColorBrush(Color.Parse("#60DCC4FF")),
                SelectionForegroundBrush = new SolidColorBrush(Color.Parse("#FF1F1A24"))
            }
        });
    }

    // ═══════════════════════════════════════════════════════════
    //  Dialog helpers
    // ═══════════════════════════════════════════════════════════
    private async Task<string?> ShowInputDialogAsync(string title, string prompt, string defaultValue = "", string icon = "✏️")
    {
        var dialog = new InputDialog(title, prompt, defaultValue, icon);
        await dialog.ShowDialog(this);
        return dialog.Result;
    }

    private async Task<bool> ShowConfirmDialogAsync(string title, string message)
    {
        var dialog = new ConfirmDialog(
            title,
            message,
            LocalizationService.Get("Common.Yes"),
            LocalizationService.Get("Common.No"),
            icon: "🗑️",
            danger: true);

        await dialog.ShowDialog(this);
        return dialog.Result;
    }

    private async void EncodingButton_Click(object? sender, RoutedEventArgs e)
    {
        var tab = GetEditableActiveTab("change file encoding");
        if (tab == null)
            return;

        var window = new EncodingWindow(tab.FileName, tab.EncodingKind);
        await window.ShowDialog(this);
        if (window.SelectedEncodingKind == tab.EncodingKind)
            return;

        tab.EncodingKind = window.SelectedEncodingKind;
        tab.IsDirty = true;
        _viewModel.StatusText = $"Encoding set to {GetEncodingDisplayName(tab.EncodingKind)} for {tab.FileName}";
        UpdateEditorStatusBar();
    }

    private async void LineEndingsButton_Click(object? sender, RoutedEventArgs e)
    {
        var tab = GetEditableActiveTab("change line endings");
        if (tab == null)
            return;

        var selection = await ShowSelectionDialogAsync(
            "Line Endings",
            "Choose which end-of-line sequence should be used when saving this file.",
            new List<(string Label, string Value)>
            {
                ("Windows (CRLF)", "\r\n"),
                ("Unix (LF)", "\n"),
                ("Classic Mac (CR)", "\r")
            },
            tab.LineEnding);

        if (string.IsNullOrEmpty(selection) || selection == tab.LineEnding)
            return;

        tab.LineEnding = selection;
        tab.IsDirty = true;
        _viewModel.StatusText = $"Line endings set to {GetLineEndingDisplayName(tab.LineEnding)} for {tab.FileName}";
        UpdateEditorStatusBar();
    }

    private async void LanguageModeButton_Click(object? sender, RoutedEventArgs e)
    {
        var tab = GetEditableActiveTab("change language mode");
        if (tab == null)
            return;

        var selection = await ShowSelectionDialogAsync(
            "Language Mode",
            "Select a language label for the current tab.",
            new List<(string Label, string Value)>
            {
                ("C#", "csharp"),
                ("XML", "xml"),
                ("JSON", "json"),
                ("YAML", "yaml"),
                ("JavaScript", "javascript"),
                ("TypeScript", "typescript"),
                ("Markdown", "markdown"),
                ("PowerShell", "powershell"),
                ("Python", "python"),
                ("Plain Text", "plaintext")
            },
            tab.Language);

        if (string.IsNullOrEmpty(selection) || selection == tab.Language)
            return;

        tab.Language = selection;
        _viewModel.StatusText = $"Language mode set to {GetLanguageDisplayName(tab.Language)}";
        UpdateEditorStatusBar();
        if (_viewModel.ActiveTab == tab)
            ShowTabInEditor(tab);
    }

    private async void CursorPositionButton_Click(object? sender, RoutedEventArgs e)
    {
        var tab = GetEditableActiveTab("go to a line");
        if (tab == null)
            return;

        var value = await ShowInputDialogAsync("Go to Line", "Enter line or line:column", $"{tab.CursorLine}:{tab.CursorColumn}", "📍");
        if (string.IsNullOrWhiteSpace(value))
            return;

        var parts = value.Split(new[] { ':', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (!int.TryParse(parts.ElementAtOrDefault(0), out var line) || line < 1)
        {
            _viewModel.StatusText = "Invalid line number.";
            return;
        }

        var column = 1;
        if (parts.Length > 1 && int.TryParse(parts[1], out var parsedColumn) && parsedColumn > 0)
            column = parsedColumn;

        _insaitEditor?.GoToLine(line, column);
        tab.CursorLine = line;
        tab.CursorColumn = column;
        UpdateCursorPositionDisplay(line, column);
        UpdateEditorStatusBar();
        _viewModel.StatusText = $"Moved to line {line}, column {column}";
    }

    private async void IndentationButton_Click(object? sender, RoutedEventArgs e)
    {
        var tab = GetEditableActiveTab("change indentation");
        if (tab == null)
            return;

        var currentValue = tab.UsesTabs ? $"tabs:{tab.IndentSize}" : $"spaces:{tab.IndentSize}";
        var selection = await ShowSelectionDialogAsync(
            "Indentation",
            "Choose how leading indentation should be normalized for the current document.",
            new List<(string Label, string Value)>
            {
                ("Spaces: 2", "spaces:2"),
                ("Spaces: 4", "spaces:4"),
                ("Tabs: 4", "tabs:4")
            },
            currentValue);

        if (string.IsNullOrEmpty(selection))
            return;

        var useTabs = selection.StartsWith("tabs:", StringComparison.Ordinal);
        var indentSize = int.TryParse(selection.Split(':').LastOrDefault(), out var size) ? Math.Max(size, 1) : 4;

        var currentContent = tab.Content;
        if (_viewModel.ActiveTab == tab && _insaitEditor != null)
            currentContent = await _insaitEditor.GetContentAsync();

        var convertedContent = ConvertIndentation(currentContent, useTabs, indentSize);

        tab.UsesTabs = useTabs;
        tab.IndentSize = indentSize;
        tab.Content = convertedContent;
        tab.IsDirty = true;

        if (_viewModel.ActiveTab == tab && _insaitEditor != null)
            _insaitEditor.SetContent(convertedContent, tab.Language);

        UpdateEditorStatusBar();
        _viewModel.StatusText = useTabs
            ? $"Indentation converted to tabs ({indentSize})."
            : $"Indentation converted to spaces ({indentSize}).";
    }

    // ═══════════════════════════════════════════════════════════
    //  AXAML event handlers
    // ═══════════════════════════════════════════════════════════

    // Toolbar
    private async void BuildProject_Click(object? sender, RoutedEventArgs e) => await BuildProjectAsync();
    private async void RunProject_Click(object? sender, RoutedEventArgs e) => await RunProjectAsync();
    private async void DebugProject_Click(object? sender, RoutedEventArgs e) => await RunProjectInDebugModeAsync();
    private void StopProject_Click(object? sender, RoutedEventArgs e) { StopRunningProcess(); }
    private async void RestartProject_Click(object? sender, RoutedEventArgs e) { StopRunningProcess(); await RunProjectAsync(); }
    private void CancelBuild_Click(object? sender, RoutedEventArgs e) { StopRunningProcess(); _viewModel.StatusText = "Stopped"; }

    // Tool-window tabs
    private void TerminalTab_Click(object? sender, RoutedEventArgs e) => SwitchToolWindowPanel("terminal");
    private void ProblemsTab_Click(object? sender, RoutedEventArgs e) => SwitchToolWindowPanel("problems");
    private void BuildTab_Click(object? sender, RoutedEventArgs e) => SwitchToolWindowPanel("build");
    private void RunTab_Click(object? sender, RoutedEventArgs e) => SwitchToolWindowPanel("run");
    private void StatusProblems_Click(object? sender, RoutedEventArgs e) => SwitchToolWindowPanel("problems");
    private void NewTerminal_Click(object? sender, RoutedEventArgs e)
    {
        switch (_activeToolWindowPanel)
        {
            case "problems":
                _ = AnalyzeProjectAsync();
                break;
            case "run":
                RenderPng_Click(sender, e);
                break;
            case "terminal":
                _terminalControl?.OpenExternalTerminal(
                    title: "Insait Edit ImageCreator — Terminal",
                    command: null);
                _viewModel.StatusText = LocalizationService.Get("Menu.NewTerminal");
                break;
            default:
                RunImage_Click(sender, e);
                break;
        }
    }
    private void ClearTerminal_Click(object? sender, RoutedEventArgs e)
    {
        switch (_activeToolWindowPanel)
        {
            case "problems":
                ClearAllProblemSources();
                _viewModel.StatusText = "Diagnostics cleared";
                break;
            case "run":
                ClearExportLog();
                _viewModel.StatusText = "Export log cleared";
                break;
            case "terminal":
                _terminalControl?.ClearTerminal();
                break;
            default:
                ClearPreviewLog();
                _viewModel.StatusText = "Preview log cleared";
                break;
        }
    }
    private void MinimizePanel_Click(object? sender, RoutedEventArgs e)
    {
        SnapshotSizes();
        ApplyBottomPanel(false);
    }
    private void MaximizePanel_Click(object? sender, RoutedEventArgs e)
    {
        _bottomPanelHeight = Math.Max(_bottomPanelHeight, 350);
        ApplyBottomPanel(true);
    }
    private void HidePanel_Click(object? sender, RoutedEventArgs e) => MinimizePanel_Click(sender, e);

    // Editor tabs
    private void TabButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is EditorTab tab)
        {
            _viewModel.ActiveTab = tab;
            ShowTabInEditor(tab);
            UpdateAxamlPreviewButton();
            UpdateTabButtonStyles();
        }
    }
    private async void CloseTabButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not EditorTab tab) return;
        if (tab.IsDirty)
        {
            var res = await ShowSaveConfirmationDialogAsync(tab.FileName);
            if (res == SaveConfirmationResult.Save) await SaveCurrentFileAsync();
            else if (res == SaveConfirmationResult.Cancel) return;
        }
        _viewModel.CloseTab(tab);
        if (_insaitEditor != null)
        {
            if (_viewModel.ActiveTab != null)
                ShowTabInEditor(_viewModel.ActiveTab);
            else
                _insaitEditor.SetContent(string.Empty, "plaintext");
        }
        UpdateWelcomeScreenVisibility();
        UpdateAxamlPreviewButton();
        UpdateTabButtonStyles();
    }

    // AI Chat
    private void GitHubTui_Click(object? sender, RoutedEventArgs e)
    {
        var workingDirectory = ResolveCurrentProjectWorkingDirectory();
        if (_terminalControl != null)
            _terminalControl.WorkingDirectory = workingDirectory;

        _terminalControl?.OpenGitHubCopilotTerminal();
        SwitchToolWindowPanel("terminal");
        _viewModel.StatusText = $"GitHub Copilot CLI opened in: {workingDirectory}";
    }
    private void ClearAIChat_Click(object? sender, RoutedEventArgs e)
    {
        var m = this.FindControl<StackPanel>("AIChatMessages");
        if (m == null) return;
        // Keep only the welcome banner (first child)
        while (m.Children.Count > 1) m.Children.RemoveAt(m.Children.Count - 1);
    }
    private void CloseAIPanel_Click(object? sender, RoutedEventArgs e) => ToggleAIPanel();
    private async void AIChatInput_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { e.Handled = true; await ExecuteAIChatCommandAsync(); }
    }
    private async void SendAI_Click(object? sender, RoutedEventArgs e) => await ExecuteAIChatCommandAsync();

    // Context menu
    private void ContextMenu_AddReference_Click(object? sender, RoutedEventArgs e) => _viewModel.StatusText = "Add Reference coming soon...";
    private void ContextMenu_Cut_Click(object? sender, RoutedEventArgs e)
    {
        var items = GetSelectedTreeItems();
        if (items.Count == 0) return;
        var paths = string.Join(Environment.NewLine, items.Select(x => x.FullPath));
        _ = CopyToClipboardAsync(paths);
        _viewModel.StatusText = items.Count == 1
            ? "Cut: " + items[0].Name
            : "Cut " + items.Count + " items";
    }
    private void ContextMenu_Copy_Click(object? sender, RoutedEventArgs e)
    {
        var items = GetSelectedTreeItems();
        if (items.Count == 0) return;
        var paths = string.Join(Environment.NewLine, items.Select(x => x.FullPath));
        _ = CopyToClipboardAsync(paths);
        _viewModel.StatusText = items.Count == 1
            ? "Copied path: " + items[0].FullPath
            : "Copied " + items.Count + " paths to clipboard";
    }
    private void ContextMenu_Paste_Click(object? sender, RoutedEventArgs e) { }

    // ── Допоміжний: показати/приховати пункт меню ───────────
  



    private void ContextMenu_CopyFileName_Click(object? sender, RoutedEventArgs e)
    {
        var item = GetSelectedTreeItem();
        if (item == null) return;
        _ = CopyToClipboardAsync(item.Name);
        _viewModel.StatusText = "Copied: " + item.Name;
    }

    private void ContextMenu_Properties_Click(object? sender, RoutedEventArgs e)
    {
        var item = GetSelectedTreeItem();
        if (item == null) return;



        // Determine the project file:
        //   1. Item is itself a project node
        //   2. Walk the tree model's ParentItem chain looking for a Project ancestor
        //   3. Fallback: walk the file-system directory tree upward
        string? projectFile = null;

        if (item.ItemType == FileTreeItemType.Project)
        {
            projectFile = FindProjectFile(item.FullPath);
        }
        else
        {
            // Traverse tree parent chain
            var current = item.ParentItem;
            while (current != null)
            {
                if (current.ItemType == FileTreeItemType.Project)
                {
                    projectFile = FindProjectFile(current.FullPath);
                    break;
                }
                current = current.ParentItem;
            }

            // Filesystem fallback
            if (string.IsNullOrEmpty(projectFile))
            {
                var startDir = item.IsDirectory
                    ? item.FullPath
                    : Path.GetDirectoryName(item.FullPath);
                if (!string.IsNullOrEmpty(startDir))
                    projectFile = FindProjectFileInParents(startDir);
            }
        }



        _viewModel.StatusText = "No project file found for selected item";
    }

    // ═══════════════════════════════════════════════════════════
    //  AXAML Preview
    // ═══════════════════════════════════════════════════════════

    /// <summary>Show or hide the AXAML preview button based on the active tab.</summary>
    internal void UpdateAxamlPreviewButton()
    {
        var btn = this.FindControl<Button>("AxamlPreviewButton");
        if (btn == null) return;

        var tab = _viewModel.ActiveTab;
        var ext = Path.GetExtension(tab?.FilePath ?? string.Empty).ToLowerInvariant();
        btn.IsVisible = ext is ".axaml" or ".xaml";
        UpdatePreviewWorkspaceInfo();
    }

    private void OpenLastExportedImage_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastExportedImagePath) || !File.Exists(_lastExportedImagePath))
        {
            _viewModel.StatusText = "No exported PNG to open";
            return;
        }

        try
        {
            var viewer = new ImageViewerWindow(_lastExportedImagePath);
            viewer.Show(this);
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = $"Failed to open exported image: {ex.Message}";
        }
    }

    private void OpenLastExportFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastExportedImagePath))
        {
            _viewModel.StatusText = "No exported PNG folder to open";
            return;
        }

        OpenPathInExplorer(_lastExportedImagePath);
    }

    private async void AxamlPreview_Click(object? sender, RoutedEventArgs e)
        => await OpenAxamlPreviewAsync();

    private async void AnalyzeProject_Click(object? sender, RoutedEventArgs e)
        => await AnalyzeProjectAsync();

    private async Task OpenAxamlPreviewAsync()
    {
        SwitchToolWindowPanel("build");

        var tab = _viewModel.ActiveTab;
        var payload = await BuildAxamlPreviewPayloadAsync(tab);
        if (payload == null)
        {
            var activeLabel = tab?.FileName ?? "image project";
            _viewModel.StatusText = $"Preview failed: cannot build preview for {activeLabel}";
            AppendPreviewLog($"Preview failed: unable to build preview payload for '{activeLabel}'.");
            return;
        }

        _viewModel.StatusText = $"Opening preview: {Path.GetFileName(payload.Value.MainPath)}";
        AppendPreviewLog($"Opening design preview for '{Path.GetFileName(payload.Value.MainPath)}'.");

        ShowOrUpdateAxamlPreviewWindow(payload.Value.MainPath, payload.Value.Content, activate: true);
    }

    private void ContextMenu_AddExistingProject_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "Add Existing Project coming soon...";
    }

    private void ContextMenu_AddExistingItem_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "Add Existing Item coming soon...";
    }

    private void ContextMenu_BuildProject_Click(object? sender, RoutedEventArgs e)
    {
        _ = BuildProjectAsync();
    }

    private void ContextMenu_RebuildProject_Click(object? sender, RoutedEventArgs e)
    {
        _ = RebuildProjectAsync();
    }

    private void ContextMenu_CleanProject_Click(object? sender, RoutedEventArgs e)
    {
        _ = CleanProjectAsync();
    }

    private void ContextMenu_RunProject_Click(object? sender, RoutedEventArgs e)
    {
        _ = RunProjectAsync();
    }

    private void ContextMenu_NewAvaloniaWindow_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "New Avalonia Window coming soon...";
    }

    private void ContextMenu_NewAvaloniaUserControl_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "New Avalonia UserControl coming soon...";
    }

    private void ContextMenu_RemoveFromSolution_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "Remove from Solution coming soon...";
    }

    private void ContextMenu_UnloadProject_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel.StatusText = "Unload Project coming soon...";
    }

    private void ContextMenu_GitCommit_Click(object? sender, RoutedEventArgs e)
    {
        _ = OpenGitWindowAsync();
    }

    private void ContextMenu_GitHistory_Click(object? sender, RoutedEventArgs e)
    {
        _ = OpenGitWindowAsync();
    }

    private void ContextMenu_GitRevert_Click(object? sender, RoutedEventArgs e)
    {
        _ = OpenGitWindowAsync();
    }

    private void ContextMenu_CopyRelativePath_Click(object? sender, RoutedEventArgs e)
    {
        var item = GetSelectedTreeItem();
        if (item != null && !string.IsNullOrEmpty(item.FullPath))
        {
            var relativePath = GetRelativePath(item.FullPath, _projectPath ?? _viewModel.CurrentProjectPath);
            CopyToClipboardAsync(relativePath ?? item.FullPath);
        }
    }

    

    private void UpdateTabDiagnosticIndicators()
    {
        foreach (var tab in _viewModel.Tabs)
        {
            if (tab.IsWelcomeTab) continue;

            var diagnostics = _projectAnalysisDiagnostics
                .Concat(_liveEditorDiagnostics)
                .Concat(_liveAxamlRuntimeDiagnostics)
                .Where(d => string.Equals(d.FilePath, tab.FilePath, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var errorCount = diagnostics.Count(d => d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Error);
            var warningCount = diagnostics.Count(d => d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Warning);
            var infoCount = diagnostics.Count(d => d.Severity == Insait_Edit_ImageCreator.ViewModels.DiagnosticSeverity.Info);

            tab.ErrorCount = errorCount;
            tab.WarningCount = warningCount;
            tab.HasErrors = errorCount > 0;
            tab.HasWarnings = warningCount > 0;
        }
    }







    private void ApplyWelcomeScreenLocalization(Func<string, string> L)
    {
        var subtitle = this.FindControl<TextBlock>("WelcomeMainSubtitle");
        if (subtitle != null) subtitle.Text = L("WelcomeScreen.Subtitle");

        var cardNew = this.FindControl<TextBlock>("WelcomeCardNewProject");
        if (cardNew != null) cardNew.Text = L("WelcomeScreen.NewProject");

        var cardOpen = this.FindControl<TextBlock>("WelcomeCardOpen");
        if (cardOpen != null) cardOpen.Text = L("WelcomeScreen.Open");

        var cardClone = this.FindControl<TextBlock>("WelcomeCardClone");
        if (cardClone != null) cardClone.Text = L("WelcomeScreen.Clone");

        var tip = this.FindControl<TextBlock>("WelcomeTip");
        if (tip != null) tip.Text = L("WelcomeScreen.Tip");

        var shortcutNew = this.FindControl<TextBlock>("WelcomeShortcutNew");
        if (shortcutNew != null) shortcutNew.Text = L("WelcomeScreen.NewProject");

        var shortcutOpen = this.FindControl<TextBlock>("WelcomeShortcutOpen");
        if (shortcutOpen != null) shortcutOpen.Text = L("WelcomeScreen.Open");
    }

    private string? FindSolutionFileFromPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir)) return null;

        var directory = new DirectoryInfo(dir);
        while (directory != null)
        {
            var slnFiles = directory.GetFiles("*.sln");
            if (slnFiles.Length > 0)
                return slnFiles[0].FullName;

            var slnxFiles = directory.GetFiles("*.slnx");
            if (slnxFiles.Length > 0)
                return slnxFiles[0].FullName;

            directory = directory.Parent;
        }

        return null;
    }

    private string? FindProjectFileInParents(string startPath)
    {
        if (string.IsNullOrEmpty(startPath)) return null;

        var dir = new DirectoryInfo(startPath);
        while (dir != null)
        {
            foreach (var ext in _projectExtensions)
            {
                var found = dir.GetFiles($"*{ext}").FirstOrDefault();
                if (found != null)
                    return found.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }

    private static string GetRelativePath(string fullPath, string? rootPath)
    {
        if (string.IsNullOrEmpty(rootPath))
            return fullPath;

        var root = NormalizePath(rootPath);
        var full = NormalizePath(fullPath);

        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            var relative = full[root.Length..].TrimStart(Path.DirectorySeparatorChar);
            return relative;
        }

        return fullPath;
    }
}

