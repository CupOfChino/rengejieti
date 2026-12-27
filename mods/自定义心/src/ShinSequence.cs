using System;
using System.IO;

namespace XinEditor
{
    // 独立于 Unity 的读取器。每帧两块紧邻、从下到上的预乘 RGBAHalf，按帧随机读。
    internal sealed class ShinSequence : IDisposable
    {
        internal const int Magic = 0x324E4853; // SHN2
        // 另附 10 帧常驻过渡。原始 0..179 仍可完整读取，循环时从 67 续播。
        internal const int Count = 180, Fps = 30, Fade = 10, BlendFrom = 57, RepeatFrom = BlendFrom + Fade;
        internal const float Ppu = 48f;
        internal const int RearWidth = 148, RearHeight = 218, RearX = 0, RearY = 107;
        internal const int FrontWidth = 62, FrontHeight = 144, FrontX = 2, FrontY = 81;
        internal readonly byte[] Rear = new byte[RearWidth * RearHeight * 8];
        internal readonly byte[] Front = new byte[FrontWidth * FrontHeight * 8];
        private readonly BinaryReader _reader;
        private int _frame = -1;

        internal ShinSequence(string path)
        {
            _reader = new BinaryReader(File.OpenRead(path));
            try
            {
                if (!BitConverter.IsLittleEndian || _reader.BaseStream.Length != 4L + (Count + Fade) * (Rear.Length + Front.Length)
                    || _reader.ReadInt32() != Magic) throw new InvalidDataException("心光格式或长度错误");
            }
            catch { Dispose(); throw; }
        }

        internal static int FrameAt(double seconds)
        {
            int tick = (int)(Math.Max(0, seconds) * Fps);
            return tick < Count ? tick : RepeatFrom + (tick - Count) % (Count - RepeatFrom);
        }

        internal bool Read(int frame, bool sustained = false)
        {
            if ((uint)frame >= Count) throw new ArgumentOutOfRangeException(nameof(frame));
            if (sustained && frame >= Count - Fade) frame += Fade;
            if (_frame == frame) return false;
            long at = 4L + frame * (Rear.Length + Front.Length);
            if (_reader.BaseStream.Position != at) _reader.BaseStream.Position = at;
            Fill(Rear);
            Fill(Front);
            _frame = frame;
            return true;
        }

        private void Fill(byte[] block)
        {
            for (int pos = 0; pos < block.Length;)
            {
                int read = _reader.Read(block, pos, block.Length - pos);
                if (read <= 0) throw new EndOfStreamException();
                pos += read;
            }
        }

        public void Dispose() { _reader.Dispose(); }
    }
}
