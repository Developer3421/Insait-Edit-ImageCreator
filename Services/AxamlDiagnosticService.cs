using Insait_Edit_ImageCreator.Controls;
using Insait_Edit_ImageCreator.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Insait_Edit_ImageCreator.Services;

/// <summary>
/// Lightweight AXAML/XAML syntax diagnostics used for manual analysis and
/// live editor validation. Keeps validation editor-safe and dependency-light
/// by focusing on well-formed XML errors with precise line/column mapping.
/// </summary>
public static class AxamlDiagnosticService
{
    private const string SyntaxErrorCode = "AXAML0001";
    private const string UnexpectedTextCode = "AXAML0002";
    private const string NestedNamespaceCode = "AXAML0100";

    private static readonly HashSet<string> LayoutContainerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Window", "UserControl", "Grid", "StackPanel", "Canvas", "DockPanel", "WrapPanel",
        "UniformGrid", "Panel", "Border", "Viewbox", "ScrollViewer", "ItemsControl",
        "ContentPresenter", "TemplatedControl", "TransitioningContentControl"
    };

    private static readonly Regex LinePositionRegex = new(@"line\s+(?<line>\d+)\s*,\s*position\s+(?<column>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsAxamlFile(string? filePath)
    {
        var extension = Path.GetExtension(filePath ?? string.Empty);
        return extension is not null &&
               (extension.Equals(".axaml", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".xaml", StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<DiagnosticSpan> AnalyzeInline(string filePath, string source)
    {
        var issues = CollectIssues(source);
        if (issues.Count == 0)
            return Array.Empty<DiagnosticSpan>();

        return issues.Select(issue => new DiagnosticSpan
            {
                StartOffset = issue.StartOffset,
                EndOffset = issue.EndOffset,
                Line = issue.Line,
                Column = issue.Column,
                Message = issue.Message,
                Code = issue.Code,
                Severity = issue.Severity
            })
            .ToList();
    }

    public static IReadOnlyList<DiagnosticItem> AnalyzeDocument(string filePath, string source)
    {
        var issues = CollectIssues(source);
        if (issues.Count == 0)
            return Array.Empty<DiagnosticItem>();

        return issues.Select(issue => new DiagnosticItem
            {
                Code = issue.Code,
                Message = issue.Message,
                FilePath = filePath ?? string.Empty,
                FileName = !string.IsNullOrWhiteSpace(filePath) ? Path.GetFileName(filePath) : "AXAML",
                Line = issue.Line,
                Column = issue.Column,
                Severity = issue.Severity switch
                {
                    DiagnosticSeverityKind.Error => DiagnosticSeverity.Error,
                    DiagnosticSeverityKind.Warning => DiagnosticSeverity.Warning,
                    DiagnosticSeverityKind.Info => DiagnosticSeverity.Info,
                    _ => DiagnosticSeverity.Hint
                }
            })
            .ToList();
    }

    private static List<AxamlSyntaxIssue> CollectIssues(string? source)
    {
        if (source == null)
            return new() { CreateIssue(string.Empty, "AXAML document is empty.", 1, 1, SyntaxErrorCode, DiagnosticSeverityKind.Error) };

        if (string.IsNullOrWhiteSpace(source))
            return new() { CreateIssue(source, "AXAML document is empty.", 1, 1, SyntaxErrorCode, DiagnosticSeverityKind.Error) };

        XDocument document;
        try
        {
            document = XDocument.Parse(source, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            return new() { CreateIssue(source, ex.Message, ex.LineNumber, ex.LinePosition, SyntaxErrorCode, DiagnosticSeverityKind.Error) };
        }
        catch (Exception ex)
        {
            var (line, column) = TryExtractLineAndColumn(ex.Message);
            return new() { CreateIssue(source, ex.Message, line, column, SyntaxErrorCode, DiagnosticSeverityKind.Error) };
        }

        var issues = new List<AxamlSyntaxIssue>();
        CollectUnexpectedTextIssues(document, source, issues);
        CollectNestedNamespaceWarnings(document, source, issues);

        return issues
            .GroupBy(issue => $"{issue.Code}\u001f{issue.Line}\u001f{issue.Column}\u001f{issue.Message}", StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(issue => issue.Line)
            .ThenBy(issue => issue.Column)
            .ToList();
    }

    private static void CollectUnexpectedTextIssues(XDocument document, string source, ICollection<AxamlSyntaxIssue> issues)
    {
        foreach (var parent in document.Descendants().Where(el => LayoutContainerNames.Contains(el.Name.LocalName)))
        {
            foreach (var textNode in parent.Nodes().OfType<XText>())
            {
                if (string.IsNullOrWhiteSpace(textNode.Value))
                    continue;

                var (line, column) = GetNodePosition(textNode);
                issues.Add(CreateIssue(
                    source,
                    $"Unexpected text inside '{parent.Name.LocalName}'. Remove stray characters or wrap them in a text control.",
                    line,
                    column,
                    UnexpectedTextCode,
                    DiagnosticSeverityKind.Error));
            }
        }
    }

    private static void CollectNestedNamespaceWarnings(XDocument document, string source, ICollection<AxamlSyntaxIssue> issues)
    {
        foreach (var element in document.Descendants().Where(el => el.Parent != null))
        {
            foreach (var attr in element.Attributes().Where(a => a.IsNamespaceDeclaration))
            {
                var (line, column) = GetNodePosition(element);
                issues.Add(CreateIssue(
                    source,
                    $"Nested xmlns declaration '{attr.Name}' should stay on the root document when possible.",
                    line,
                    column,
                    NestedNamespaceCode,
                    DiagnosticSeverityKind.Warning));
            }
        }
    }

    private static (int Line, int Column) TryExtractLineAndColumn(string? message)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            var match = LinePositionRegex.Match(message);
            if (match.Success &&
                int.TryParse(match.Groups["line"].Value, out var line) &&
                int.TryParse(match.Groups["column"].Value, out var column))
            {
                return (Math.Max(line, 1), Math.Max(column, 1));
            }
        }

        return (1, 1);
    }

    private static (int Line, int Column) GetNodePosition(XObject node)
    {
        if (node is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
            return (Math.Max(lineInfo.LineNumber, 1), Math.Max(lineInfo.LinePosition, 1));

        return (1, 1);
    }

    private static AxamlSyntaxIssue CreateIssue(string source, string message, int line, int column, string code, DiagnosticSeverityKind severity)
    {
        var safeLine = Math.Max(line, 1);
        var safeColumn = Math.Max(column, 1);
        var startOffset = GetOffset(source, safeLine, safeColumn);
        var endOffset = source.Length == 0
            ? 0
            : Math.Min(source.Length, Math.Max(startOffset + 1, GetLineEndOffset(source, startOffset)));

        if (endOffset <= startOffset && source.Length > 0)
            endOffset = Math.Min(source.Length, startOffset + 1);

        return new AxamlSyntaxIssue(safeLine, safeColumn, startOffset, endOffset, message, code, severity);
    }

    private static int GetOffset(string source, int line, int column)
    {
        if (string.IsNullOrEmpty(source))
            return 0;

        var currentLine = 1;
        var currentColumn = 1;

        for (var i = 0; i < source.Length; i++)
        {
            if (currentLine == line && currentColumn == column)
                return i;

            var ch = source[i];
            if (ch == '\r')
            {
                if (i + 1 < source.Length && source[i + 1] == '\n')
                    i++;
                currentLine++;
                currentColumn = 1;
                continue;
            }

            if (ch == '\n')
            {
                currentLine++;
                currentColumn = 1;
                continue;
            }

            currentColumn++;
        }

        return Math.Max(0, source.Length - 1);
    }

    private static int GetLineEndOffset(string source, int startOffset)
    {
        if (string.IsNullOrEmpty(source))
            return 0;

        for (var i = Math.Clamp(startOffset, 0, source.Length - 1); i < source.Length; i++)
        {
            if (source[i] is '\r' or '\n')
                return i;
        }

        return source.Length;
    }

    private sealed record AxamlSyntaxIssue(int Line, int Column, int StartOffset, int EndOffset, string Message, string Code, DiagnosticSeverityKind Severity);
}


