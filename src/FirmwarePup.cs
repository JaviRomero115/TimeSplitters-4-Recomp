using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace TS4Launcher
{
    // Independently implemented PUP/SCE/TAR reader. Format reference:
    // RPCS3 Loader/PUP.{h,cpp}, Crypto/unself.{h,cpp}, Crypto/key_vault.h.
    // Only the fingerprinted audio module is returned; no archive paths are written to disk.
    public static class FirmwarePup
    {
        public const string DownloadPage = "https://www.playstation.com/es-es/support/hardware/ps3/system-software/";
        private const long MaxSection = 128L * 1024 * 1024;
        private static readonly byte[] PupKey = Hex("F491AD94C6811096915FD5D24481AEDCEDEDBE6BE513724DD8F7B691E88A38F4B5162BFBECBE3A62185DD7C94DA2225ADA3FBFCE555B9EA9649829EB30CE8366");
        private static readonly byte[] SceKey = Hex("A97818BD193A67A16FE83A855E1BE9FB5640938D4DBCB2CB52C5A2F8B02B1031");
        private static readonly byte[] SceIv = Hex("4ACEF01224FBEEDF8245F8FF10211E6E");

        private static byte[] Hex(string value)
        {
            var bytes = new byte[value.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(value.Substring(i * 2, 2), 16);
            return bytes;
        }
        private static InvalidDataException Invalid() { return new InvalidDataException("The PS3 firmware package is damaged or unsupported."); }
        private static ulong Big(byte[] bytes, int offset, int size)
        {
            if (offset < 0 || offset > bytes.Length - size) throw Invalid();
            ulong value = 0;
            for (int i = 0; i < size; i++) value = (value << 8) | bytes[offset + i];
            return value;
        }
        private static byte[] Part(byte[] bytes, long offset, long length)
        {
            if (offset < 0 || length < 0 || length > MaxSection || offset > bytes.LongLength - length) throw Invalid();
            var result = new byte[(int)length];
            Buffer.BlockCopy(bytes, (int)offset, result, 0, result.Length);
            return result;
        }
        private static byte[] Read(Stream stream, long offset, long length, long limit)
        {
            if (offset < 0 || length < 0 || length > limit || offset > stream.Length - length) throw Invalid();
            stream.Position = offset;
            var bytes = new byte[(int)length];
            int total = 0;
            while (total < bytes.Length) { int count = stream.Read(bytes, total, bytes.Length - total); if (count == 0) throw Invalid(); total += count; }
            return bytes;
        }
        private sealed class Slice : Stream
        {
            private readonly Stream source;
            private readonly long start, length;
            private long position;
            public Slice(Stream source, long start, long length)
            {
                if (start < 0 || length < 0 || start > source.Length - length) throw Invalid();
                this.source = source; this.start = start; this.length = length;
            }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { return length; } }
            public override long Position { get { return position; } set { if (value < 0 || value > length) throw Invalid(); position = value; } }
            public override int Read(byte[] buffer, int offset, int count)
            {
                source.Position = start + position;
                int read = source.Read(buffer, offset, (int)Math.Min(count, length - position)); position += read; return read;
            }
            public override long Seek(long offset, SeekOrigin origin) { Position = (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? position : length) + offset; return position; }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
        private sealed class Entry { public string Name; public long Offset, Size; }
        private static string Text(byte[] bytes, int offset, int length) { return Encoding.ASCII.GetString(bytes, offset, length).Split('\0')[0]; }
        private static long Octal(byte[] bytes, int offset, int length)
        {
            var text = Text(bytes, offset, length).Trim();
            long value = 0;
            foreach (char c in text) { if (c < '0' || c > '7' || value > Int64.MaxValue / 8) throw Invalid(); value = value * 8 + c - '0'; }
            return value;
        }
        private static List<Entry> Tar(Stream stream)
        {
            var entries = new List<Entry>();
            long offset = 0;
            while (offset <= stream.Length - 512) {
                var header = Read(stream, offset, 512, 512);
                if (header.All(b => b == 0)) return entries;
                long checksum = 0;
                for (int i = 0; i < 512; i++) checksum += i >= 148 && i < 156 ? 32 : header[i];
                if (checksum != Octal(header, 148, 8)) throw Invalid();
                var name = Text(header, 0, 100);
                var prefix = Text(header, 345, 155);
                if (prefix.Length > 0) name = prefix + "/" + name;
                name = name.Replace('\\', '/');
                while (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
                if (name.StartsWith("/", StringComparison.Ordinal) || name.Contains(":") || name.Split('/').Any(p => p == "..")) throw Invalid();
                long size = Octal(header, 124, 12);
                long data = offset + 512;
                if (size > stream.Length - data || size > 512L * 1024 * 1024) throw Invalid();
                if (header[156] == 0 || header[156] == (byte)'0') entries.Add(new Entry { Name = name, Offset = data, Size = size });
                offset = data + ((size + 511) / 512) * 512;
                if (offset > stream.Length || entries.Count > 20000) throw Invalid();
            }
            if (offset != stream.Length) throw Invalid();
            return entries;
        }
        private static byte[] Ctr(byte[] input, byte[] key, byte[] iv)
        {
            var output = new byte[input.Length]; var counter = (byte[])iv.Clone();
            using (var aes = Aes.Create()) {
                aes.Key = key; aes.Mode = CipherMode.ECB; aes.Padding = PaddingMode.None;
                using (var transform = aes.CreateEncryptor()) {
                    var counters = new byte[65536]; var pad = new byte[counters.Length];
                    int position = 0;
                    while (position < input.Length) {
                        int count = Math.Min(counters.Length, input.Length - position), blocks = (count + 15) / 16;
                        for (int block = 0; block < blocks; block++) {
                            Buffer.BlockCopy(counter, 0, counters, block * 16, 16);
                            for (int i = 15; i >= 0 && ++counter[i] == 0; i--) { }
                        }
                        transform.TransformBlock(counters, 0, blocks * 16, pad, 0);
                        for (int i = 0; i < count; i++) output[position + i] = (byte)(input[position + i] ^ pad[i]);
                        position += count;
                    }
                }
            }
            return output;
        }
        private static byte[] Inflate(byte[] input)
        {
            if (input.Length < 6 || (input[0] & 15) != 8 || (input[1] & 32) != 0 || ((input[0] << 8) + input[1]) % 31 != 0) throw Invalid();
            using (var compressed = new MemoryStream(input, 2, input.Length - 6, false))
            using (var deflate = new DeflateStream(compressed, CompressionMode.Decompress))
            using (var output = new MemoryStream()) {
                var buffer = new byte[65536]; int read; uint a = 1, b = 0;
                while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0) {
                    if (output.Length + read > MaxSection) throw Invalid();
                    for (int i = 0; i < read; i++) { a = (a + buffer[i]) % 65521; b = (b + a) % 65521; }
                    output.Write(buffer, 0, read);
                }
                if (((b << 16) | a) != Big(input, input.Length - 4, 4)) throw Invalid();
                return output.ToArray();
            }
        }
        private static byte[] FlashArchive(byte[] package)
        {
            if (Big(package, 0, 4) != 0x53434500 || Big(package, 4, 4) != 2) throw Invalid();
            long meta = checked((long)Big(package, 12, 4) + 32), headerSize = checked((long)Big(package, 16, 8));
            if (headerSize < meta + 96 || headerSize > package.Length || headerSize > 1024 * 1024) throw Invalid();
            var info = Part(package, meta, 64);
            if ((Big(package, 8, 2) & 0x8000) == 0) using (var aes = Aes.Create()) {
                aes.Key = SceKey; aes.IV = SceIv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.None;
                using (var transform = aes.CreateDecryptor()) info = transform.TransformFinalBlock(info, 0, info.Length);
            }
            if (Part(info, 16, 16).Any(v => v != 0) || Part(info, 48, 16).Any(v => v != 0)) throw Invalid();
            var metadata = Ctr(Part(package, meta + 64, headerSize - meta - 64), Part(info, 0, 16), Part(info, 32, 16));
            int sections = checked((int)Big(metadata, 12, 4)), keys = checked((int)Big(metadata, 16, 4));
            if (sections < 3 || sections > 128 || keys < 0 || keys > 4096) throw Invalid();
            int keyStart = 32 + sections * 48;
            if (keyStart + keys * 16 > metadata.Length) throw Invalid();
            int section = 32 + 2 * 48;
            var data = Part(package, checked((long)Big(metadata, section, 8)), checked((long)Big(metadata, section + 8, 8)));
            uint encrypted = (uint)Big(metadata, section + 32, 4), compressed = (uint)Big(metadata, section + 44, 4);
            if (encrypted == 3) {
                int key = checked((int)Big(metadata, section + 36, 4)), iv = checked((int)Big(metadata, section + 40, 4));
                if (key >= keys || iv >= keys) throw Invalid();
                data = Ctr(data, Part(metadata, keyStart + key * 16, 16), Part(metadata, keyStart + iv * 16, 16));
            } else if (encrypted != 1) throw Invalid();
            if (compressed == 2) return Inflate(data);
            if (compressed != 1) throw Invalid();
            return data;
        }
        public static byte[] ExtractAudio(string path, RequiredFile expected, Action<string> status)
        {
            try { return ExtractAudioCore(path, expected, status); }
            catch (OverflowException) { throw Invalid(); }
            catch (CryptographicException) { throw Invalid(); }
        }
        private static byte[] ExtractAudioCore(string path, RequiredFile expected, Action<string> status)
        {
            status("Verifying the official PS3 firmware package…");
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                if (file.Length < 48 || file.Length > 512L * 1024 * 1024) throw Invalid();
                var header = Read(file, 0, 48, 48);
                if (Encoding.ASCII.GetString(header, 0, 8) != "SCEUF\0\0\0") throw Invalid();
                int count = checked((int)Big(header, 24, 8));
                long headerSize = checked((long)Big(header, 32, 8)), dataSize = checked((long)Big(header, 40, 8));
                if (count < 1 || count > 256 || headerSize < 48 + count * 64 || headerSize > file.Length || dataSize < 0 || dataSize > file.Length - headerSize) throw Invalid();
                var table = Read(file, 48, count * 64, 256 * 64);
                long updateOffset = -1, updateSize = 0;
                var ids = new HashSet<ulong>();
                for (int i = 0; i < count; i++) {
                    ulong id = Big(table, i * 32, 8);
                    long offset = checked((long)Big(table, i * 32 + 8, 8)), size = checked((long)Big(table, i * 32 + 16, 8));
                    if (!ids.Add(id) || Big(table, count * 32 + i * 32, 8) != (ulong)i || offset < headerSize || size < 0 || offset > file.Length - size) throw Invalid();
                    byte[] actual;
                    using (var slice = new Slice(file, offset, size)) using (var hmac = new HMACSHA1(PupKey)) actual = hmac.ComputeHash(slice);
                    if (!actual.SequenceEqual(Part(table, count * 32 + i * 32 + 8, 20))) throw Invalid();
                    if (id == 0x300) { updateOffset = offset; updateSize = size; }
                }
                if (updateOffset < 0) throw Invalid();
                status("Extracting the PS3 audio module…");
                using (var update = new Slice(file, updateOffset, updateSize)) {
                    foreach (var entry in Tar(update).Where(e => e.Name.StartsWith("dev_flash_", StringComparison.Ordinal))) {
                        var flash = FlashArchive(Read(update, entry.Offset, entry.Size, MaxSection));
                        using (var archive = new MemoryStream(flash, false)) {
                            foreach (var item in Tar(archive)) if (item.Name == "dev_flash/sys/external/flashATRAC.pic" || item.Name == "sys/external/flashATRAC.pic") {
                                var audio = Read(archive, item.Offset, item.Size, 1024 * 1024);
                                using (var sha = SHA256.Create()) {
                                    string hash = BitConverter.ToString(sha.ComputeHash(audio)).Replace("-", "").ToLowerInvariant();
                                    if (audio.LongLength != expected.size || !String.Equals(hash, expected.sha256, StringComparison.OrdinalIgnoreCase))
                                        throw new InvalidDataException("This firmware does not contain the supported audio module.");
                                }
                                return audio;
                            }
                        }
                    }
                }
            }
            throw new InvalidDataException("The PS3 audio module was not found in this firmware.");
        }
    }
}
