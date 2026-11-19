using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace TS4Launcher
{
    public sealed class DiscordApplication
    {
        public string ApplicationId = "";
        public string LargeImageKey = "ts4_chainsaw";
        public bool IsConfigured { get { return ApplicationId != null && ApplicationId.Length >= 17 &&
            ApplicationId.Length <= 22 && ApplicationId.All(c => c >= '0' && c <= '9') &&
            !String.IsNullOrWhiteSpace(LargeImageKey) && LargeImageKey.Length <= 128; } }
    }

    public sealed class DiscordPresence : IDisposable
    {
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly DiscordApplication application;
        private readonly int gamePid;
        private readonly Action<string> status;
        private readonly string[] pipes;
        private readonly long started = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private NamedPipeClientStream current;
        internal Task Completion { get; private set; }

        internal DiscordPresence(DiscordApplication application, int gamePid, Action<string> status, string[] pipes)
        {
            this.application = application; this.gamePid = gamePid; this.status = status; this.pipes = pipes;
            Completion = Task.Run((Func<Task>)Run);
        }
        public static DiscordApplication ReadApplication(LauncherCore core)
        {
            var path = Path.Combine(core.Root, "discord.json");
            return File.Exists(path) ? core.ReadJson<DiscordApplication>(path) : new DiscordApplication();
        }
        public static DiscordPresence ForGame(LauncherCore core, int gamePid, Action<string> status)
        {
            if (!core.Config.DiscordRichPresence) { status("Discord Rich Presence is disabled."); return null; }
            DiscordApplication application;
            try { application = ReadApplication(core); }
            catch { status("Discord application setup is pending."); return null; }
            if (!application.IsConfigured) { status("Discord application setup is pending."); return null; }
            return new DiscordPresence(application, gamePid, status,
                Enumerable.Range(0, 10).Select(index => "discord-ipc-" + index).ToArray());
        }
        private async Task Run()
        {
            try {
                while (!stop.IsCancellationRequested) {
                    status("Waiting for the Discord desktop app…");
                    foreach (var name in pipes) {
                        if (stop.IsCancellationRequested) return;
                        using (var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous)) {
                            current = pipe;
                            try {
                                await pipe.ConnectAsync(200, stop.Token).ConfigureAwait(false);
                                using (stop.Token.Register(delegate { pipe.Dispose(); })) {
                                    await Session(pipe).ConfigureAwait(false);
                                }
                            } catch (OperationCanceledException) { if (stop.IsCancellationRequested) return; }
                            catch (Exception error) {
                                if (!(error is IOException || error is TimeoutException || error is ObjectDisposedException ||
                                      error is InvalidDataException || error is UnauthorizedAccessException)) throw;
                            } finally { current = null; }
                        }
                    }
                    await Task.Delay(10000, stop.Token).ConfigureAwait(false);
                }
            } catch (OperationCanceledException) { }
            catch { if (!stop.IsCancellationRequested) status("Discord Rich Presence is unavailable. The game can continue."); }
        }
        private async Task Session(NamedPipeClientStream pipe)
        {
            await WriteFrame(pipe, 0, json.Serialize(new { v = 1, client_id = application.ApplicationId }), stop.Token).ConfigureAwait(false);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token)) {
                timeout.CancelAfter(5000);
                using (timeout.Token.Register(delegate { if (timeout.IsCancellationRequested) pipe.Dispose(); })) {
                    while (true) {
                        var frame = await ReadFrame(pipe, timeout.Token).ConfigureAwait(false);
                        if (frame.Opcode == 3) { await WriteBytes(pipe, 4, frame.Payload, timeout.Token).ConfigureAwait(false); continue; }
                        if (frame.Opcode != 1) throw new InvalidDataException();
                        var message = json.Deserialize<Dictionary<string, object>>(frame.Json);
                        object evt;
                        if (message.TryGetValue("evt", out evt) && Convert.ToString(evt) == "READY") break;
                        throw new InvalidDataException();
                    }
                }
            }
            string nonce = Guid.NewGuid().ToString("N");
            var payload = new {
                cmd = "SET_ACTIVITY", args = new { pid = gamePid, activity = new {
                    type = 0, details = "Jugando a TimeSplitters 4 tech demo", timestamps = new { start = started },
                    assets = new { large_image = application.LargeImageKey, large_text = "TimeSplitters 4 tech demo" }
                } }, nonce = nonce
            };
            await WriteFrame(pipe, 1, json.Serialize(payload), stop.Token).ConfigureAwait(false);
            while (!stop.IsCancellationRequested) {
                var frame = await ReadFrame(pipe, stop.Token).ConfigureAwait(false);
                if (frame.Opcode == 3) { await WriteBytes(pipe, 4, frame.Payload, stop.Token).ConfigureAwait(false); continue; }
                if (frame.Opcode != 1) throw new InvalidDataException();
                var message = json.Deserialize<Dictionary<string, object>>(frame.Json);
                object evt, command, responseNonce;
                if (message.TryGetValue("evt", out evt) && Convert.ToString(evt) == "ERROR") {
                    status("Discord application setup is pending."); throw new InvalidDataException();
                }
                if (message.TryGetValue("cmd", out command) && Convert.ToString(command) == "SET_ACTIVITY" &&
                    message.TryGetValue("nonce", out responseNonce) && Convert.ToString(responseNonce) == nonce)
                    status("Discord activity is active.");
            }
        }
        internal sealed class Frame { public int Opcode; public string Json; public byte[] Payload; }
        private static async Task Exact(Stream stream, byte[] bytes, CancellationToken token)
        {
            int position = 0;
            while (position < bytes.Length) {
                int count = await stream.ReadAsync(bytes, position, bytes.Length - position, token).ConfigureAwait(false);
                if (count == 0) throw new EndOfStreamException();
                position += count;
            }
        }
        internal static async Task<Frame> ReadFrame(Stream stream, CancellationToken token)
        {
            var header = new byte[8]; await Exact(stream, header, token).ConfigureAwait(false);
            int opcode = BitConverter.ToInt32(header, 0), size = BitConverter.ToInt32(header, 4);
            if (size < 0 || size > 65536 || opcode < 0 || opcode > 4) throw new InvalidDataException();
            var bytes = new byte[size]; await Exact(stream, bytes, token).ConfigureAwait(false);
            return new Frame { Opcode = opcode, Json = Encoding.UTF8.GetString(bytes), Payload = bytes };
        }
        internal static async Task WriteFrame(Stream stream, int opcode, string payload, CancellationToken token)
        {
            await WriteBytes(stream, opcode, Encoding.UTF8.GetBytes(payload), token).ConfigureAwait(false);
        }
        internal static async Task WriteBytes(Stream stream, int opcode, byte[] bytes, CancellationToken token)
        {
            if (bytes.Length > 65536) throw new InvalidDataException();
            var header = BitConverter.GetBytes(opcode).Concat(BitConverter.GetBytes(bytes.Length)).ToArray();
            await stream.WriteAsync(header, 0, header.Length, token).ConfigureAwait(false);
            await stream.WriteAsync(bytes, 0, bytes.Length, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);
        }
        public void Dispose()
        {
            stop.Cancel();
            var pipe = current;
            if (pipe != null) pipe.Dispose();
            // Discord removes the activity when its owning IPC connection closes.
        }
    }
}
