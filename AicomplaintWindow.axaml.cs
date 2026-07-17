using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Insait_Edit_ImageCreator.Services;
using System;
using System.Diagnostics;
using System.Text;

namespace Insait_Edit_ImageCreator;

public partial class AicomplaintWindow : Window
{
    private const string TargetEmail = "insaitapps@yahoo.com";
    private bool _isMaximized;
    private PixelPoint _restorePosition;
    private Size _restoreSize;

    public AicomplaintWindow()
    {
        InitializeComponent();
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        Title = L("AiComplaint.Title");
        var title = this.FindControl<TextBlock>("TitleText");
        if (title != null) title.Text = L("AiComplaint.Title");

        var label = this.FindControl<TextBlock>("ComplaintLabel");
        if (label != null) label.Text = L("AiComplaint.Label");

        var input = this.FindControl<TextBox>("ComplaintTextBox");
        if (input != null) input.PlaceholderText = L("AiComplaint.Placeholder");

        var footer = this.FindControl<TextBlock>("FooterText");
        if (footer != null) footer.Text = L("AiComplaint.Footer");

        var copyBtn = this.FindControl<TextBlock>("CopyBtnText");
        if (copyBtn != null) copyBtn.Text = L("AiComplaint.Copy");

        var sendBtn = this.FindControl<TextBlock>("SendBtnText");
        if (sendBtn != null) sendBtn.Text = L("AiComplaint.Send");
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2)
                ToggleMaximize();
            else
                BeginMoveDrag(e);
        }
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object? sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void ToggleMaximize()
    {
        if (_isMaximized)
        {
            WindowState = WindowState.Normal;
            Position = _restorePosition;
            Width = _restoreSize.Width;
            Height = _restoreSize.Height;
            _isMaximized = false;
        }
        else
        {
            _restorePosition = Position;
            _restoreSize = new Size(Width, Height);
            WindowState = WindowState.Maximized;
            _isMaximized = true;
        }
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private async void Copy_Click(object? sender, RoutedEventArgs e)
    {
        var L = (Func<string, string>)LocalizationService.Get;
        var text = ComplaintTextBox?.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            CopyStatusText!.Text = L("AiComplaint.CopyEmpty");
            return;
        }

        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null)
            {
                await clipboard.SetTextAsync(FormatComplaint(text));
                CopyStatusText!.Text = L("AiComplaint.Copied");
            }
        }
        catch
        {
            CopyStatusText!.Text = L("AiComplaint.CopyError");
        }
    }

    private void Send_Click(object? sender, RoutedEventArgs e)
    {
        var L = (Func<string, string>)LocalizationService.Get;
        var text = ComplaintTextBox?.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            CopyStatusText!.Text = L("AiComplaint.SendEmpty");
            return;
        }

        try
        {
            var subject = Uri.EscapeDataString(L("AiComplaint.Title"));
            var body = Uri.EscapeDataString(FormatComplaint(text));
            var mailto = $"mailto:{TargetEmail}?subject={subject}&body={body}";

            Process.Start(new ProcessStartInfo
            {
                FileName = mailto,
                UseShellExecute = true
            });

            Close();
        }
        catch (Exception ex)
        {
            CopyStatusText!.Text = $"{L("AiComplaint.SendError")}{ex.Message}";
        }
    }

    private static string FormatComplaint(string text)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Complaint about AI Content ===");
        sb.AppendLine();
        sb.AppendLine(text);
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine("Sent from Insait Edit ImageCreator");
        return sb.ToString();
    }
}
