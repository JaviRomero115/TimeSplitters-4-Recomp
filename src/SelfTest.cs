using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;

namespace TS4Launcher
{
    public static class SelfTest
    {
        private static void ExpectFailure(Action action, string message)
        {
            bool failed = false;
            try { action(); } catch (Exception) { failed = true; }
            if (!failed) throw new Exception("Self-test failed: " + message);
        }

        public static int Run(LauncherCore source)
        {
            var root = Path.Combine(source.Root, "local", "self-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(root);
            try {
                Localization.ValidateCatalog();
                var xaml = new XmlDocument();
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml")) xaml.Load(stream);
                foreach (XmlNode node in xaml.SelectNodes("//*[@Tag]")) {
                    var key = node.Attributes["Tag"].Value;
                    if (key == "TIMESPLITTERS 4" || key.StartsWith("TS4 DEMO RECOMP") || key == "—" || key == "✕") continue;
                    if (!Localization.HasTranslation(key)) throw new Exception("Missing UI translation: " + key);
                }
                File.Copy(Path.Combine(source.Root, "requirements.json"), Path.Combine(root, "requirements.json"));
                var core = new LauncherCore(root);
                var previousCulture = CultureInfo.CurrentUICulture;
                try {
                    CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
                    if (core.Config.Language != "en" || Localization.Normalize("") != "en")
                        throw new Exception("Fresh launcher did not default to English.");
                } finally {
                    CultureInfo.CurrentUICulture = previousCulture;
                }
                FirmwarePupTests.Run(core);
                DiscordPresenceTests.Run(core);
                DemoExecutableTests.Run(Path.Combine(core.State, "self"));
                var notes = new Release { Notes = "Legacy release", NotesLocalized = Localization.Codes.ToDictionary(c => c, c => "Notes in " + c) };
                foreach (var code in Localization.Codes) {
                    core.Config.Language = code;
                    core.Save();
                    var restored = new LauncherCore(root);
                    if (restored.Config.Language != code) throw new Exception("Language was not saved.");
                    if (Localization.Notes(code, notes) != "Notes in " + code) throw new Exception("Wrong release notes language.");
                    if (code != "en" && Localization.Text(code, "PLAY") == "PLAY") throw new Exception("Untranslated Play button.");
                    if (Localization.Normalize(code + "-XX") != code) throw new Exception("Regional language detection failed.");
                    if (Localization.Text(code, "Verifying file.pak…") != Localization.Text(code, "Verifying ") + "file.pak…")
                        throw new Exception("File progress translation failed.");
                }
                core.WriteJson(Path.Combine(root, "translated-notes.json"), notes);
                if (Localization.Notes("fr", core.ReadJson<Release>(Path.Combine(root, "translated-notes.json"))) != "Notes in fr")
                    throw new Exception("Localized notes did not survive manifest serialization.");
                LauncherApp.VerifyLanguageUI(core);
                LauncherApp.VerifySettingsUI(core);
                SettingsTests.Run(core);
                if (core.TryPrepareAudio("")) throw new Exception("Audio setup ran without importing a demo.");
                if (source.HasDemo && source.HasFirmware) {
                    core.Config.ElfPath = source.Config.ElfPath;
                    core.Config.DataRoot = source.Config.DataRoot;
                    core.Config.FirmwareRoot = "";
                    using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("local-audio-firmware")) {
                        bool prepared = core.TryPrepareAudio("");
                        if (prepared != (resource != null)) throw new Exception("Incorrect automatic audio setup result.");
                    }
                    core.ImportFirmware(source.Config.FirmwareRoot);
                    var audio = Path.Combine(core.Config.FirmwareRoot, core.Requirements.firmware.path);
                    if (!audio.StartsWith(core.State, StringComparison.OrdinalIgnoreCase) ||
                        LauncherCore.Hash(audio) != core.Requirements.firmware.sha256)
                        throw new Exception("Audio was not copied and verified in private player data.");
                    core.Config.ElfPath = "";
                    core.Config.DataRoot = "";
                    core.Save();
                }
                var payload = Path.Combine(root, "local", "payload");
                Directory.CreateDirectory(payload);
                var names = new[] { "MyGameRecomp.exe", "libc++.dll", "libunwind.dll", "Start-TS4.ps1" };
                foreach (var name in names) File.WriteAllText(Path.Combine(payload, name), "Fixture for update validation " + name);
                var release = new Release {
                    Schema = 1, Version = "2026.11.19.test", Notes = "Test fixture",
                    Files = names.Select(name => new ReleaseFile {
                        Name = name, Path = "payload/" + name,
                        Size = new FileInfo(Path.Combine(payload, name)).Length,
                        Sha256 = LauncherCore.Hash(Path.Combine(payload, name))
                    }).ToArray()
                };
                core.WriteJson(core.Feed, release);
                core.Install(core.ReadChannel(), delegate { });
                core.VerifyRuntime();
                var oldExecutable = Path.Combine(payload, names[0]);
                var newExecutable = Path.Combine(payload, LauncherCore.GameExecutableName);
                File.Move(oldExecutable, newExecutable);
                release.Version = "2026.11.19.renamed";
                release.Files[0].Name = LauncherCore.GameExecutableName;
                release.Files[0].Path = "payload/" + LauncherCore.GameExecutableName;
                core.WriteJson(core.Feed, release);
                core.Install(core.ReadChannel(), delegate { });
                core.VerifyRuntime();
                var previous = core.Config.InstalledFolder;
                if (!core.SameBuild(core.Installed(), release)) throw new Exception("Installed manifest mismatch.");
                release.Files[0].Sha256 = new String('0', 64);
                ExpectFailure(delegate { core.Install(release, delegate { }); }, "damaged download was accepted");
                if (core.Config.InstalledFolder != previous) throw new Exception("An incomplete update replaced the active build.");
                core.VerifyRuntime();
                release.Files[0].Name = "../" + LauncherCore.GameExecutableName;
                ExpectFailure(delegate { core.Install(release, delegate { }); }, "path traversal was accepted");
                release.Files[0].Name = "EBOOT.ELF";
                ExpectFailure(delegate { core.Install(release, delegate { }); }, "a game-data payload was accepted");
                core.Config.UpdateFeed = "http://localhost/channel.json";
                ExpectFailure(delegate { core.ReadChannel(); }, "an insecure network feed was accepted");
                ExpectFailure(delegate { core.StartGame(false); }, "game launch was allowed without a demo");
                var invalid = Path.Combine(root, "wrong-demo");
                Directory.CreateDirectory(invalid);
                File.WriteAllText(Path.Combine(invalid, "EBOOT.ELF"), "Incompatible demo");
                ExpectFailure(delegate { core.ImportDemo(invalid, "", delegate { }); }, "incompatible demo was accepted");
                core.EnsurePatch();
                foreach (var file in core.Requirements.files.Where(f => f.category == "patch")) {
                    var path = Path.Combine(core.Config.PatchRoot, file.path);
                    if (LauncherCore.Hash(path) != file.sha256) throw new Exception("Integrated melee repair mismatch.");
                }
                var damaged = Path.Combine(core.Config.PatchRoot, core.Requirements.files.First(f => f.category == "patch").path);
                File.WriteAllText(damaged, "Damaged repair fixture");
                core.EnsurePatch();
                if (LauncherCore.Hash(damaged) != core.Requirements.files.First(f => f.category == "patch").sha256)
                    throw new Exception("Integrated melee repair was not restored.");
                ExpectFailure(delegate { Commands.PlayDirect(core, true); }, "direct game launch was allowed without a demo");
                File.WriteAllText(Path.Combine(source.State, "self-test-result.txt"),
                    "PASS\nVerified update install, checksum rejection, previous-build preservation, path validation, HTTPS enforcement, demo gating, integrated melee repair and direct-launch demo gating.\nVerified five complete UI dictionaries, saved language selection, regional language detection, file progress translation, localized release-note serialization and live WPF language switching without showing a window.\nVerified firmware rejection and Discord IPC handshake, ping, activity payload, opt-in gating, missing application handling and connection disposal using an isolated local mock.\nVerified actual Save button events, draft preservation, reopen persistence, gameplay saves, relative and default channels, invalid-input rejection and failed-write rollback.\n");
                return 0;
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
