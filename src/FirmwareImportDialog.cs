using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace TS4Launcher
{
    internal static class FirmwareImportDialog
    {
        public static string Choose(Window owner, string language)
        {
            Func<string, string> text = value => Localization.Text(language, value);
            var dialog = new Window {
                Owner = owner, Title = text("PS3 firmware required"), Icon = owner.Icon,
                Width = 560, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = new SolidColorBrush(Color.FromRgb(10, 14, 18)), Foreground = Brushes.White,
                FontFamily = owner.FontFamily, FontSize = 14
            };
            var panel = new StackPanel { Margin = new Thickness(24) };
            panel.Children.Add(new TextBlock { Text = text("PS3 firmware required"), FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14) });
            panel.Children.Add(new TextBlock { Text = text("Download PS3UPDAT.PUP from the official PlayStation page, then select it here. Only the audio module is extracted; no firmware is installed in Windows."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18) });
            string selected = null;
            foreach (var action in new[] { "Open the official PlayStation download page", "Select PS3UPDAT.PUP", "Cancel" }) {
                var button = new Button { Content = text(action), Style = (Style)owner.FindResource(typeof(Button)), MinHeight = 42, Margin = new Thickness(0, 0, 0, 10) };
                if (action == "Open the official PlayStation download page") button.Click += delegate {
                    try { Process.Start(new ProcessStartInfo(FirmwarePup.DownloadPage) { UseShellExecute = true }); }
                    catch (Exception error) { MessageBox.Show(dialog, text(error.Message), dialog.Title); }
                };
                else if (action == "Select PS3UPDAT.PUP") button.Click += delegate {
                    using (var picker = new Forms.OpenFileDialog { Title = text("Select PS3UPDAT.PUP"), Filter = "PS3UPDAT.PUP (*.PUP)|*.PUP", CheckFileExists = true, Multiselect = false }) {
                        if (picker.ShowDialog() == Forms.DialogResult.OK) { selected = picker.FileName; dialog.DialogResult = true; }
                    }
                };
                else button.Click += delegate { dialog.DialogResult = false; };
                panel.Children.Add(button);
            }
            dialog.Content = panel;
            return dialog.ShowDialog() == true ? selected : null;
        }
    }
}
