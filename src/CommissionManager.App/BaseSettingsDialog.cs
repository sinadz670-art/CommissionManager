using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using CommissionManager.Application;

namespace CommissionManager.App;

public partial class MainWindow
{
    private bool UnlockBaseSettings()
    {
        var dialog = new Window
        {
            Owner = this, Title = "Unlock Base Settings", FlowDirection = FlowDirection.LeftToRight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.Height, Width = 380, ShowInTaskbar = false,
            FontFamily = FontFamily
        };
        dialog.SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var content = new StackPanel { Margin = new Thickness(20) };
        content.Children.Add(Text("Base Settings password", 16, true));
        var password = new PasswordBox { Margin = new Thickness(0, 10, 0, 8), MinHeight = 36, Padding = new Thickness(8) };
        AutomationProperties.SetName(password, "Base Settings password");
        content.Children.Add(password);
        var error = Text("", 13);
        error.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCriticalBrush");
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Assertive);
        content.Children.Add(error);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var submit = new Wpf.Ui.Controls.Button { Content = "Unlock", IsDefault = true, Appearance = Wpf.Ui.Controls.ControlAppearance.Primary, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Wpf.Ui.Controls.Button { Content = "Cancel", IsCancel = true };
        void Submit()
        {
            var result = baseSettingsAccess.Check(password.Password);
            password.Clear();
            if (result == BaseSettingsAccessResult.Allowed) dialog.DialogResult = true;
            else
            {
                error.Text = result == BaseSettingsAccessResult.IncorrectPassword
                    ? "The password is incorrect."
                    : "The password configuration file is missing or invalid.";
                password.Focus();
            }
        }
        submit.Click += (_, _) => Submit();
        dialog.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            if (e.Key == Key.Enter) Submit();
            else dialog.DialogResult = false;
        };
        buttons.Children.Add(submit);
        buttons.Children.Add(cancel);
        content.Children.Add(buttons);
        dialog.Content = content;
        dialog.Loaded += (_, _) => password.Focus();
        return dialog.ShowDialog() == true;
    }
}
