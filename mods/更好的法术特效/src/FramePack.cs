using System;
using System.IO;
using System.IO.Compression;

namespace BetterSpellVfx
{
    // 一个实例只保留帧偏移和一个输入缓冲。多目标共用解码结果。
    internal sealed class FramePack : IDisposable
    {
        readonly FileStream stream;
        readonly int[] offsets;
        readonly byte[] packed;
        internal readonly int Id, Width, Height, Frames, Peak, Rate, Depth;
        internal int Size => Width * Height * 4;
        internal FramePack(string file, int id)
        {
            stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 8192);
            try {
                using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, true);
                if (reader.ReadUInt32() != 0x32565342 || (Id = reader.ReadInt32()) != id)
                    throw new InvalidDataException("帧包标识 " + id);
                Width = reader.ReadInt32();
                Height = reader.ReadInt32();
                Frames = reader.ReadInt32();
                Peak = reader.ReadInt32();
                Rate = reader.ReadInt32();
                Depth = reader.ReadInt32();
                if (Frames < 1 || Frames > 900 || Peak < 0 || Peak >= Frames ||
                    !(Depth == 2 && Rate == 60 && Width == 832 && Height == 468 ||
                      Depth == 1 && Rate == 30 && Width == 320 && Height == 320 && Frames == 60))
                    throw new InvalidDataException("帧包尺寸或时钟 " + id);
                offsets = new int[Frames * Depth + 1];
                int max = 0;
                for (int i = 0; i < offsets.Length; ++i) {
                    int at = offsets[i] = reader.ReadInt32();
                    if (i == 0 && at != 32 + offsets.Length * 4 ||
                        i > 0 && (at < offsets[i - 1] || at - offsets[i - 1] > Size + 8192))
                        throw new InvalidDataException("图层索引 " + id);
                    if (i > 0) max = Math.Max(max, at - offsets[i - 1]);
                }
                if (offsets[offsets.Length - 1] != stream.Length || max == 0)
                    throw new InvalidDataException("帧包不完整 " + id);
                packed = new byte[max];
            }
            catch { stream.Dispose(); throw; }
        }
        internal bool Decode(int frame, int layer, byte[] dest)
        {
            if ((uint)frame >= Frames || (uint)layer >= Depth || dest.Length != Size) throw new ArgumentException();
            int slot = frame * Depth + layer, start = offsets[slot], n = offsets[slot + 1] - start;
            if (n == 0) return false;
            if (stream.Position != start) stream.Position = start;
            Fill(stream, packed, n);
            using var block = new MemoryStream(packed, 0, n, false);
            using var inflater = new DeflateStream(block, CompressionMode.Decompress);
            Fill(inflater, dest, Size);
            return true;
        }
        static void Fill(Stream src, byte[] data, int size)
        {
            for (int i = 0; i < size;) {
                int read = src.Read(data, i, size - i);
                if (read == 0) throw new EndOfStreamException("透明帧数据截断");
                i += read;
            }
        }
        public void Dispose() => stream.Dispose();
    }
}
