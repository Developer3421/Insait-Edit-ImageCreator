using Insait_Edit_ImageCreator.Controls;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator.InsaitCodeEditor;

internal sealed class InsaitQuickFixItem
{
    public QuickFixSuggestion Suggestion      { get; }
    public DiagnosticSpan     SourceDiagnostic { get; }

    public InsaitQuickFixItem(QuickFixSuggestion suggestion, DiagnosticSpan diag)
    {
        Suggestion       = suggestion;
        SourceDiagnostic = diag;
    }

    public override string ToString()
    {
        var icon = Suggestion.Kind switch
        {
            QuickFixKind.AddUsing     => "📦",
            QuickFixKind.InsertCode   => "✏",
            QuickFixKind.RemoveCode   => "🗑",
            QuickFixKind.RoslynFix    => "🔧",
            _                         => "💡",
        };
        return $"{icon}  {Suggestion.Title}";
    }
}

