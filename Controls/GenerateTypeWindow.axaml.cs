using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Insait_Edit_ImageCreator.Services;

namespace Insait_Edit_ImageCreator.Controls;

/// <summary>
/// Dialog window for choosing which type to generate (class, struct, interface, enum, record).
/// </summary>
public partial class GenerateTypeWindow : Window
{
    private readonly string _typeName;

    private static string L(string key) => LocalizationService.Get(key);

    public event EventHandler<string>? TypeGenerated;

    public GenerateTypeWindow() : this("MyType") { }

    public GenerateTypeWindow(string typeName)
    {
        _typeName = typeName;
        AvaloniaXamlLoader.Load(this);

        Title = L("GenType.Title");
        this.FindControl<TextBlock>("TitleText")!.Text = $"{L("GenType.Title")} — {typeName}";
        this.FindControl<TextBlock>("PromptText")!.Text = L("GenType.Prompt");
        this.FindControl<TextBlock>("LblClass")!.Text = $"{L("GenType.Class")}  {typeName}";
        this.FindControl<TextBlock>("LblStruct")!.Text = $"{L("GenType.Struct")}  {typeName}";
        this.FindControl<TextBlock>("LblInterface")!.Text = $"{L("GenType.Interface")}  I{typeName}";
        this.FindControl<TextBlock>("LblEnum")!.Text = $"{L("GenType.Enum")}  {typeName}";
        this.FindControl<TextBlock>("LblRecord")!.Text = $"{L("GenType.Record")}  {typeName}";
        this.FindControl<TextBlock>("FooterText")!.Text = L("GenType.Footer");

        this.FindControl<Button>("CloseBtn")!.Click     += (_, _) => Close();
        this.FindControl<Button>("BtnClass")!.Click     += OnTypeClicked;
        this.FindControl<Button>("BtnStruct")!.Click    += OnTypeClicked;
        this.FindControl<Button>("BtnInterface")!.Click += OnTypeClicked;
        this.FindControl<Button>("BtnEnum")!.Click      += OnTypeClicked;
        this.FindControl<Button>("BtnRecord")!.Click    += OnTypeClicked;
    }

    private void OnTypeClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string kind) return;

        var code = kind switch
        {
            "class"     => $"\n\npublic class {_typeName}\n{{\n    \n}}\n",
            "struct"    => $"\n\npublic struct {_typeName}\n{{\n    \n}}\n",
            "interface" => $"\n\npublic interface I{_typeName}\n{{\n    \n}}\n",
            "enum"      => $"\n\npublic enum {_typeName}\n{{\n    \n}}\n",
            "record"    => $"\n\npublic record {_typeName};\n",
            _           => $"\n\npublic class {_typeName}\n{{\n    \n}}\n",
        };

        TypeGenerated?.Invoke(this, code);
        Close();
    }
}
