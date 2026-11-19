using System;
using System.IO;

namespace TS4Launcher
{
    internal static class DemoExecutableTests
    {
        private static void Put(byte[] bytes, int offset, int count, ulong value)
        {
            for (int index = count - 1; index >= 0; index--) { bytes[offset + index] = (byte)value; value >>= 8; }
        }
        private static RequiredFile Describe(string path)
        {
            return new RequiredFile { size = new FileInfo(path).Length, sha256 = LauncherCore.Hash(path) };
        }
        private static void Reject(Action action)
        {
            try { action(); } catch (InvalidDataException) { return; }
            throw new Exception("An invalid demo executable was accepted.");
        }
        public static void Run(string state)
        {
            Directory.CreateDirectory(state);
            var input = Path.Combine(state, "fixture.BIN");
            var expectedPath = Path.Combine(state, "expected.elf");
            var payload = new byte[80];
            payload[0] = 0x7f; payload[1] = (byte)'E'; payload[2] = (byte)'L'; payload[3] = (byte)'F';
            for (int index = 4; index < payload.Length; index++) payload[index] = (byte)index;
            File.WriteAllBytes(expectedPath, payload);
            var expected = Describe(expectedPath);
            var self = new byte[256 + payload.Length + 16];
            Put(self, 0, 4, 0x53434500); Put(self, 4, 4, 2); Put(self, 8, 2, 0x8000);
            Put(self, 16, 8, 256); Put(self, 24, 8, (ulong)payload.Length);
            Array.Copy(payload, 0, self, 256, payload.Length);
            File.WriteAllBytes(input, self);
            var original = Describe(input);
            var output = DemoExecutable.Prepare(input, original, expected, state);
            if (LauncherCore.Hash(output) != expected.sha256 || LauncherCore.Hash(input) != original.sha256)
                throw new Exception("SELF extraction changed the input or produced the wrong ELF.");
            var written = File.GetLastWriteTimeUtc(output);
            if (DemoExecutable.Prepare(input, original, expected, state) != output || File.GetLastWriteTimeUtc(output) != written)
                throw new Exception("Verified ELF cache was not reused.");
            File.WriteAllText(output, "Damaged cached ELF");
            DemoExecutable.Prepare(input, original, expected, state);
            if (LauncherCore.Hash(output) != expected.sha256) throw new Exception("Damaged ELF cache was not repaired.");
            var wrong = new RequiredFile { size = expected.size, sha256 = new String('0', 64) };
            Reject(delegate { DemoExecutable.Prepare(input, original, wrong, state); });
            if (LauncherCore.Hash(output) != expected.sha256) throw new Exception("Failed preparation replaced a valid ELF.");
            self[self.Length - 1] ^= 1;
            File.WriteAllBytes(input, self);
            Reject(delegate { DemoExecutable.Prepare(input, original, expected, state); });
            self[8] = 0;
            File.WriteAllBytes(input, self);
            Reject(delegate { DemoExecutable.Prepare(input, Describe(input), expected, state); });
            self[8] = 0x80;
            Put(self, 16, 8, UInt64.MaxValue);
            File.WriteAllBytes(input, self);
            Reject(delegate { DemoExecutable.Prepare(input, Describe(input), expected, state); });
            Put(self, 16, 8, 256);
            Array.Resize(ref self, 260);
            File.WriteAllBytes(input, self);
            Reject(delegate { DemoExecutable.Prepare(input, Describe(input), expected, state); });
            if (Directory.GetFiles(state, "*.tmp", SearchOption.AllDirectories).Length != 0)
                throw new Exception("Failed ELF preparation left temporary files.");
        }
    }
}
