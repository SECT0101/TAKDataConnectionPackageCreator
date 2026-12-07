// Minimal ZIP writer and reader for .NET Framework 4.0 (no System.IO.Compression.ZipArchive).
// Writes standard deflated entries with UTF-8 names; reads stored and deflated entries.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Tdcpc
{
    public static class Crc32
    {
        static readonly uint[] Table = MakeTable();

        static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[i] = c;
            }
            return t;
        }

        public static uint Step(uint c, byte b) { return Table[(c ^ b) & 0xFF] ^ (c >> 8); }

        public static uint Compute(byte[] data)
        {
            uint c = 0xFFFFFFFFu;
            foreach (byte b in data) c = Table[(c ^ b) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }
    }

    public sealed class ZipWriter : IDisposable
    {
        sealed class Entry
        {
            public byte[] Name;
            public uint Crc, CompSize, Size, Offset;
            public ushort Method, Time, Date;
        }

        readonly Stream output;
        readonly List<Entry> entries = new List<Entry>();
        readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool finished;

        public ZipWriter(Stream output) { this.output = output; }

        public bool Contains(string name) { return names.Contains(name); }

        public void Add(string name, byte[] data)
        {
            name = name.Replace('\\', '/');
            if (!names.Add(name)) throw new InvalidOperationException("Duplicate zip entry: " + name);

            byte[] comp;
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, CompressionMode.Compress, true))
                    ds.Write(data, 0, data.Length);
                comp = ms.ToArray();
            }
            ushort method = 8;
            if (comp.Length >= data.Length) { comp = data; method = 0; }

            DateTime now = DateTime.Now;
            var e = new Entry
            {
                Name = Encoding.UTF8.GetBytes(name),
                Crc = Crc32.Compute(data),
                CompSize = (uint)comp.Length,
                Size = (uint)data.Length,
                Offset = (uint)output.Position,
                Method = method,
                Time = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2)),
                Date = (ushort)(((now.Year - 1980) << 9) | (now.Month << 5) | now.Day),
            };
            var w = new BinaryWriter(output);
            w.Write(0x04034b50u);
            w.Write((ushort)20);          // version needed
            w.Write((ushort)0x0800);      // flags: UTF-8 names
            w.Write(e.Method);
            w.Write(e.Time);
            w.Write(e.Date);
            w.Write(e.Crc);
            w.Write(e.CompSize);
            w.Write(e.Size);
            w.Write((ushort)e.Name.Length);
            w.Write((ushort)0);
            w.Write(e.Name);
            w.Write(comp);
            w.Flush();
            entries.Add(e);
        }

        /// <summary>Streams a file from disk into the zip (for large map files). Output must be seekable.</summary>
        public void AddFile(string name, string path)
        {
            var info = new FileInfo(path);
            if (info.Length < 16 * 1024 * 1024) { Add(name, File.ReadAllBytes(path)); return; }
            if (info.Length > uint.MaxValue - 1) throw new InvalidOperationException(Path.GetFileName(path) + " is larger than 4 GB, which a data package cannot hold.");

            name = name.Replace('\\', '/');
            if (!names.Add(name)) throw new InvalidOperationException("Duplicate zip entry: " + name);
            DateTime now = DateTime.Now;
            var e = new Entry
            {
                Name = Encoding.UTF8.GetBytes(name),
                Offset = (uint)output.Position,
                Method = 8,
                Size = (uint)info.Length,
                Time = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2)),
                Date = (ushort)(((now.Year - 1980) << 9) | (now.Month << 5) | now.Day),
            };
            var w = new BinaryWriter(output);
            w.Write(0x04034b50u); w.Write((ushort)20); w.Write((ushort)0x0800); w.Write(e.Method);
            w.Write(e.Time); w.Write(e.Date);
            long crcPos = output.Position;
            w.Write(0u); w.Write(0u); w.Write(e.Size);
            w.Write((ushort)e.Name.Length); w.Write((ushort)0); w.Write(e.Name);
            w.Flush();
            long dataStart = output.Position;

            uint crc = 0xFFFFFFFFu;
            using (var src = File.OpenRead(path))
            using (var ds = new DeflateStream(new NonClosing(output), CompressionMode.Compress, true))
            {
                byte[] buf = new byte[1 << 20];
                int r;
                while ((r = src.Read(buf, 0, buf.Length)) > 0)
                {
                    for (int i = 0; i < r; i++) crc = Crc32.Step(crc, buf[i]);
                    ds.Write(buf, 0, r);
                }
            }
            long end = output.Position;
            if (end - dataStart > uint.MaxValue - 1) throw new InvalidOperationException("Data package is too large (over 4 GB).");
            e.Crc = crc ^ 0xFFFFFFFFu;
            e.CompSize = (uint)(end - dataStart);
            output.Position = crcPos;
            w.Write(e.Crc); w.Write(e.CompSize);
            w.Flush();
            output.Position = end;
            entries.Add(e);
        }

        sealed class NonClosing : Stream
        {
            readonly Stream s;
            public NonClosing(Stream s) { this.s = s; }
            public override bool CanRead { get { return false; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return true; } }
            public override long Length { get { return s.Length; } }
            public override long Position { get { return s.Position; } set { throw new NotSupportedException(); } }
            public override void Flush() { s.Flush(); }
            public override int Read(byte[] b, int o, int c) { throw new NotSupportedException(); }
            public override long Seek(long o, SeekOrigin so) { throw new NotSupportedException(); }
            public override void SetLength(long v) { throw new NotSupportedException(); }
            public override void Write(byte[] b, int o, int c) { s.Write(b, o, c); }
        }

        public void Finish()
        {
            if (finished) return;
            finished = true;
            var w = new BinaryWriter(output);
            uint cdStart = (uint)output.Position;
            foreach (var e in entries)
            {
                w.Write(0x02014b50u);
                w.Write((ushort)20);      // version made by
                w.Write((ushort)20);
                w.Write((ushort)0x0800);
                w.Write(e.Method);
                w.Write(e.Time);
                w.Write(e.Date);
                w.Write(e.Crc);
                w.Write(e.CompSize);
                w.Write(e.Size);
                w.Write((ushort)e.Name.Length);
                w.Write((ushort)0);       // extra
                w.Write((ushort)0);       // comment
                w.Write((ushort)0);       // disk
                w.Write((ushort)0);       // internal attrs
                w.Write(0u);              // external attrs
                w.Write(e.Offset);
                w.Write(e.Name);
            }
            uint cdSize = (uint)output.Position - cdStart;
            w.Write(0x06054b50u);
            w.Write((ushort)0);
            w.Write((ushort)0);
            w.Write((ushort)entries.Count);
            w.Write((ushort)entries.Count);
            w.Write(cdSize);
            w.Write(cdStart);
            w.Write((ushort)0);
            w.Flush();
        }

        public void Dispose() { Finish(); }
    }

    public static class ZipReader
    {
        /// <summary>Reads every file entry of a zip into memory (name -> bytes, in order).</summary>
        public static List<KeyValuePair<string, byte[]>> ReadAll(string path)
        {
            byte[] buf = File.ReadAllBytes(path);
            int eocd = -1;
            for (int i = buf.Length - 22; i >= Math.Max(0, buf.Length - 65557); i--)
                if (BitConverter.ToUInt32(buf, i) == 0x06054b50u) { eocd = i; break; }
            if (eocd < 0) throw new InvalidDataException("Not a zip file (no end-of-directory record).");

            int count = BitConverter.ToUInt16(buf, eocd + 10);
            int cd = (int)BitConverter.ToUInt32(buf, eocd + 16);
            var result = new List<KeyValuePair<string, byte[]>>();
            for (int n = 0; n < count; n++)
            {
                if (BitConverter.ToUInt32(buf, cd) != 0x02014b50u) throw new InvalidDataException("Bad zip directory.");
                ushort flags = BitConverter.ToUInt16(buf, cd + 8);
                ushort method = BitConverter.ToUInt16(buf, cd + 10);
                int compSize = (int)BitConverter.ToUInt32(buf, cd + 20);
                int size = (int)BitConverter.ToUInt32(buf, cd + 24);
                int nameLen = BitConverter.ToUInt16(buf, cd + 28);
                int extraLen = BitConverter.ToUInt16(buf, cd + 30);
                int commentLen = BitConverter.ToUInt16(buf, cd + 32);
                int local = (int)BitConverter.ToUInt32(buf, cd + 42);
                Encoding enc = (flags & 0x0800) != 0 ? Encoding.UTF8 : Encoding.GetEncoding(437);
                string name = enc.GetString(buf, cd + 46, nameLen).Replace('\\', '/');
                cd += 46 + nameLen + extraLen + commentLen;
                if (name.EndsWith("/")) continue;
                if ((flags & 1) != 0) throw new InvalidDataException("Encrypted zip entries are not supported: " + name);

                int lNameLen = BitConverter.ToUInt16(buf, local + 26);
                int lExtraLen = BitConverter.ToUInt16(buf, local + 28);
                int dataStart = local + 30 + lNameLen + lExtraLen;
                byte[] data;
                if (method == 0)
                {
                    data = new byte[size];
                    Array.Copy(buf, dataStart, data, 0, size);
                }
                else if (method == 8)
                {
                    using (var ms = new MemoryStream(buf, dataStart, compSize))
                    using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                    using (var outMs = new MemoryStream(Math.Max(size, 16)))
                    {
                        byte[] tmp = new byte[65536];
                        int r;
                        while ((r = ds.Read(tmp, 0, tmp.Length)) > 0) outMs.Write(tmp, 0, r);
                        data = outMs.ToArray();
                    }
                }
                else throw new InvalidDataException("Unsupported compression in " + name + " (method " + method + ").");
                result.Add(new KeyValuePair<string, byte[]>(name, data));
            }
            return result;
        }
    }
}
