using System;
using System.IO;
using System.Security.Cryptography;

namespace TS4Launcher
{
    // The supported 2008 prototype uses an unencrypted debug SELF (key revision 0x8000).
    // Its ELF is stored contiguously at the declared SELF header size, followed by padding.
    // This deliberately accepts the fingerprinted demo only; it is not a retail SELF decryptor.
    public static class DemoExecutable
    {
        private static ulong BigEndian(byte[] bytes, int offset, int count)
        {
            ulong value = 0;
            for (int index = 0; index < count; index++) value = (value << 8) | bytes[offset + index];
            return value;
        }

        public static string Prepare(string inputPath, RequiredFile original, RequiredFile elf, string state)
        {
            if (original == null || elf == null) throw new InvalidDataException("Missing original demo requirements. Reinstall the launcher.");
            using (var input = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (input.Length != original.size) throw new InvalidDataException("This EBOOT.BIN is not the supported TimeSplitters 4 demo.");
                string hash;
                using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (!String.Equals(hash, original.sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("This EBOOT.BIN is not the supported TimeSplitters 4 demo.");
                input.Position = 0;
                var header = new byte[32];
                if (input.Read(header, 0, header.Length) != header.Length ||
                    BigEndian(header, 0, 4) != 0x53434500 || BigEndian(header, 4, 4) != 2 ||
                    BigEndian(header, 8, 2) != 0x8000)
                    throw new InvalidDataException("Unsupported or damaged demo SELF header.");
                ulong offset = BigEndian(header, 16, 8), length = BigEndian(header, 24, 8);
                if (offset < 32 || offset > (ulong)input.Length || length != (ulong)elf.size ||
                    length > (ulong)input.Length - offset)
                    throw new InvalidDataException("Unsupported or damaged demo SELF header.");
                input.Position = (long)offset;
                if (input.ReadByte() != 0x7f || input.ReadByte() != 'E' || input.ReadByte() != 'L' || input.ReadByte() != 'F')
                    throw new InvalidDataException("Unsupported or damaged demo SELF header.");

                var folder = Path.Combine(state, "import", hash.Substring(0, 16));
                var destination = Path.Combine(folder, "EBOOT.ELF");
                if (File.Exists(destination) && new FileInfo(destination).Length == elf.size &&
                    String.Equals(LauncherCore.Hash(destination), elf.sha256, StringComparison.OrdinalIgnoreCase)) return destination;
                Directory.CreateDirectory(folder);
                var stage = Path.Combine(folder, ".elf-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
                try {
                    input.Position = (long)offset;
                    using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                        var buffer = new byte[128 * 1024];
                        long remaining = elf.size;
                        while (remaining > 0) {
                            int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                            if (read == 0) throw new EndOfStreamException("The demo executable is truncated.");
                            output.Write(buffer, 0, read);
                            remaining -= read;
                        }
                        output.Flush(true);
                    }
                    if (new FileInfo(stage).Length != elf.size ||
                        !String.Equals(LauncherCore.Hash(stage), elf.sha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("The prepared executable does not match the supported demo.");
                    if (File.Exists(destination)) File.Replace(stage, destination, null);
                    else File.Move(stage, destination);
                    return destination;
                } finally { if (File.Exists(stage)) File.Delete(stage); }
            }
        }
    }
}
