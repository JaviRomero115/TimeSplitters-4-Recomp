using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace TS4Launcher
{
    public sealed class Configuration
    {
        public string DemoFolder = "";
        public string ElfPath = "";
        public string DataRoot = "";
        public string FirmwareRoot = "";
        public string PatchRoot = "";
        public string UpdateFeed = "";
        public bool AutoCheck = true;
        public string InstalledFolder = "";
        public string Language = Localization.DefaultLanguage;
        public bool DiscordRichPresence = false;
        public string PlayerName = "player 1";
        public string PlayerTwoName = "player 2";
        public string PlayerThreeName = "player 3";
        public string PlayerFourName = "player 4";
    }

    public sealed class RequiredFile
    {
        public string path;
        public string sha256;
        public long size;
        public string category;
    }

    public sealed class Requirements
    {
        public int schema;
        public string title;
        public RequiredFile[] files;
        public RequiredFile firmware;
        public RequiredFile originalExecutable;
    }

    public sealed class ReleaseFile
    {
        public string Name;
        public string Path;
        public string Sha256;
        public long Size;
    }

    public sealed class Release
    {
        public int Schema;
        public string Version;
        public string Notes;
        public Dictionary<string, string> NotesLocalized;
        public ReleaseFile[] Files;
        public ReleaseFile Launcher;
        [ScriptIgnore]
        public Dictionary<string, string> GitHubAssets;
        [ScriptIgnore]
        public ReleaseFile GitHubBundle;
    }

    public sealed class LauncherCore
    {
        public readonly string Root;
        public readonly string State;
        public Configuration Config;
        public readonly Requirements Requirements;
        internal const string GitHubFeed = "https://api.github.com/repos/JaviRomero115/TimeSplitters-4-Recomp/releases/latest";
        public string Feed { get {
            if (File.Exists(System.IO.Path.Combine(Root, "github-channel.txt"))) return GitHubFeed;
            return String.IsNullOrWhiteSpace(Config.UpdateFeed) ? System.IO.Path.Combine(Root, "local", "channel.json")
                : Config.UpdateFeed.Trim();
        } }
        private string RuntimeFolder { get {
            var bundled = System.IO.Path.Combine(Root, "runtime");
            var installed = Config.InstalledFolder;
            if (String.IsNullOrWhiteSpace(installed)) return bundled;
            var bundledManifest = System.IO.Path.Combine(bundled, "release.json");
            if (!File.Exists(bundledManifest)) return installed;
            var installedManifest = System.IO.Path.Combine(installed, "release.json");
            if (!File.Exists(installedManifest)) return bundled;
            return StringComparer.Ordinal.Compare(ReadJson<Release>(bundledManifest).Version,
                ReadJson<Release>(installedManifest).Version) > 0 ? bundled : installed;
        } }
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 };
        internal const string GameExecutableName = "TimeSplitters4-Game.exe";
        private static readonly string[] RuntimeFiles = {
            GameExecutableName, "libc++.dll", "libunwind.dll", "Start-TS4.ps1"
        };

        public LauncherCore(string root)
        {
            Root = System.IO.Path.GetFullPath(root);
            State = System.IO.Path.Combine(Root, "local", "user");
            Directory.CreateDirectory(State);
            var path = System.IO.Path.Combine(State, "launcher.json");
            Config = File.Exists(path) ? ReadJson<Configuration>(path) : new Configuration();
            Requirements = ReadJson<Requirements>(System.IO.Path.Combine(Root, "requirements.json"));
            if (Requirements.schema != 1 || Requirements.files == null) throw new InvalidDataException("Unsupported demo manifest.");
        }

        public T ReadJson<T>(string path)
        {
            return json.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF'));
        }

        public void Save()
        {
            WriteJson(System.IO.Path.Combine(State, "launcher.json"), Config);
        }

        private static bool IsPlayerNameCharacter(char value)
        {
            return (value >= ' ' && value <= '~' && (Char.IsLetterOrDigit(value) || " -_.'".Contains(value))) ||
                (value >= '\u00C0' && value <= '\u00FF' && Char.IsLetter(value));
        }

        private static string NormalizePlayerName(string playerName, string fallback)
        {
            playerName = (playerName ?? "").Trim().Normalize(NormalizationForm.FormC);
            if (playerName.Length > 20 || !playerName.All(IsPlayerNameCharacter))
                throw new InvalidDataException("Use up to 20 letters, numbers, spaces, apostrophes, dots, underscores or hyphens for the player name.");
            return playerName.Length == 0 ? fallback : playerName;
        }

        public void SavePreferences(bool autoCheck, string language, bool discord, string playerName, string playerTwoName, string playerThreeName = null, string playerFourName = null)
        {
            playerName = NormalizePlayerName(playerName, "player 1");
            playerTwoName = NormalizePlayerName(playerTwoName, "player 2");
            playerThreeName = NormalizePlayerName(playerThreeName ?? Config.PlayerThreeName, "player 3");
            var previousThreeName = Config.PlayerThreeName;
            playerFourName = NormalizePlayerName(playerFourName ?? Config.PlayerFourName, "player 4");
            var previousFourName = Config.PlayerFourName;
            var previousAuto = Config.AutoCheck;
            var previousLanguage = Config.Language;
            var previousDiscord = Config.DiscordRichPresence;
            var previousName = Config.PlayerName;
            var previousTwoName = Config.PlayerTwoName;
            Config.AutoCheck = autoCheck;
            Config.Language = Localization.Normalize(language);
            Config.DiscordRichPresence = discord;
            Config.PlayerName = playerName;
            Config.PlayerTwoName = playerTwoName;
            Config.PlayerFourName = playerFourName;
            Config.PlayerThreeName = playerThreeName;
            try { Save(); }
            catch {
                Config.AutoCheck = previousAuto;
                Config.Language = previousLanguage;
                Config.DiscordRichPresence = previousDiscord;
                Config.PlayerName = previousName;
                Config.PlayerTwoName = previousTwoName;
                Config.PlayerFourName = previousFourName;
                Config.PlayerThreeName = previousThreeName;
                throw;
            }
        }

        public void WriteJson(string path, object value)
        {
            var temporary = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),
                ".write-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
            File.WriteAllText(temporary, json.Serialize(value), new UTF8Encoding(false));
            try
            {
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static void CheckFile(string path, long size, string hash, bool full)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length != size)
                throw new InvalidDataException("Missing or incompatible file\n" + path);
            if (full && !String.Equals(Hash(path), hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("This file does not match the supported demo\n" + path);
        }

        private static string FindFile(string root, string relative, int depth)
        {
            if (String.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
            var pending = new Queue<Tuple<string, int>>();
            pending.Enqueue(Tuple.Create(System.IO.Path.GetFullPath(root), 0));
            int examined = 0;
            while (pending.Count > 0 && ++examined <= 500)
            {
                var current = pending.Dequeue();
                var candidate = System.IO.Path.Combine(current.Item1, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
                if (File.Exists(candidate)) return candidate;
                if (current.Item2 >= depth) continue;
                try
                {
                    foreach (var directory in Directory.GetDirectories(current.Item1))
                    {
                        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) continue;
                        pending.Enqueue(Tuple.Create(directory, current.Item2 + 1));
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            return null;
        }

        public void ImportDemo(string root, string dataRoot, Action<string> status)
        {
            status("Locating your extracted demo…");
            var elfRequirement = Requirements.files.Single(f => f.category == "elf");
            var original = FindFile(root, "EBOOT.BIN", 5);
            string elf;
            if (original != null) {
                status("Preparing EBOOT.BIN from your original demo…");
                elf = DemoExecutable.Prepare(original, Requirements.originalExecutable, elfRequirement, State);
            } else elf = FindFile(root, "EBOOT.ELF", 5);
            if (elf == null) throw new InvalidDataException("Select your original TEST01236 demo folder containing USRDIR/EBOOT.BIN and the game archives.");
            CheckFile(elf, elfRequirement.size, elfRequirement.sha256, true);
            var fsys = FindFile(String.IsNullOrWhiteSpace(dataRoot) ? root : dataRoot, "USRDIR/pak/cell/fsys.pak", 5);
            if (fsys == null) throw new InvalidDataException("The extracted demo must include USRDIR/pak/cell/fsys.pak and its split archives.");
            var gameRoot = Directory.GetParent(Directory.GetParent(Directory.GetParent(Directory.GetParent(fsys).FullName).FullName).FullName).FullName;
            foreach (var file in Requirements.files.Where(f => f.category == "data"))
            {
                status("Verifying " + System.IO.Path.GetFileName(file.path) + "…");
                CheckFile(System.IO.Path.Combine(gameRoot, file.path), file.size, file.sha256, true);
            }
            Config.DemoFolder = System.IO.Path.GetFullPath(root);
            Config.ElfPath = elf;
            Config.DataRoot = gameRoot;
            EnsurePatch();
            TryPrepareAudio(root);
            Save();
        }

        public void EnsurePatch()
        {
            var root = System.IO.Path.Combine(State, "fix");
            var files = Requirements.files.Where(f => f.category == "patch").ToArray();
            for (int index = 0; index < files.Length; index++) {
                var file = files[index];
                var destination = System.IO.Path.Combine(root, file.path);
                if (File.Exists(destination) && new FileInfo(destination).Length == file.size &&
                    String.Equals(Hash(destination), file.sha256, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
                using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("melee-" + index)) {
                    if (input == null) throw new InvalidDataException("The integrated melee repair is missing. Reinstall the launcher.");
                    using (var output = File.Create(destination)) input.CopyTo(output);
                }
                CheckFile(destination, file.size, file.sha256, true);
            }
            if (!String.Equals(Config.PatchRoot, root, StringComparison.OrdinalIgnoreCase)) {
                Config.PatchRoot = root;
                Save();
            }
        }

        public void ImportFirmware(string root, Action<string> status = null)
        {
            if (File.Exists(root) && String.Equals(System.IO.Path.GetExtension(root), ".pup", StringComparison.OrdinalIgnoreCase)) {
                StoreAudio(FirmwarePup.ExtractAudio(root, Requirements.firmware, status ?? delegate { }));
                Save();
                return;
            }
            var file = FindFile(root, "sys/external/flashATRAC.pic", 4);
            if (file == null) throw new InvalidDataException("Select your extracted PS3 firmware folder containing sys/external/flashATRAC.pic.");
            CheckFile(file, Requirements.firmware.size, Requirements.firmware.sha256, true);
            StoreAudio(File.ReadAllBytes(file));
            Save();
        }

        private void StoreAudio(byte[] bytes)
        {
            using (var sha = SHA256.Create()) {
                var hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                if (bytes.LongLength != Requirements.firmware.size || hash != Requirements.firmware.sha256)
                    throw new InvalidDataException("This file does not match the supported demo\nflashATRAC.pic");
            }
            var root = System.IO.Path.Combine(State, "audio");
            var destination = System.IO.Path.Combine(root, Requirements.firmware.path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
            File.WriteAllBytes(destination, bytes);
            Config.FirmwareRoot = root;
        }

        public bool TryPrepareAudio(string demoRoot)
        {
            if (!HasDemo) return false;
            var current = System.IO.Path.Combine(Config.FirmwareRoot, Requirements.firmware.path);
            if (HasFirmware) {
                CheckFile(current, Requirements.firmware.size, Requirements.firmware.sha256, true);
                if (Config.FirmwareRoot != System.IO.Path.Combine(State, "audio")) StoreAudio(File.ReadAllBytes(current));
                Save();
                return true;
            }
            var file = FindFile(demoRoot, Requirements.firmware.path, 5);
            if (file != null) {
                CheckFile(file, Requirements.firmware.size, Requirements.firmware.sha256, true);
                StoreAudio(File.ReadAllBytes(file));
                Save();
                return true;
            }
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("local-audio-firmware")) {
                if (input == null) return false;
                using (var buffer = new MemoryStream()) { input.CopyTo(buffer); StoreAudio(buffer.ToArray()); }
            }
            Save();
            return true;
        }

        public bool HasDemo
        {
            get { return File.Exists(Config.ElfPath) && File.Exists(System.IO.Path.Combine(Config.DataRoot, "USRDIR/pak/cell/fsys.pak")); }
        }
        public bool HasFirmware
        {
            get { return File.Exists(System.IO.Path.Combine(Config.FirmwareRoot, "sys/external/flashATRAC.pic")); }
        }
        public void VerifyDemo(bool full, Action<string> status)
        {
            if (!HasDemo) throw new InvalidDataException("Import your own extracted TimeSplitters 4 demo first.");
            foreach (var file in Requirements.files.Where(f => f.category != "patch"))
            {
                status("Verifying " + System.IO.Path.GetFileName(file.path) + "…");
                CheckFile(file.category == "elf" ? Config.ElfPath : System.IO.Path.Combine(Config.DataRoot, file.path),
                    file.size, file.sha256, full || file.category == "elf");
            }
            if (!TryPrepareAudio(Config.DemoFolder)) throw new InvalidDataException("Use Import / Repair to finish setting up audio.");
            CheckFile(System.IO.Path.Combine(Config.FirmwareRoot, Requirements.firmware.path),
                Requirements.firmware.size, Requirements.firmware.sha256, true);
            EnsurePatch();
            foreach (var file in Requirements.files.Where(f => f.category == "patch"))
                CheckFile(System.IO.Path.Combine(Config.PatchRoot, file.path), file.size, file.sha256, true);
        }

        public Release Installed()
        {
            var path = System.IO.Path.Combine(RuntimeFolder, "release.json");
            return File.Exists(path) ? ReadJson<Release>(path) : null;
        }

        private static void ValidateRelease(Release release)
        {
            if (release == null || release.Schema != 1 || release.Files == null ||
                String.IsNullOrWhiteSpace(release.Version) ||
                release.Version.Length > 80 || release.Version.Any(c => !Char.IsLetterOrDigit(c) && c != '.' && c != '-'))
                throw new InvalidDataException("Invalid update manifest.");
            var files = new HashSet<string>(release.Files.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            var uniqueCount = files.Count;
            if (files.Remove("MyGameRecomp.exe")) files.Add(GameExecutableName);
            if (uniqueCount != release.Files.Length || files.Count != uniqueCount ||
                (!files.SetEquals(RuntimeFiles) &&
                 !files.SetEquals(RuntimeFiles.Concat(new[] { "SDL2.dll", "SDL2-LICENSE.txt" }))))
                throw new InvalidDataException("Unexpected update files.");
            foreach (var file in release.Files) ValidateReleaseFile(file);
            if (release.Launcher != null) {
                ValidateReleaseFile(release.Launcher);
                if (release.Launcher.Name != LauncherUpdate.Name || release.Launcher.Path != LauncherUpdate.Name)
                    throw new InvalidDataException("Invalid launcher update file.");
            }
        }

        private static void ValidateReleaseFile(ReleaseFile file)
        {
            if (file.Size < 1 || file.Size > 512L * 1024 * 1024 || file.Sha256 == null ||
                file.Sha256.Length != 64 || file.Sha256.Any(c => !Uri.IsHexDigit(c)) || String.IsNullOrWhiteSpace(file.Path))
                throw new InvalidDataException("Invalid update file metadata.");
        }

        private static bool IsRemote(string path)
        {
            Uri uri;
            return Uri.TryCreate(path, UriKind.Absolute, out uri) && !uri.IsFile;
        }

        private static Stream OpenHttps(string url, bool github = false, bool binary = false)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            for (int redirect = 0; redirect < 6; ++redirect)
            {
                var uri = new Uri(url, UriKind.Absolute);
                if (uri.Scheme != Uri.UriSchemeHttps) throw new InvalidDataException("Online update URLs must use HTTPS.");
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "TS4DemoLauncher/1.0";
                if (github && uri.Host == "api.github.com" && uri.Port == 443 &&
                    uri.AbsolutePath.StartsWith("/repos/JaviRomero115/TimeSplitters-4-Recomp/releases/", StringComparison.Ordinal))
                {
                    request.Accept = binary ? "application/octet-stream" : "application/vnd.github+json";
                    request.Headers["X-GitHub-Api-Version"] = "2022-11-28";
                    var token = Environment.GetEnvironmentVariable("TS4_GITHUB_TOKEN");
                    if (!String.IsNullOrWhiteSpace(token)) request.Headers["Authorization"] = "Bearer " + token.Trim();
                }
                request.Timeout = 20000;
                request.ReadWriteTimeout = 30000;
                request.AllowAutoRedirect = false;
                var response = (HttpWebResponse)request.GetResponse();
                if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                {
                    var location = response.Headers["Location"];
                    response.Dispose();
                    if (String.IsNullOrEmpty(location)) throw new IOException("Empty update redirect.");
                    url = new Uri(uri, location).AbsoluteUri;
                    continue;
                }
                return new ResponseStream(response);
            }
            throw new IOException("Too many update redirects.");
        }

        public Release ReadChannel()
        {
            if (Feed == GitHubFeed) return ReadGitHubChannel();
            string text;
            if (IsRemote(Feed))
            {
                using (var stream = OpenHttps(Feed))
                using (var memory = new MemoryStream())
                {
                    CopyBounded(stream, memory, 1024 * 1024);
                    text = Encoding.UTF8.GetString(memory.ToArray());
                }
            }
            else
            {
                if (!File.Exists(Feed)) throw new FileNotFoundException("No local test build is available yet.");
                text = File.ReadAllText(Feed, Encoding.UTF8);
            }
            var release = json.Deserialize<Release>(text.TrimStart('\uFEFF'));
            ValidateRelease(release);
            return release;
        }

        private const string BundleName = "TS4Launcher-GitHub.zip";
        private const string BundleMetadata = "<!-- ts4-channel:";
        private const string FullBundleMetadata = "<!-- ts4-channel-full:";
        private sealed class GitHubAsset
        {
            public string name { get; set; }
            public long id { get; set; }
            public long size { get; set; }
            public string digest { get; set; }
        }
        private sealed class GitHubRelease
        {
            public GitHubAsset[] assets { get; set; }
            public string body { get; set; }
        }

        private string ReadGitHubJson(string url, bool asset)
        {
            using (var stream = OpenHttps(url, true, asset))
            using (var memory = new MemoryStream()) {
                CopyBounded(stream, memory, 1024 * 1024);
                return Encoding.UTF8.GetString(memory.ToArray()).TrimStart('\uFEFF');
            }
        }

        private Release ReadGitHubChannel()
        {
            GitHubRelease github;
            try { github = json.Deserialize<GitHubRelease>(ReadGitHubJson(GitHubFeed, false)); }
            catch (WebException error) {
                var response = error.Response as HttpWebResponse;
                if (response == null || (response.StatusCode != HttpStatusCode.NotFound &&
                    response.StatusCode != HttpStatusCode.Unauthorized)) throw;
                response.Dispose();
                throw new InvalidDataException("GitHub updates are unavailable. For private testing, check repository access and TS4_GITHUB_TOKEN.", error);
            }
            var assets = github.assets;
            if (assets == null) throw new InvalidDataException("The GitHub release has no downloadable files.");
            string assetRoot = GitHubFeed.Substring(0, GitHubFeed.LastIndexOf('/') + 1) + "assets/";
            var urls = assets.Where(a => a.id > 0 && !String.IsNullOrEmpty(a.name))
                .ToDictionary(a => a.name, a => assetRoot + a.id.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
            var body = github.body ?? "";
            string marker = body.Contains(FullBundleMetadata) ? FullBundleMetadata : BundleMetadata;
            int start = body.LastIndexOf(marker, StringComparison.Ordinal);
            if (start >= 0)
            {
                start += marker.Length;
                int end = body.IndexOf("-->", start, StringComparison.Ordinal);
                var zip = assets.SingleOrDefault(a => a.name == BundleName && a.id > 0);
                if (end < 0 || zip == null || zip.digest == null || !zip.digest.StartsWith("sha256:", StringComparison.Ordinal))
                    throw new InvalidDataException("The GitHub release has incomplete update metadata.");
                var bundledRelease = json.Deserialize<Release>(Encoding.UTF8.GetString(Convert.FromBase64String(body.Substring(start, end - start))));
                ValidateRelease(bundledRelease);
                if (bundledRelease.Launcher == null || bundledRelease.Files.Any(f => f.Path != f.Name))
                    throw new InvalidDataException("Unexpected files in the update bundle.");
                bundledRelease.GitHubBundle = new ReleaseFile { Name = BundleName, Path = urls[BundleName], Size = zip.size, Sha256 = zip.digest.Substring(7) };
                ValidateReleaseFile(bundledRelease.GitHubBundle);
                bundledRelease.GitHubAssets = urls;
                return bundledRelease;
            }
            string manifest;
            if (!urls.TryGetValue("channel.json", out manifest)) throw new InvalidDataException("The GitHub release has no update manifest.");
            var release = json.Deserialize<Release>(ReadGitHubJson(manifest, true));
            ValidateRelease(release);
            foreach (var file in release.Files.Concat(release.Launcher == null ? new ReleaseFile[0] : new[] { release.Launcher }))
                if (file.Path != file.Name || !urls.ContainsKey(file.Name))
                    throw new InvalidDataException("A verified update file is missing from this GitHub release.");
            release.GitHubAssets = urls;
            return release;
        }

        internal ZipArchive OpenUpdateBundle(Release release)
        {
            if (release.GitHubBundle == null) return null;
            var file = release.GitHubBundle;
            var archive = new FileStream(System.IO.Path.Combine(State, Guid.NewGuid().ToString("N") + ".zip"),
                FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
            try
            {
                using (var input = OpenHttps(file.Path, true, true)) CopyBounded(input, archive, file.Size);
                archive.Position = 0;
                using (var sha = SHA256.Create())
                    if (archive.Length != file.Size || !String.Equals(BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", ""),
                        file.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Update ZIP verification failed.");
                archive.Position = 0;
                return new ZipArchive(archive, ZipArchiveMode.Read);
            }
            catch { archive.Dispose(); throw; }
        }

        private static Stream OpenBundledFile(ZipArchive archive, string path, long size)
        {
            var entry = archive.Entries.SingleOrDefault(e => e.FullName.Replace('\\', '/') == path);
            if (entry == null || entry.Length != size) throw new InvalidDataException("Invalid update file: " + path);
            return entry.Open();
        }

        internal void DownloadLauncher(Release release, string destination, ZipArchive archive)
        {
            if (release.GitHubAssets == null || release.Launcher == null)
                throw new InvalidDataException("No GitHub launcher update is available.");
            using (var output = File.Create(destination))
            using (var input = archive == null ? OpenHttps(release.GitHubAssets[release.Launcher.Name], true, true)
                : OpenBundledFile(archive, release.Launcher.Name, release.Launcher.Size))
                CopyBounded(input, output, release.Launcher.Size);
            CheckFile(destination, release.Launcher.Size, release.Launcher.Sha256, true);
        }

        private static void CopyBounded(Stream input, Stream output, long limit)
        {
            var buffer = new byte[65536];
            long total = 0;
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                total += count;
                if (total > limit) throw new InvalidDataException("Update exceeded its declared size.");
                output.Write(buffer, 0, count);
            }
        }

        public bool SameBuild(Release a, Release b)
        {
            return a != null && b != null && a.Version == b.Version &&
                a.Files != null && a.Files.Length == b.Files.Length &&
                a.Files.All(f => b.Files.Any(g => f.Name == g.Name && f.Sha256 == g.Sha256));
        }

        public void Install(Release release, Action<string> status)
        {
            using (var archive = OpenUpdateBundle(release)) Install(release, status, archive);
        }

        internal void Install(Release release, Action<string> status, ZipArchive archive)
        {
            ValidateRelease(release);
            var installedRoot = System.IO.Path.Combine(Root, "local", "installed");
            Directory.CreateDirectory(installedRoot);
            var stage = System.IO.Path.Combine(installedRoot, "stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                foreach (var file in release.Files)
                {
                    status("Installing " + file.Name + "…");
                    var destination = System.IO.Path.Combine(stage, file.Name);
                    using (var output = File.Create(destination))
                    {
                        if (archive != null)
                        {
                            using (var input = OpenBundledFile(archive, "runtime/" + file.Name, file.Size))
                                CopyBounded(input, output, file.Size);
                        }
                        else if (release.GitHubAssets != null)
                        {
                            using (var input = OpenHttps(release.GitHubAssets[file.Name], true, true))
                                CopyBounded(input, output, file.Size);
                        }
                        else if (IsRemote(Feed))
                        {
                            var source = new Uri(new Uri(Feed), file.Path);
                            using (var input = OpenHttps(source.AbsoluteUri)) CopyBounded(input, output, file.Size);
                        }
                        else
                        {
                            var source = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Feed), file.Path));
                            using (var input = File.OpenRead(source)) CopyBounded(input, output, file.Size);
                        }
                    }
                    CheckFile(destination, file.Size, file.Sha256, true);
                }
                WriteJson(System.IO.Path.Combine(stage, "release.json"), release);
                var final = System.IO.Path.Combine(installedRoot, release.Version + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.Move(stage, final);
                var previous = Config.InstalledFolder;
                Config.InstalledFolder = final;
                try { Save(); }
                catch { Config.InstalledFolder = previous; throw; }
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }

        public void VerifyRuntime()
        {
            var release = Installed();
            ValidateRelease(release);
            foreach (var file in release.Files)
                CheckFile(System.IO.Path.Combine(RuntimeFolder, file.Name), file.Size, file.Sha256, true);
        }

        public Process StartGame(bool isolated)
        {
            VerifyRuntime();
            VerifyDemo(false, delegate { });
            var script = System.IO.Path.Combine(RuntimeFolder, "Start-TS4.ps1");
            var arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -File " + Quote(script)
                + " -Elf " + Quote(Config.ElfPath) + " -Game " + Quote(Config.DataRoot)
                + " -Firmware " + Quote(Config.FirmwareRoot) + " -Patch " + Quote(Config.PatchRoot)
                + " -StateRoot " + Quote(State) + (isolated ? " -Isolated" : "");
            var startInfo = new ProcessStartInfo {
                FileName = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell/v1.0/powershell.exe"),
                Arguments = arguments, UseShellExecute = false, CreateNoWindow = true,
                WorkingDirectory = State, WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.EnvironmentVariables["TS4_PLAYER_NAME"] = Config.PlayerName ?? "player 1";
            startInfo.EnvironmentVariables["TS4_PLAYER_TWO_NAME"] = Config.PlayerTwoName ?? "player 2";
            startInfo.EnvironmentVariables["TS4_PLAYER_FOUR_NAME"] = Config.PlayerFourName ?? "player 4";
            startInfo.EnvironmentVariables["TS4_PLAYER_THREE_NAME"] = Config.PlayerThreeName ?? "player 3";
            startInfo.EnvironmentVariables.Remove("TS4_GITHUB_TOKEN");
            return Process.Start(startInfo);
        }

        internal static string Quote(string text)
        {
            if (text.IndexOf('"') >= 0 || text.IndexOf('\r') >= 0 || text.IndexOf('\n') >= 0)
                throw new InvalidDataException("Invalid path.");
            int trailing = text.Length - text.TrimEnd('\\').Length;
            return "\"" + text + new String('\\', trailing) + "\"";
        }
    }

    internal sealed class ResponseStream : Stream
    {
        private readonly HttpWebResponse response;
        private readonly Stream stream;
        public ResponseStream(HttpWebResponse value) { response = value; stream = value.GetResponseStream(); }
        public override bool CanRead { get { return stream.CanRead; } }
        public override bool CanWrite { get { return false; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override int Read(byte[] buffer, int offset, int count) { return stream.Read(buffer, offset, count); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        protected override void Dispose(bool disposing) { if (disposing) { stream.Dispose(); response.Dispose(); } base.Dispose(disposing); }
    }
}
