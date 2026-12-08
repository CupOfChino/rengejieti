using System;

namespace ValennaBattle
{
    public static class IdleBreathPainter
    {
        public static byte[] DrawLucio(byte[] pixels, int width, int height, int frame, bool ready)
        {
            double phase = 2.0 * Math.PI * frame / ValennaPoses.IdleBreathFrames;
            float breath = (float)(0.5 - 0.5 * Math.Cos(phase));
            float sway = (float)Math.Sin(phase) * (ready ? 0.55f : 0.8f);
            float dip = breath * (ready ? 3.5f : 5f);
            // 发梢稍晚于胸肩回摆，循环起点保留原画的发辫位置。
            float tailSwing = (float)(Math.Sin(phase - 0.55) + Math.Sin(0.55)) * (ready ? 2.1f : 1.8f);
            if (ready) pixels = PaintLucioBlade(pixels, width, height, breath, phase);
            byte[] output = (byte[])pixels.Clone();
            float hips = ready ? 207f : 223f;
            float legs = ready ? 306f : 331f;
            for (int y = 0; y < Math.Min(height, legs); y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float edge = Smooth(0f, 8f, x) * (1f - Smooth(width - 7f, width - 1f, x));
                    float sourceX = x;
                    float sourceY = y;
                    for (int estimate = 0; estimate < 2; estimate++)
                    {
                        float body = (1f - Smooth(hips, legs, sourceY)) * edge;
                        float tail = LucioTailWeight(sourceX, sourceY, ready) * edge;
                        sourceX = x - sway * body - tailSwing * tail;
                        sourceY = y - dip * body - 0.3f * tailSwing * tail;
                    }
                    if (sourceX == x && sourceY == y) continue;
                    Sample(pixels, width, height, sourceX, sourceY, output, (y * width + x) * 4);
                }
            }
            if (ready && frame != 0) SwayReadyPonytail(output, width, height, phase);
            return output;
        }

        // skill3_3：横刃下方的发束已与角色分开。沿透明间隙取出，回摆时仍从裤腿后面经过。
        private static void SwayReadyPonytail(byte[] body, int width, int height, double phase)
        {
            const int top = 189;
            int bottom = Math.Min(height, 312);
            var hair = new byte[body.Length];
            for (int y = top; y < bottom; y++)
            {
                float left = y < 210 ? 278f + 2f * (y - top) : Math.Max(320f, 313f + 0.62f * (y - 265));
                int first = Math.Min(width, (int)left);
                int pos = (y * width + first) * 4, count = (width - first) * 4;
                Buffer.BlockCopy(body, pos, hair, pos, count);
                Array.Clear(body, pos, count);
            }

            float shoulder = (float)Math.Sin(phase);
            float curl = (float)(Math.Sin(phase - 0.62) + Math.Sin(0.62));
            float lift = (float)(Math.Sin(phase - 1.12) + Math.Sin(1.12));
            var sample = new byte[4];
            for (int y = top; y < bottom; y++)
            for (int x = 272; x < width; x++)
            {
                float sourceX = x, sourceY = y;
                for (int pass = 0; pass < 3; pass++)
                {
                    float bend = Smooth(193f, 294f, sourceY);
                    float tip = bend * (1f - Smooth(336f, 395f, sourceX));
                    float swing = shoulder + (curl - shoulder) * (0.55f * bend + 0.45f * tip);
                    sourceX = x - bend * (11f * swing + 3.1f * tip * curl);
                    sourceY = y - bend * (3.7f * lift - 0.075f * (sourceX - 376f) * swing);
                }
                int pos = (y * width + x) * 4;
                if (body[pos + 3] == 255) continue;
                Sample(hair, width, height, sourceX, sourceY, sample, 0);
                if (sample[3] == 0) continue;
                var color = new Pixel();
                color.Add(body, width, height, x, y, 1f);
                color.Add(sample, 1, 1, 0, 0, 1f - body[pos + 3] / 255f);
                color.Write(body, pos);
            }
        }

        private static float LucioTailWeight(float x, float y, bool ready)
        {
            if (ready)
            {
                // 准备姿势沿用原有的轻微呼吸，横刃下方的摆动另外合成。
                return Smooth(319f, 353f, x) * Smooth(175f, 251f, y) *
                    (1f - Smooth(419f, 431f, x)) * (1f - Smooth(295f, 305f, y));
            }

            // 站姿的发辫被身体遮挡，右肩后方和左侧露出的发绺分别变形。
            float shoulder = Smooth(174f, 201f, x) * Smooth(140f, 168f, y) *
                (1f - Smooth(219f, 230f, x)) * (1f - Smooth(190f, 207f, y));
            float lowerTail = (1f - Smooth(37f, 56f, x)) * Smooth(234f, 265f, y) *
                (1f - Smooth(307f, 317f, y));
            return shoulder + lowerTail;
        }


        private static byte[] PaintLucioBlade(byte[] source, int width, int height, float breath, double phase)
        {
            var output = (byte[])source.Clone();
            float gleam = (float)(297f + 88f * Math.Sin(phase));
            // 横在胸前的刃线坐标取自 skill3_3，颜色沿用猎人的金白刀光。
            for (int x = 163; x < Math.Min(width, 436); x++)
            {
                float across = x - 161f;
                float edgeY = 198f - 0.145f * across - 0.00039f * across * across;
                float ends = Smooth(163f, 190f, x) * (1f - Smooth(420f, 435f, x));
                float sweep = 1f - Smooth(0f, 55f, Math.Abs(x - gleam));
                for (int y = Math.Max(0, (int)edgeY - 7); y < Math.Min(height, edgeY + 8); y++)
                {
                    float distance = Math.Abs(y - edgeY);
                    float halo = (1f - Smooth(0f, 7.5f, distance)) * (0.09f + 0.10f * breath);
                    float core = (1f - Smooth(0.6f, 2.8f, distance)) * (0.10f + 0.26f * breath + 0.20f * sweep);
                    float glow = (core + halo) * ends;
                    if (glow <= 0f) continue;

                    int i = (y * width + x) * 4;
                    float remaining = source[i + 3] / 255f * (1f - glow);
                    float alpha = remaining + glow;
                    output[i] = (byte)((source[i] * remaining + (138f + 68f * sweep) * glow) / alpha);
                    output[i + 1] = (byte)((source[i + 1] * remaining + (222f + 24f * sweep) * glow) / alpha);
                    output[i + 2] = (byte)((source[i + 2] * remaining + 255f * glow) / alpha);
                    output[i + 3] = (byte)Math.Round(255f * alpha);
                }
            }
            return output;
        }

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
