using System;

namespace ValennaBattle
{
    public static class IdleBreathPainter
    {
        public static byte[] Draw(byte[] pixels, int width, int height, int frame)
        {
            var breath = ValennaPoses.IdleBreathShift(frame);
            double phase = 2.0 * Math.PI * frame / ValennaPoses.IdleBreathFrames;
            var cape = (X: (float)(5.7 * Math.Sin(phase) - 0.65 * Math.Sin(2.0 * phase)),
                Y: (float)(-0.65 * (1.0 - Math.Cos(phase))));
            var output = (byte[])pixels.Clone();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool upperBody = y < 290;
                    var shift = upperBody ? breath : cape;
                    float weight = upperBody ? ValennaPoses.IdleBreathWeight(x, y) : CapeWeight(x, y);
                    if (weight <= 0f) continue;
                    float sourceX = x - shift.X * weight;
                    float sourceY = y - shift.Y * weight;
                    // 逆向采样两次修正，使图像和根据同一变形计算的锚点对齐。
                    for (int estimate = 0; estimate < 2; estimate++)
                    {
                        weight = upperBody ? ValennaPoses.IdleBreathWeight(sourceX, sourceY) : CapeWeight(sourceX, sourceY);
                        sourceX = x - shift.X * weight;
                        sourceY = y - shift.Y * weight;
                    }
                    Sample(pixels, width, height, sourceX, sourceY, output, (y * width + x) * 4);
                }
            }
            return output;
        }

        private static float CapeWeight(float x, float y)
        {
            // 原站姿像素坐标。腰部和刀鞘固定，外侧前襟随下摆摆动。
            if (x <= 106f || x >= 312f || y <= 296f || y >= 459f) return 0f;
            float drop = Smooth(296f, 424f, y);
            float edges = Smooth(106f, 130f, x) * (1f - Smooth(298f, 312f, x));
            // 右侧下摆向外斜抬，在靴子上沿之前收回形变。
            float hem = 454f - 0.42f * Math.Max(0f, x - 224f);
            float aboveBoots = 1f - Smooth(hem - 4f, hem + 5f, y);
            float fullness = 0.42f + 0.58f * Smooth(150f, 260f, x);
            return drop * edges * aboveBoots * fullness;
        }

        private static float Smooth(float start, float end, float value)
        {
            float t = Math.Clamp((value - start) / (end - start), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static void Sample(byte[] pixels, int width, int height, float x, float y, byte[] output, int index)
        {
            int left = (int)Math.Floor(x);
            int top = (int)Math.Floor(y);
            float horizontal = x - left;
            float vertical = y - top;
            // 按预乘 Alpha 混合，保住帽沿、发梢等半透明边缘的色彩。
            var sample = new Pixel();
            sample.Add(pixels, width, height, left, top, (1f - horizontal) * (1f - vertical));
            sample.Add(pixels, width, height, left + 1, top, horizontal * (1f - vertical));
            sample.Add(pixels, width, height, left, top + 1, (1f - horizontal) * vertical);
            sample.Add(pixels, width, height, left + 1, top + 1, horizontal * vertical);
            sample.Write(output, index);
        }

        private struct Pixel
        {
            private float _blue, _green, _red, _alpha;

            internal void Add(byte[] pixels, int width, int height, int x, int y, float weight)
            {
                if (x < 0 || x >= width || y < 0 || y >= height) return;
                int index = (y * width + x) * 4;
                float alpha = pixels[index + 3] * weight;
                _blue += pixels[index] * alpha;
                _green += pixels[index + 1] * alpha;
                _red += pixels[index + 2] * alpha;
                _alpha += alpha;
            }

            internal void Write(byte[] pixels, int index)
            {
                byte alpha = (byte)Math.Round(_alpha);
                pixels[index] = alpha == 0 ? (byte)0 : (byte)Math.Round(_blue / _alpha);
                pixels[index + 1] = alpha == 0 ? (byte)0 : (byte)Math.Round(_green / _alpha);
                pixels[index + 2] = alpha == 0 ? (byte)0 : (byte)Math.Round(_red / _alpha);
                pixels[index + 3] = alpha;
            }
        }
    }
}
