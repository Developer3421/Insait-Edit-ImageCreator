using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Insait_Edit_ImageCreator.Services;
using System;

namespace Insait_Edit_ImageCreator;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);
    }

    private void ApplyLocalization()
    {
        var L = (Func<string, string>)LocalizationService.Get;

        Title = L("Menu.AboutInsait");
        var title = this.FindControl<TextBlock>("TitleText");
        if (title != null) title.Text = L("Menu.AboutInsait");

        var closeText = this.FindControl<TextBlock>("CloseBtnText");
        if (closeText != null) closeText.Text = L("UserAgreement.Close");
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
