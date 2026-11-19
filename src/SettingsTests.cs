using System;
using System.IO;

namespace TS4Launcher
{
    internal static class SettingsTests
    {
        public static void Run(LauncherCore core)
        {
            string path = Path.Combine(core.State, "launcher.json");
            string originalFeed = core.Config.UpdateFeed, originalLanguage = core.Config.Language;
            bool originalAuto = core.Config.AutoCheck, originalDiscord = core.Config.DiscordRichPresence;
            try {
                core.SavePreferences("https://example.invalid/channel.json", false, "es", false);
                string before = File.ReadAllText(path);
                foreach (var invalid in new[] { "http://example.invalid/channel.json", "https//example.invalid/channel.json" }) {
                    bool rejected = false;
                    try { core.SavePreferences(invalid, true, "it", true); }
                    catch (InvalidDataException) { rejected = true; }
                    if (!rejected || File.ReadAllText(path) != before || core.Config.UpdateFeed != "https://example.invalid/channel.json")
                        throw new Exception("Invalid settings modified the saved configuration.");
                }
                bool failed = false;
                using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                    try { core.SavePreferences("", true, "it", true); }
                    catch (IOException) { failed = true; }
                    catch (UnauthorizedAccessException) { failed = true; }
                }
                if (!failed || File.ReadAllText(path) != before || core.Config.AutoCheck || core.Config.DiscordRichPresence ||
                    core.Config.Language != "es" || core.Config.UpdateFeed != "https://example.invalid/channel.json")
                    throw new Exception("A failed save did not preserve the previous settings.");
                core.SavePreferences("", true, "es", false);
                if (!String.IsNullOrEmpty(new LauncherCore(core.Root).Config.UpdateFeed) ||
                    core.Feed != Path.Combine(core.Root, "local", "channel.json")) throw new Exception("The default local channel was not restored.");
            } finally { core.SavePreferences(originalFeed, originalAuto, originalLanguage, originalDiscord); }
        }
    }
}
