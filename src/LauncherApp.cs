using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace TS4Launcher
{
    public sealed class LauncherApp
    {
        private readonly Window window;
        private readonly LauncherCore core;
        private readonly BitmapSource[] artwork;
        private readonly DispatcherTimer artworkTimer;
        private static readonly TimeSpan artworkFadeDuration = TimeSpan.FromMilliseconds(450);
        private int artworkIndex;
        private Release available;
        private bool busy;
        private bool playing;
        private bool closed;
        private Process runningGame;
        private DiscordPresence discordPresence;
        private bool closeAfterGame;
        private readonly Dictionary<string, string> labels = new Dictionary<string, string>();
        private string T(string text) { return Localization.Text(core.Config.Language, text); }

        private T Element<T>(string name) where T : FrameworkElement { return (T)window.FindName(name); }
        private void Label(string name, string text) { labels[name] = text; Element<TextBlock>(name).Text = T(text); }
        private void On(string name, RoutedEventHandler action) { Element<Button>(name).Click += action; }

        private LauncherApp(LauncherCore value)
        {
            core = value;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                window = (Window)XamlReader.Load(stream);
            Element<TextBox>("PlayerNameInput").Text = core.Config.PlayerName ?? "player 1";
            Element<TextBox>("PlayerTwoNameInput").Text = core.Config.PlayerTwoName ?? "player 2";
            Element<TextBox>("PlayerThreeNameInput").Text = core.Config.PlayerThreeName ?? "player 3";
            Element<TextBox>("PlayerFourNameInput").Text = core.Config.PlayerFourName ?? "player 4";
            Element<CheckBox>("AutoCheckBox").IsChecked = core.Config.AutoCheck;
            artwork = new[] {
                "courtyard.png", "artwork-2.png", "artwork-3.png", "artwork-weapons.png",
                "artwork-4.png", "artwork-5.png", "artwork-6.png", "artwork-7.png"
            }.Select(LoadBitmap).ToArray();
            Element<Image>("CourtyardImage").Source = artwork[0];
            artworkTimer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher);
            artworkTimer.Interval = TimeSpan.FromSeconds(3);
            artworkTimer.Tick += delegate { AdvanceArtwork(); };
            window.Loaded += delegate {
                StartArtworkMotion(Element<Image>("CourtyardImage"), artworkIndex);
                artworkTimer.Start();
            };
            Element<Grid>("BodyGrid").SizeChanged += delegate { FitArtwork(); };
            SetImage("TitleIcon", "icon.png");
            SetImage("ProfileIcon", "icon.png");
            SetImage("LogoImage", "logo.png");
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("launcher.ico"))
                window.Icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Element<Grid>("TitleBar").MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ClickCount == 2) window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                else window.DragMove();
            };
            On("CloseButton", delegate { window.Close(); });
            On("MinimizeButton", delegate { window.WindowState = WindowState.Minimized; });
            On("PlayTab", delegate { Page("Play"); });
            On("SettingsTab", delegate { Page("Settings"); });
            On("ImportButton", async delegate { await ChooseDemo(); });
            On("ChooseDemoButton", async delegate { await ChooseDemo(); });
            On("PlayButton", async delegate { await Play(); });
            On("VerifyButton", async delegate {
                await Run(delegate {
                    core.VerifyRuntime();
                    core.VerifyDemo(true, Status);
                }, "Build, demo, firmware and melee animations verified.");
            });
            On("UpdateButton", async delegate { await Update(); });
            On("NotesButton", delegate {
                MessageBox.Show(window, Localization.Notes(core.Config.Language, available ?? core.Installed()),
                    T("What's new"), MessageBoxButton.OK, MessageBoxImage.Information);
            });
            On("GameFolderButton", delegate { OpenFolder(core.Config.DemoFolder); });
            On("ConfigFolderButton", delegate { OpenFolder(core.State); });
            On("SaveSettingsButton", delegate { SaveSettings(); });
            On("ShortcutButton", delegate { Shortcut(); });
            var discord = Element<CheckBox>("DiscordPresenceCheck");
            discord.IsChecked = core.Config.DiscordRichPresence;
            RoutedEventHandler changeDiscord = delegate {
                try { core.Config.DiscordRichPresence = discord.IsChecked == true; core.Save(); RefreshDiscord(); }
                catch (Exception error) { ShowError(error); }
            };
            discord.Checked += changeDiscord;
            discord.Unchecked += changeDiscord;
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (playing && discordPresence != null) { e.Cancel = true; closeAfterGame = true; window.WindowState = WindowState.Minimized; }
            };
            window.Closed += delegate { closed = true; artworkTimer.Stop(); };
            window.ContentRendered += async delegate {
                if (core.Config.AutoCheck) await CheckOnOpen();
            };
            var languages = Element<ComboBox>("LanguageSelector");
            languages.ItemsSource = Localization.Names;
            core.Config.Language = Localization.Normalize(core.Config.Language);
            languages.SelectedIndex = Array.IndexOf(Localization.Codes, core.Config.Language);
            languages.SelectionChanged += delegate {
                if (languages.SelectedIndex < 0) return;
                var previous = core.Config.Language;
                core.Config.Language = Localization.Codes[languages.SelectedIndex];
                try { core.Save(); ApplyLanguage(); }
                catch (Exception error) {
                    core.Config.Language = previous;
                    languages.SelectedIndex = Array.IndexOf(Localization.Codes, previous);
                    ShowError(error);
                }
            };
            ApplyLanguage();
            RefreshDiscord();
            Page("Play");
            Refresh();
        }

        private void TranslateTree(DependencyObject parent)
        {
            var element = parent as FrameworkElement;
            if (element != null && element.Tag is string) {
                var text = T((string)element.Tag);
                var block = element as TextBlock;
                var content = element as ContentControl;
                if (block != null) block.Text = text;
                else if (content != null) content.Content = text;
            }
            foreach (var child in LogicalTreeHelper.GetChildren(parent)) {
                var node = child as DependencyObject;
                if (node != null) TranslateTree(node);
            }
        }

        private void ApplyLanguage()
        {
            window.Language = XmlLanguage.GetLanguage(core.Config.Language);
            TranslateTree(window);
            foreach (var label in labels.ToArray()) Label(label.Key, label.Value);
            Element<Button>("PlayButton").Content = T(playing ? "RUNNING" : "PLAY");
            SetUpdateButton();
        }

        internal static void VerifyLanguageUI(LauncherCore core)
        {
            var app = new LauncherApp(core);
            try {
                foreach (var code in Localization.Codes) {
                    app.Element<ComboBox>("LanguageSelector").SelectedIndex = Array.IndexOf(Localization.Codes, code);
                    if (app.Element<Button>("PlayButton").Content.ToString() != Localization.Text(code, "PLAY"))
                        throw new Exception("Play button did not change language immediately.");
                    if (app.Element<TextBlock>("SloganText").Text != "TIME TO SPLIT")
                        throw new Exception("TIME TO SPLIT slogan must remain unchanged in every language.");
                    if (app.Element<Button>("NotesButton").Content.ToString() != Localization.Text(code, "What's new in this version  ›"))
                        throw new Exception("Release notes button did not change language.");
                    if (new LauncherCore(core.Root).Config.Language != code)
                        throw new Exception("Language selector did not save the choice.");
                    app.Label("OperationStatus", "Installed build verified.");
                    if (app.Element<TextBlock>("OperationStatus").Text != Localization.Text(code, "Installed build verified."))
                        throw new Exception("Operation status did not change language.");
                }
                app.Element<CheckBox>("DiscordPresenceCheck").IsChecked = true;
                if (!new LauncherCore(core.Root).Config.DiscordRichPresence) throw new Exception("Discord opt-in was not saved.");
                app.Element<CheckBox>("DiscordPresenceCheck").IsChecked = false;
                if (new LauncherCore(core.Root).Config.DiscordRichPresence) throw new Exception("Discord opt-out was not saved.");
            } finally { app.window.Close(); }
        }

        internal static void VerifySettingsUI(LauncherCore core)
        {
            string originalLanguage = core.Config.Language;
            string originalName = core.Config.PlayerName;
            string originalTwoName = core.Config.PlayerTwoName;
            bool originalAuto = core.Config.AutoCheck, originalDiscord = core.Config.DiscordRichPresence;
            var app = new LauncherApp(core);
            try {
                app.Page("Settings");
                if (app.window.FindName("FeedInput") != null)
                    throw new Exception("The update channel field is still visible in Settings.");
                app.Element<TextBox>("PlayerNameInput").Text = "  José  ";
                app.Element<TextBox>("PlayerTwoNameInput").Text = "  André  ";
                app.Element<CheckBox>("AutoCheckBox").IsChecked = false;
                app.Refresh();
                if (app.Element<TextBox>("PlayerNameInput").Text != "  José  " ||
                    app.Element<TextBox>("PlayerTwoNameInput").Text != "  André  " ||
                    app.Element<CheckBox>("AutoCheckBox").IsChecked != false)
                    throw new Exception("A launcher refresh discarded the settings before Save could persist them.");
                app.Element<CheckBox>("DiscordPresenceCheck").IsChecked = true;
                app.Element<ComboBox>("LanguageSelector").SelectedIndex = Array.IndexOf(Localization.Codes, "fr");
                app.Refresh();
                app.Element<Button>("SaveSettingsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var saved = new LauncherCore(core.Root);
                if (saved.Config.AutoCheck ||
                    saved.Config.Language != "fr" || !saved.Config.DiscordRichPresence ||
                    saved.Config.PlayerName != "José" || saved.Config.PlayerTwoName != "André")
                    throw new Exception("Save Settings did not persist all visible preferences.");
                if (app.Element<TextBlock>("SettingsStatus").Text != Localization.Text("fr", "Settings saved."))
                    throw new Exception("Save Settings did not confirm success in the selected language.");
                var reopened = new LauncherApp(saved);
                try {
                    if (reopened.Element<TextBox>("PlayerNameInput").Text != "José" ||
                        reopened.Element<TextBox>("PlayerTwoNameInput").Text != "André" ||
                        reopened.Element<CheckBox>("AutoCheckBox").IsChecked != false ||
                        reopened.Element<CheckBox>("DiscordPresenceCheck").IsChecked != true)
                        throw new Exception("Preferences did not reload when reopening the launcher.");
                } finally { reopened.window.Close(); }
                app.playing = true;
                app.Refresh();
                if (!app.Element<Button>("SaveSettingsButton").IsEnabled) throw new Exception("Save Settings is disabled during gameplay.");
                app.Element<CheckBox>("AutoCheckBox").IsChecked = true;
                app.Element<Button>("SaveSettingsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (!new LauncherCore(core.Root).Config.AutoCheck) throw new Exception("Settings were not saved during gameplay.");
                app.playing = false;
                app.Element<TextBox>("PlayerNameInput").Text = "Draft Name";
                app.busy = true; app.Refresh();
                if (app.Element<Button>("SaveSettingsButton").IsEnabled) throw new Exception("Save was allowed during an update operation.");
                app.busy = false; app.Refresh();
                if (app.Element<TextBox>("PlayerNameInput").Text != "Draft Name") throw new Exception("Background operation discarded draft settings.");
            } finally {
                app.playing = false; app.window.Close();
                core.SavePreferences(originalAuto, originalLanguage, originalDiscord, originalName, originalTwoName);
            }
        }

        private void SetImage(string control, string resource)
        {
            Element<Image>(control).Source = LoadBitmap(resource);
        }

        private static BitmapSource LoadBitmap(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }

        private void StartArtworkMotion(Image image, int index)
        {
            var zoom = new ScaleTransform();
            var pan = new TranslateTransform();
            var motion = new TransformGroup();
            motion.Children.Add(zoom);
            motion.Children.Add(pan);
            image.RenderTransform = motion;

            var duration = artworkTimer.Interval + artworkFadeDuration;
            var scale = new DoubleAnimation(1.02, 1.05, duration);
            var direction = index % 2 == 0 ? 1 : -1;
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
            pan.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-3 * direction, 3 * direction, duration));
        }

        private void AdvanceArtwork()
        {
            var current = Element<Image>("CourtyardImage");
            var incoming = Element<Image>("NextArtworkImage");
            var transition = Element<Border>("ArtworkTransition");
            artworkIndex = (artworkIndex + 1) % artwork.Length;
            var next = artwork[artworkIndex];
            incoming.Source = next;
            StartArtworkMotion(incoming, artworkIndex);
            var fade = new DoubleAnimation(0, 1, artworkFadeDuration);
            fade.Completed += delegate {
                current.Source = next;
                current.RenderTransform = incoming.RenderTransform;
                incoming.RenderTransform = Transform.Identity;
                transition.BeginAnimation(UIElement.OpacityProperty, null);
                incoming.Source = null;
            };
            transition.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void DiscordStatus(string message)
        {
            if (!closed) window.Dispatcher.BeginInvoke(new Action(delegate { if (!closed) Label("DiscordStatus", message); }));
        }
        private void RefreshDiscord()
        {
            if (discordPresence != null) { discordPresence.Dispose(); discordPresence = null; }
            if (!core.Config.DiscordRichPresence) { Label("DiscordStatus", "Discord Rich Presence is disabled."); return; }
            if (playing && runningGame != null) {
                discordPresence = DiscordPresence.ForGame(core, runningGame.Id, DiscordStatus);
                return;
            }
            try { Label("DiscordStatus", DiscordPresence.ReadApplication(core).IsConfigured
                ? "Discord activity will appear while the game is running." : "Discord application setup is pending."); }
            catch { Label("DiscordStatus", "Discord application setup is pending."); }
        }

        private void FitArtwork()
        {
            var body = Element<Grid>("BodyGrid");
            var bitmap = artwork[0];
            if (body.ActualHeight <= 0 || body.ActualWidth <= 0) return;
            // Fit the complete portrait to the available height; reserve room for the controls.
            var width = Math.Min(body.ActualHeight * bitmap.PixelWidth / bitmap.PixelHeight,
                Math.Max(0, body.ActualWidth - 564));
            body.ColumnDefinitions[0].Width = new GridLength(width);
        }

        private void Page(string page)
        {
            foreach (var name in new[] { "Play", "Settings" }) {
                Element<FrameworkElement>(name + "Page").Visibility = name == page ? Visibility.Visible : Visibility.Collapsed;
                Element<Button>(name + "Tab").BorderBrush = name == page ? Brushes.DarkOrange : Brushes.Transparent;
            }
        }

        private void Status(string text)
        {
            if (closed) return;
            window.Dispatcher.BeginInvoke(new Action(delegate { Label("OperationStatus", text); }));
        }

        private void Refresh()
        {
            var installed = core.Installed();
            DateTime built;
            var version = installed == null ? "" : installed.Version;
            var displayVersion = DateTime.TryParseExact(version.Split('-')[0], "yyyy.MM.dd.HHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out built)
                ? built.ToString("yyyy.MM.dd HH:mm") : version;
            Label("InstalledText", installed == null ? "No test build installed." : "Installed  " + displayVersion);
            Element<TextBlock>("InstalledText").ToolTip = version;
            Label("GameStatus", core.HasDemo ? "Your demo is linked. Original files stay in your game folder." :
                "Import your extracted TimeSplitters 4 demo to play.");
            Label("DemoPathText", core.HasDemo ? core.Config.DemoFolder : "No demo imported.");
            Element<Button>("PlayButton").Content = T(playing ? "RUNNING" : "PLAY");
            foreach (var name in new[] { "PlayButton", "ImportButton", "VerifyButton", "UpdateButton",
                                        "ChooseDemoButton" })
                Element<Button>(name).IsEnabled = !busy && !playing;
            Element<ProgressBar>("BusyBar").Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            Element<CheckBox>("DiscordPresenceCheck").IsEnabled = !busy;
            Element<ComboBox>("LanguageSelector").IsEnabled = !busy;
            Element<Button>("SaveSettingsButton").IsEnabled = !busy;
            string previousStatus;
            if (busy) Label("SettingsStatus", "An operation is in progress. Settings can be saved when it finishes.");
            else if (labels.TryGetValue("SettingsStatus", out previousStatus) &&
                previousStatus == "An operation is in progress. Settings can be saved when it finishes.") Label("SettingsStatus", "");
        }

        private void SaveSettings()
        {
            if (busy) {
                Label("SettingsStatus", "An operation is in progress. Settings can be saved when it finishes.");
                Element<TextBlock>("SettingsStatus").BringIntoView();
                return;
            }
            try {
                bool previousDiscord = core.Config.DiscordRichPresence;
                int language = Element<ComboBox>("LanguageSelector").SelectedIndex;
                core.SavePreferences(Element<CheckBox>("AutoCheckBox").IsChecked == true,
                    language < 0 ? core.Config.Language : Localization.Codes[language],
                    Element<CheckBox>("DiscordPresenceCheck").IsChecked == true,
                    Element<TextBox>("PlayerNameInput").Text, Element<TextBox>("PlayerTwoNameInput").Text,
                    Element<TextBox>("PlayerThreeNameInput").Text, Element<TextBox>("PlayerFourNameInput").Text);
                Element<TextBox>("PlayerNameInput").Text = core.Config.PlayerName;
                Element<TextBox>("PlayerTwoNameInput").Text = core.Config.PlayerTwoName;
                Element<TextBox>("PlayerThreeNameInput").Text = core.Config.PlayerThreeName;
                Element<TextBox>("PlayerFourNameInput").Text = core.Config.PlayerFourName;
                if (previousDiscord != core.Config.DiscordRichPresence) RefreshDiscord();
                ApplyLanguage();
                UpdateLabel();
                Refresh();
                Label("SettingsStatus", "Settings saved.");
                Element<TextBlock>("SettingsStatus").BringIntoView();
            } catch (Exception error) {
                Label("SettingsStatus", error.Message);
                Element<TextBlock>("SettingsStatus").BringIntoView();
                ShowError(error);
            }
        }

        private async Task<bool> Run(Action action, string complete)
        {
            if (busy || playing) return false;
            busy = true;
            Refresh();
            bool success = false;
            try {
                await Task.Run(action);
                Label("OperationStatus", complete);
                success = true;
            } catch (Exception error) { ShowError(error); }
            finally { busy = false; if (!closed) Refresh(); }
            return success;
        }

        private void ShowError(Exception error)
        {
            if (closed) return;
            Label("OperationStatus", error.Message);
            MessageBox.Show(window, T(error.Message), "TimeSplitters 4", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private string ChooseFolder(string title)
        {
            using (var dialog = new Forms.FolderBrowserDialog {
                Description = T(title), ShowNewFolderButton = false,
                SelectedPath = core.Config.DemoFolder
            })
                return dialog.ShowDialog() == Forms.DialogResult.OK ? dialog.SelectedPath : null;
        }

        private async Task ChooseDemo()
        {
            var folder = ChooseFolder("Choose your original TimeSplitters 4 demo folder (TEST01236).");
            if (folder == null) return;
            if (await Run(delegate { core.ImportDemo(folder, "", Status); }, "Your demo is verified and linked.")) {
                Page("Play");
                if (!core.HasFirmware) {
                    var audio = FirmwareImportDialog.Choose(window, core.Config.Language);
                    if (audio != null) await Run(delegate { core.ImportFirmware(audio, Status); }, "Audio firmware verified.");
                }
            }
        }

        private async Task CheckOnOpen()
        {
            if (busy || playing) return;
            busy = true;
            Refresh();
            Label("UpdateStatus", "Checking for updates…");
            string stagedLauncher = null;
            try {
                await Task.Run(delegate {
                    stagedLauncher = ApplyAvailableUpdate(true);
                });
                if (!closed && stagedLauncher != null) {
                    LauncherUpdate.Restart(stagedLauncher, available);
                    window.Close();
                    return;
                }
            } catch (Exception error) {
                Label("OperationStatus", error.Message);
            } finally { busy = false; if (!closed) Refresh(); }
            UpdateLabel();
        }

        private string ApplyAvailableUpdate(bool automatic)
        {
            available = core.ReadChannel();
            bool updateRuntime = (!automatic || available.GitHubAssets != null ||
                !core.Feed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) && !core.SameBuild(available, core.Installed());
            bool updateLauncher = LauncherUpdate.Needed(available);
            if (available.GitHubBundle != null && (updateRuntime || updateLauncher)) Status("Downloading update…");
            using (var archive = updateRuntime || updateLauncher ? core.OpenUpdateBundle(available) : null)
            {
                if (updateRuntime) core.Install(available, Status, archive);
                if (!automatic) core.VerifyRuntime();
                return updateLauncher ? LauncherUpdate.Stage(core, available, archive) : null;
            }
        }

        private void UpdateLabel()
        {
            if (available == null) Label("UpdateStatus", "Updates not checked yet.");
            else if (core.SameBuild(available, core.Installed())) Label("UpdateStatus", "Up to date.");
            else Label("UpdateStatus", "Available  " + available.Version);
            SetUpdateButton();
        }

        private void SetUpdateButton()
        {
            Element<Button>("UpdateButton").Content = T(available != null && !core.SameBuild(available, core.Installed())
                ? "INSTALL UPDATE" : "CHECK FOR UPDATES");
        }

        private async Task Update()
        {
            string stagedLauncher = null;
            Label("UpdateStatus", "Checking for updates…");
            if (await Run(delegate {
                stagedLauncher = ApplyAvailableUpdate(false);
            }, "Installed build verified.") && stagedLauncher != null && !closed) {
                try {
                    LauncherUpdate.Restart(stagedLauncher, available);
                    window.Close();
                    return;
                } catch (Exception error) { ShowError(error); }
            }
            UpdateLabel();
        }

        private async Task Play()
        {
            if (!core.HasDemo) { await ChooseDemo(); return; }
            if (!core.HasFirmware) {
                var audio = FirmwareImportDialog.Choose(window, core.Config.Language);
                if (audio == null || !await Run(delegate { core.ImportFirmware(audio, Status); }, "Audio firmware verified.")) return;
            }
            Process process = null;
            if (!await Run(delegate {
                // A locally published test build is picked up on every Play.
                if (!core.Feed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && File.Exists(core.Feed)) {
                    var release = core.ReadChannel();
                    if (!core.SameBuild(release, core.Installed())) core.Install(release, Status);
                }
                process = core.StartGame(false);
            }, "The game is starting…")) return;
            playing = true;
            runningGame = process;
            RefreshDiscord();
            Refresh();
            try {
                await Task.Run(delegate { process.WaitForExit(); });
                if (!closed) {
                    Label("OperationStatus", process.ExitCode == 0 ? "Game closed. Your logs are available in Settings." :
                        "The protected game process ended. Open Controls and Logs in Settings for details.");
                }
            } finally {
                playing = false;
                runningGame = null;
                RefreshDiscord();
                process.Dispose();
                if (!closed) Refresh();
                if (closeAfterGame && !closed) window.Close();
            }
        }

        private void OpenFolder(string path)
        {
            try {
                if (String.IsNullOrWhiteSpace(path)) { Page("Settings"); return; }
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(path), UseShellExecute = true });
            } catch (Exception error) { ShowError(error); }
        }

        private void Shortcut()
        {
            try {
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(Path.Combine(desktop, "TimeSplitters 4.lnk"));
                shortcut.TargetPath = Assembly.GetExecutingAssembly().Location;
                shortcut.WorkingDirectory = core.Root;
                shortcut.IconLocation = Assembly.GetExecutingAssembly().Location + ",0";
                shortcut.Save();
                Label("OperationStatus", "Desktop shortcut created.");
            } catch (Exception error) { ShowError(error); }
        }

        [STAThread]
        public static int Main(string[] arguments)
        {
            try {
                if (arguments.Length > 0 && arguments[0] == "--apply-launcher-update")
                    return LauncherUpdate.Apply(arguments);
                var core = new LauncherCore(AppDomain.CurrentDomain.BaseDirectory);
                if (arguments.Length > 0) return Commands.Run(core, arguments);
#if DIRECT_GAME
                return Commands.PlayDirect(core, false);
#else
                bool first;
                using (var mutex = new Mutex(true, "Local\\TS4DemoLauncher-" + Assembly.GetExecutingAssembly().Location.GetHashCode(), out first)) {
                    if (!first) return 0;
                    System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                    var application = new Application();
                    var launcher = new LauncherApp(core);
                    return application.Run(launcher.window);
                }
#endif
            } catch (Exception error) {
                if (arguments.Length > 0) {
                    string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local");
                    Directory.CreateDirectory(local);
                    File.WriteAllText(Path.Combine(local, "last-error.txt"), error.ToString());
                } else {
                    string language = null;
                    try { language = new LauncherCore(AppDomain.CurrentDomain.BaseDirectory).Config.Language; } catch { }
                    MessageBox.Show(Localization.Text(language, error.Message), "TimeSplitters 4 Launcher");
                }
                return 1;
            }
        }
    }

    public static class Commands
    {
        public static int PlayDirect(LauncherCore core, bool isolated)
        {
            if (!core.HasDemo) throw new InvalidDataException("Import your own demo using TimeSplitters4-Launcher.exe before starting the game directly.");
            if (!core.Feed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && File.Exists(core.Feed)) {
                var release = core.ReadChannel();
                if (!core.SameBuild(release, core.Installed())) core.Install(release, delegate { });
            }
            using (var game = core.StartGame(isolated))
            using (var presence = isolated ? null : DiscordPresence.ForGame(core, game.Id, delegate { })) {
                game.WaitForExit(); return game.ExitCode;
            }
        }

        public static int Run(LauncherCore core, string[] arguments)
        {
            if (arguments[0] == "--import-firmware") { core.ImportFirmware(arguments[1]); return 0; }
            if (arguments[0] == "--test-direct") return PlayDirect(core, true);
            if (arguments[0] == "--import") {
                core.ImportDemo(arguments[1], arguments.Length > 2 ? arguments[2] : "", delegate { });
                if (arguments.Length > 3) core.ImportFirmware(arguments[3]);
                    return 0;
            }
            if (arguments[0] == "--install") { core.Install(core.ReadChannel(), delegate { }); return 0; }
            if (arguments[0] == "--verify-runtime") { core.VerifyRuntime(); return 0; }
            if (arguments[0] == "--verify") { core.VerifyRuntime(); core.VerifyDemo(true, delegate { }); return 0; }
            if (arguments[0] == "--test-game") {
                using (var game = core.StartGame(true)) { game.WaitForExit(); return game.ExitCode; }
            }
            if (arguments[0] == "--self-test") return SelfTest.Run(core);
            throw new InvalidDataException("Unknown launcher command.");
        }
    }
}
