namespace ValennaBattle
{
    public static class LucioPalette
    {
        public static void SoftenRed(byte[] bgra, float opacityReduction)
        {
            for (int i = 0; i < bgra.Length; i += 4)
            {
                if (bgra[i + 3] == 0) continue;

                int red = bgra[i + 2];
                int green = bgra[i + 1];
                int blue = bgra[i];
                // 金白刃面与白色星芒的红绿差很小，保留其色值和亮度。
                float bias = (red - green) / System.Math.Max(red, 59f);
                float amount = System.Math.Max(0f, System.Math.Min(1f, (bias - 0.18f) / 0.40f));
                if (amount == 0f) continue;

                amount *= amount * (3f - 2f * amount);
                float blend = amount * 0.70f;
                float roseGreen = red * 0.74f;
                float roseBlue = red * 0.70f;
                bgra[i + 1] = (byte)(green + (System.Math.Max(roseGreen, green) - green) * blend);
                bgra[i] = (byte)(blue + (System.Math.Max(roseBlue, blue) - blue) * blend);
                bgra[i + 3] = (byte)(bgra[i + 3] * (1f - opacityReduction * amount));
            }
        }
    }
}
