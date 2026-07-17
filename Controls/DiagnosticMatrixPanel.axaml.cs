using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Insait_Edit_ImageCreator.Services;
using System.Linq;

namespace Insait_Edit_ImageCreator.Controls;

public partial class DiagnosticMatrixPanel : UserControl
{
    public DiagnosticMatrixPanel()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public void SetSummary(DiagnosticMatrixSummary summary)
    {
        this.FindControl<TextBlock>("ErrorsValueText")!.Text = summary.TotalErrors.ToString();
        this.FindControl<TextBlock>("WarningsValueText")!.Text = summary.TotalWarnings.ToString();
        this.FindControl<TextBlock>("InfoValueText")!.Text = summary.TotalInfo.ToString();
        this.FindControl<TextBlock>("HintsValueText")!.Text = summary.TotalHints.ToString();

        this.FindControl<TextBlock>("MatrixSummaryText")!.Text = summary.IsClean
            ? "No diagnostics yet. Live AXAML and project analysis results will appear here."
            : $"{summary.Total} total diagnostics across {summary.ByFile.Count} file(s).";

        var topFile = summary.ByFile
            .OrderByDescending(f => f.Total)
            .ThenByDescending(f => f.Errors)
            .FirstOrDefault();

        this.FindControl<TextBlock>("TopFileText")!.Text = topFile == null
            ? "—"
            : $"{topFile.FileName} · {topFile.Total} issue(s) ({topFile.Errors}E/{topFile.Warnings}W/{topFile.Info}I/{topFile.Hints}H)";

        var topCode = summary.ByCode.FirstOrDefault();
        this.FindControl<TextBlock>("TopCodeText")!.Text = topCode == null
            ? "—"
            : $"{topCode.Code} · {topCode.Count} occurrence(s) · {topCode.Sample}";
    }
}

