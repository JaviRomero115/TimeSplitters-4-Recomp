using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace TS4Launcher
{
    internal static class LauncherUpdate
    {
        internal const string Name = "TimeSplitters4-Launcher.exe";

        internal static bool Needed(Release release)
        {
            return release.GitHubAssets != null && release.Launcher != null &&
                !String.Equals(LauncherCore.Hash(Assembly.GetExecutingAssembly().Location),
                    release.Launcher.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        internal static string Stage(LauncherCore core, Release release, ZipArchive archive)
        {
            string folder = Path.Combine(core.Root, "local", "launcher-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string executable = Path.Combine(folder, Name);
            try { core.DownloadLauncher(release, executable, archive); }
            catch { if (File.Exists(executable)) File.Delete(executable); Directory.Delete(folder); throw; }
            return executable;
        }

        internal static void Restart(string staged, Release release)
        {
            if (staged == null) return;
            using (var current = Process.GetCurrentProcess())
            using (Process.Start(new ProcessStartInfo {
                FileName = staged,
                Arguments = "--apply-launcher-update " + current.Id + " " + release.Launcher.Sha256,
                UseShellExecute = false
            })) { }
        }

        internal static int Apply(string[] args)
        {
            var staged = Assembly.GetExecutingAssembly().Location;
            var folder = new DirectoryInfo(Path.GetDirectoryName(staged));
            var local = folder.Parent;
            int parent;
            if (args.Length != 3 || local == null || local.Parent == null || local.Name != "local" ||
                !folder.Name.StartsWith("launcher-update-", StringComparison.Ordinal) ||
                !Int32.TryParse(args[1], out parent) || parent <= 0 ||
                !String.Equals(LauncherCore.Hash(staged), args[2], StringComparison.OrdinalIgnoreCase))
                return 1;

            var target = Path.Combine(local.Parent.FullName, Name);
            if (!File.Exists(target)) return 1;
            Process previous = null;
            try { previous = Process.GetProcessById(parent); } catch (ArgumentException) { }
            using (previous) {
                if (previous != null && !previous.WaitForExit(15000)) return 1;
            }

            var pending = Path.Combine(folder.FullName, "replacement.tmp");
            File.Copy(staged, pending, false);
            File.Replace(pending, target, Path.Combine(folder.FullName, "previous.exe"));
            using (Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = false })) { }
            return 0;
        }
    }
}
