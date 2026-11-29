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
            string originalName = core.Config.PlayerName;
            string originalTwoName = core.Config.PlayerTwoName;
            string originalThreeName = core.Config.PlayerThreeName, originalFourName = core.Config.PlayerFourName;
            bool originalAuto = core.Config.AutoCheck, originalDiscord = core.Config.DiscordRichPresence;
            try {
                core.SavePreferences(false, "es", false, "Javi", "André", "  Léa  ", "Luigi");
                var reopened = new LauncherCore(core.Root);
                if (reopened.Config.PlayerThreeName != "Léa" || reopened.Config.PlayerFourName != "Luigi")
                    throw new Exception("Player 3 and 4 names were not saved.");
                string before = File.ReadAllText(path);
                foreach (var invalid in new[] { "Player/Two", new String('A', 21) }) {
                    bool rejected = false;
                    try { core.SavePreferences(true, "it", true, "Changed", invalid); }
                    catch (InvalidDataException) { rejected = true; }
                    if (!rejected || File.ReadAllText(path) != before || core.Config.PlayerName != "Javi")
                        throw new Exception("Invalid settings modified the saved configuration.");
                }
                bool failed = false;
                using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                    try { core.SavePreferences(true, "it", true, "Other", "Second", "Third", "Fourth"); }
                    catch (IOException) { failed = true; }
                    catch (UnauthorizedAccessException) { failed = true; }
                }
                if (!failed || File.ReadAllText(path) != before || core.Config.AutoCheck || core.Config.DiscordRichPresence ||
                    core.Config.Language != "es" || core.Config.PlayerName != "Javi" || core.Config.PlayerTwoName != "André" ||
                    core.Config.PlayerThreeName != "Léa" || core.Config.PlayerFourName != "Luigi")
                    throw new Exception("A failed save did not preserve the previous settings.");
                core.SavePreferences(true, "es", false, " ", "");
                var restored = new LauncherCore(core.Root);
                if (restored.Config.PlayerName != "player 1" || restored.Config.PlayerTwoName != "player 2")
                    throw new Exception("The default player name was not restored.");
                var marker = Path.Combine(core.Root, "github-channel.txt");
                core.Config.UpdateFeed = "";
                if (core.Feed != Path.Combine(core.Root, "local", "channel.json"))
                    throw new Exception("Developer builds must still find the local update file.");
                core.Config.UpdateFeed = "https://example.invalid/channel.json";
                core.Save();
                File.WriteAllText(marker, "JaviRomero115/TimeSplitters-4-Recomp");
                try {
                    if (new LauncherCore(core.Root).Feed != LauncherCore.GitHubFeed)
                        throw new Exception("A legacy setting redirected the packaged launcher away from GitHub.");
                } finally { File.Delete(marker); }
            } finally {
                core.Config.UpdateFeed = originalFeed;
                core.SavePreferences(originalAuto, originalLanguage, originalDiscord, originalName, originalTwoName,
                    originalThreeName, originalFourName);
            }
        }
    }
}
