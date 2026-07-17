using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Insait_Edit_ImageCreator.Services;
using System;

namespace Insait_Edit_ImageCreator;

/// <summary>Window displaying the Insait Edit User Agreement / EULA.</summary>
public partial class UserAgreementWindow : Window
{
private const string DefaultEulaText = """
        INSAIT EDIT IMAGECREATOR — END USER LICENSE AGREEMENT (EULA)
        ════════════════════════════════════════════════

        Last updated: May 2026

        Please read this End User License Agreement ("Agreement") carefully before
        using Insait Edit ImageCreator ("the Software"). By installing or using the
        Software you agree to be bound by the terms below.

        1. LICENSE GRANT
        ─────────────────
        Subject to the terms of this Agreement, you are granted a limited,
        non-exclusive, non-transferable license to install and use the Software on
        devices you own or control, solely for your personal or internal business
        purposes.

        2. SOFTWARE DESCRIPTION
        ─────────────────────────
        Insait Edit ImageCreator is an AXAML-based icon generator with integrated
        GitHub Copilot CLI support for AI-assisted development workflows. The Software
        allows you to create, preview, and export icon assets using the AXAML markup
        language.

        3. RESTRICTIONS
        ─────────────────
        Insait Edit ImageCreator is non-commercial, free software. You may use it to
        create any projects free of charge, including commercial ones.

        You may not:
          • Create applications that copy or closely replicate the graphical style,
            visual design, or user interface appearance of Insait Edit ImageCreator.
          • Reverse-engineer, decompile, or disassemble the Software except to the
            extent permitted by applicable law.
          • Remove or alter any proprietary notices or labels on the Software.

        4. INTELLECTUAL PROPERTY
        ─────────────────────────
        All title, ownership rights, and intellectual property rights in and to the
        Software remain with the Insait Edit ImageCreator authors. The Software is
        protected by copyright laws and international treaty provisions.

        5. GITHUB COPILOT CLI
        ─────────────────────────
        The Software integrates with GitHub Copilot CLI. Use of GitHub Copilot CLI is
        subject to GitHub's separate terms and conditions. The authors of this Software
        are not responsible for GitHub Copilot CLI behavior or any issues arising from
        its use.

        6. THIRD-PARTY COMPONENTS
        ──────────────────────────
        The Software may include open-source components governed by their own
        licenses (e.g. AvaloniaUI — MIT License). Those components are provided
        under the terms of their respective licenses.

        7. DISCLAIMER OF WARRANTIES
        ───────────────────────────
        THE SOFTWARE IS PROVIDED "AS IS" WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
        IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
        FITNESS FOR A PARTICULAR PURPOSE, AND NON-INFRINGEMENT.

        8. LIMITATION OF LIABILITY
        ───────────────────────────
        IN NO EVENT SHALL THE AUTHORS BE LIABLE FOR ANY INDIRECT, INCIDENTAL,
        SPECIAL, OR CONSEQUENTIAL DAMAGES ARISING OUT OF OR RELATING TO THIS
        AGREEMENT OR THE USE OF THE SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
        OF SUCH DAMAGES.

        9. TERMINATION
        ─────────────────
        This license is effective until terminated. It will terminate automatically
        if you fail to comply with any term of this Agreement. Upon termination you
        must destroy all copies of the Software in your possession.

        10. GOVERNING LAW
        ─────────────────
        This Agreement shall be governed by and construed in accordance with
        applicable law, without regard to its conflict-of-law provisions.


        ════════════════════════════════════════════════
        Thank you for using Insait Edit ImageCreator!
        """;

    public UserAgreementWindow()
    {
        InitializeComponent();
        ApplyLocalization();
        LocalizationService.LanguageChanged += (_, _) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(ApplyLocalization);
    }

    private void ApplyLocalization()
    {
        var localize = (Func<string, string>)LocalizationService.Get;

        var title = this.FindControl<TextBlock>("TitleText");
        if (title != null) title.Text = localize("Tooltip.UserAgreement");
        Title = localize("Tooltip.UserAgreement");

        var footer = this.FindControl<TextBlock>("FooterText");
        if (footer != null) footer.Text = localize("UserAgreement.Footer");

        var closeText = this.FindControl<TextBlock>("CloseBtnText");
        if (closeText != null) closeText.Text = localize("UserAgreement.Close");

        var acceptText = this.FindControl<TextBlock>("AcceptBtnText");
        if (acceptText != null) acceptText.Text = localize("UserAgreement.Accept");

        var agreementBlock = this.FindControl<SelectableTextBlock>("AgreementText");
        if (agreementBlock != null)
        {
            var agreementText = localize("UserAgreement.Text");
            agreementBlock.Text = agreementText == "UserAgreement.Text"
                ? DefaultEulaText
                : agreementText;
        }
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void Accept_Click(object? sender, RoutedEventArgs e) => Close();
}

