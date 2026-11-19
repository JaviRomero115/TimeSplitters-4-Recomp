using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace TS4Launcher
{
    internal static class FirmwarePupTests
    {
        private static void Put(byte[] bytes, int offset, int count, ulong value)
        {
            for (int index = count - 1; index >= 0; index--) { bytes[offset + index] = (byte)value; value >>= 8; }
        }
        private static byte[] Pup(byte[] tar)
        {
            var bytes = new byte[112 + tar.Length];
            Encoding.ASCII.GetBytes("SCEUF\0\0\0").CopyTo(bytes, 0);
            Put(bytes, 24, 8, 1); Put(bytes, 32, 8, 112); Put(bytes, 40, 8, (ulong)tar.Length);
            Put(bytes, 48, 8, 0x300); Put(bytes, 56, 8, 112); Put(bytes, 64, 8, (ulong)tar.Length);
            var keyText = "F491AD94C6811096915FD5D24481AEDCEDEDBE6BE513724DD8F7B691E88A38F4B5162BFBECBE3A62185DD7C94DA2225ADA3FBFCE555B9EA9649829EB30CE8366";
            var key = new byte[keyText.Length / 2];
            for (int i = 0; i < key.Length; i++) key[i] = Convert.ToByte(keyText.Substring(i * 2, 2), 16);
            using (var hmac = new HMACSHA1(key)) hmac.ComputeHash(tar).CopyTo(bytes, 88);
            tar.CopyTo(bytes, 112);
            return bytes;
        }
        private static void Reject(LauncherCore core, string path, byte[] bytes, string expected)
        {
            File.WriteAllBytes(path, bytes);
            try { FirmwarePup.ExtractAudio(path, core.Requirements.firmware, delegate { }); }
            catch (InvalidDataException error) { if (expected != null && error.Message != expected) throw; return; }
            throw new Exception("An invalid firmware package was accepted.");
        }
        public static void Run(LauncherCore core)
        {
            var file = Path.Combine(core.State, "invalid-firmware.pup");
            foreach (var bytes in new[] { new byte[8], new byte[48], new byte[65536] }) {
                File.WriteAllBytes(file, bytes);
                try { FirmwarePup.ExtractAudio(file, core.Requirements.firmware, delegate { }); }
                catch (InvalidDataException) { continue; }
                throw new Exception("An invalid firmware package was accepted.");
            }
            var validContainer = Pup(new byte[512]);
            Reject(core, file, validContainer, "The PS3 audio module was not found in this firmware.");
            validContainer[validContainer.Length - 1] ^= 1;
            Reject(core, file, validContainer, "The PS3 firmware package is damaged or unsupported.");
            validContainer = Pup(new byte[512]);
            Put(validContainer, 56, 8, UInt64.MaxValue);
            Reject(core, file, validContainer, "The PS3 firmware package is damaged or unsupported.");
            var unsafeTar = new byte[1024];
            Encoding.ASCII.GetBytes("../outside").CopyTo(unsafeTar, 0);
            unsafeTar[156] = (byte)'0';
            for (int i = 148; i < 156; i++) unsafeTar[i] = 32;
            int sum = 0;
            for (int i = 0; i < 512; i++) sum += unsafeTar[i];
            Encoding.ASCII.GetBytes(Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ").CopyTo(unsafeTar, 148);
            Reject(core, file, Pup(unsafeTar), "The PS3 firmware package is damaged or unsupported.");
            if (Directory.Exists(Path.Combine(core.State, "audio"))) throw new Exception("Invalid firmware modified player audio.");
            File.Delete(file);
        }
    }
}
