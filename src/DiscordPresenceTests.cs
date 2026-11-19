using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace TS4Launcher
{
    internal static class DiscordPresenceTests
    {
        public static void Run(LauncherCore core)
        {
            if (new DiscordApplication().IsConfigured) throw new Exception("Missing Discord application ID was accepted.");
            core.Config.DiscordRichPresence = false;
            if (DiscordPresence.ForGame(core, 123, delegate { }) != null) throw new Exception("Discord started while disabled.");
            core.Config.DiscordRichPresence = true;
            if (DiscordPresence.ForGame(core, 123, delegate { }) != null) throw new Exception("Discord started without a configured application.");
            core.Config.DiscordRichPresence = false;
            var application = new DiscordApplication { ApplicationId = "123456789012345678", LargeImageKey = "ts4_chainsaw" };
            var pipeName = "ts4-presence-test-" + Guid.NewGuid().ToString("N");
            using (var connected = new ManualResetEventSlim())
            using (var timeout = new CancellationTokenSource(8000))
            using (var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)) {
                var json = new JavaScriptSerializer();
                var serverTask = Task.Run(async delegate {
                    await server.WaitForConnectionAsync(timeout.Token);
                    var hello = await DiscordPresence.ReadFrame(server, timeout.Token);
                    var handshake = json.Deserialize<Dictionary<string, object>>(hello.Json);
                    if (hello.Opcode != 0 || Convert.ToString(handshake["client_id"]) != application.ApplicationId)
                        throw new Exception("Invalid Discord handshake.");
                    var ping = new byte[] { 0, 255, 0, 128 };
                    await DiscordPresence.WriteBytes(server, 3, ping, timeout.Token);
                    var pong = await DiscordPresence.ReadFrame(server, timeout.Token);
                    if (pong.Opcode != 4 || !pong.Payload.SequenceEqual(ping)) throw new Exception("Discord binary ping was not answered unchanged.");
                    await DiscordPresence.WriteFrame(server, 1, "{\"cmd\":\"DISPATCH\",\"evt\":\"READY\",\"data\":{}}", timeout.Token);
                    var frame = await DiscordPresence.ReadFrame(server, timeout.Token);
                    var message = json.Deserialize<Dictionary<string, object>>(frame.Json);
                    var args = (Dictionary<string, object>)message["args"];
                    var activity = (Dictionary<string, object>)args["activity"];
                    var assets = (Dictionary<string, object>)activity["assets"];
                    if (Convert.ToString(message["cmd"]) != "SET_ACTIVITY" || Convert.ToInt32(args["pid"]) != 123 ||
                        Convert.ToString(activity["details"]) != "Jugando a TimeSplitters 4 tech demo" ||
                        Convert.ToString(assets["large_image"]) != "ts4_chainsaw") throw new Exception("Wrong Discord activity payload.");
                    await DiscordPresence.WriteFrame(server, 1, json.Serialize(new { cmd = "SET_ACTIVITY", data = new { }, nonce = message["nonce"] }), timeout.Token);
                    try { if (await server.ReadAsync(new byte[1], 0, 1, timeout.Token) != 0) throw new Exception("Discord connection remained active."); }
                    catch (IOException) { }
                });
                using (var presence = new DiscordPresence(application, 123, text => { if (text == "Discord activity is active.") connected.Set(); }, new[] { pipeName })) {
                    if (!connected.Wait(5000)) {
                        if (serverTask.IsFaulted) serverTask.GetAwaiter().GetResult();
                        throw new Exception("Discord IPC mock did not confirm the activity.");
                    }
                }
                if (!serverTask.Wait(3000)) throw new Exception("Discord activity connection did not close after gameplay.");
                serverTask.GetAwaiter().GetResult();
            }
            using (var frame = new MemoryStream()) {
                frame.Write(BitConverter.GetBytes(1), 0, 4); frame.Write(BitConverter.GetBytes(65537), 0, 4); frame.Position = 0;
                try { DiscordPresence.ReadFrame(frame, CancellationToken.None).GetAwaiter().GetResult(); }
                catch (InvalidDataException) { return; }
                throw new Exception("Oversized Discord IPC frame was accepted.");
            }
        }
    }
}
