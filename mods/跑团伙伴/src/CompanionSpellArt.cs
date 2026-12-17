using System;

namespace TableCompanions
{
    internal enum SpellMark { Vault, Shield, Ring, Star, Mist, Flash }

    // Rasterize the same marks for the battle renderer and the standalone preview.
    internal static class CompanionSpellArt
    {
        internal static int[] Draw(SpellMark mark, int width, int height)
        {
            var pixels = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                double v = (y + .5) / height;
                for (int x = 0; x < width; x++)
                {
                    double u = (x + .5) / width;
                    double alpha = Opacity(mark, u, v);
                    pixels[y * width + x] = ((int)Math.Round(255 * Unit(alpha)) << 24) | 0xffffff;
                }
            }
            return pixels;
        }

        internal static float DurabilityLight(int remaining, int capacity)
        {
            return (float)Unit((double)remaining / capacity);
        }

        private static double Opacity(SpellMark mark, double u, double v)
        {
            double x = u * 2 - 1, y = v * 2 - 1;
            double radius = Math.Sqrt(x * x + y * y);
            double angle = Math.Atan2(y, x);
            switch (mark)
            {
                case SpellMark.Vault:
                    double h = (v - .06) / .86;
                    double arc = Math.Sqrt(x * x / .83 + h * h);
                    double span = Math.Atan2(h, x / .91);
                    double horizon = Ramp(0, .09, v) * (1 - Ramp(.92, 1, v));
                    double ribs = Line(Math.Sin(span * 8), .046) * Ramp(.53, .86, arc) * (1 - Ramp(.95, 1, arc));
                    double seals = Line(arc - .86, .018) * Ramp(.72, .98, Math.Cos(span * 34));
                    return horizon * (.67 * Line(arc - .977, .016) + .38 * Line(arc - .912, .022) +
                        .23 * Line(arc - .983, .079) + .18 * seals + .11 * ribs + .10 * (1 - Ramp(.84, 1, arc)));
                case SpellMark.Shield:
                    return ShieldOpacity(Math.Abs(x), y);
                case SpellMark.Ring:
                    double ticks = Ramp(.69, 1, Math.Cos(angle * 24)) * Line(radius - .83, .046);
                    double diamonds = Ramp(.77, 1, Math.Cos(angle * 4)) * Line(radius - .71, .068);
                    return .56 * Line(radius - .92, .020) + .26 * Line(radius - .71, .026) +
                        .40 * ticks + .36 * diamonds + .19 * Line(radius - .91, .084);
                case SpellMark.Star:
                    double cross = Math.Exp(-36 * Math.Abs(x) - 4.8 * Math.Abs(y)) +
                        Math.Exp(-36 * Math.Abs(y) - 4.8 * Math.Abs(x));
                    return (1 - Ramp(.57, 1, radius)) *
                        (.85 * Math.Exp(-24 * radius * radius) + .80 * cross + .25 * Math.Exp(-5.8 * radius * radius));
                case SpellMark.Mist:
                    double wave = y - (.23 * Math.Sin(5.7 * x) + .10 * Math.Cos(11 * x));
                    double veil = Math.Exp(-9 * wave * wave) * (.64 + .18 * Math.Cos(16 * x + 2 * y));
                    return (1 - Ramp(.52, 1, Math.Abs(x))) * (1 - Ramp(.60, 1, Math.Abs(y))) *
                        (veil + .21 * Math.Exp(-20 * Math.Pow(wave + .30, 2)));
                case SpellMark.Flash:
                    double reach = Math.Sqrt(u * u + y * y);
                    double heading = Math.Abs(Math.Atan2(y, u));
                    double fan = (1 - Ramp(.71, .78, heading)) * (1 - Ramp(.90, 1, reach));
                    double spokes = Ramp(.58, .98, Math.Cos(heading * 18.2)) * Ramp(.06, .41, reach);
                    return fan * (.71 + .22 * (1 - Ramp(.12, .69, heading)) + .09 * spokes + .14 * Line(reach - .86, .07));
                default:
                    return 0;
            }
        }

        private static double ShieldOpacity(double x, double y)
        {
            // Two open brackets with a bright lip and a quieter inner reflection.
            double outer = .85 - .39 * y * y;
            double inner = outer - .105;
            double taper = 1 - Ramp(.58, .94, Math.Abs(y));
            return taper * (.66 * Line(x - outer, .026) + .19 * Line(x - outer, .089) +
                .30 * Line(x - inner, .030) + .13 * Line(x - inner, .091));
        }

        private static double Unit(double value) => Math.Min(1, Math.Max(0, value));

        private static double Ramp(double from, double to, double value)
        {
            double t = Unit((value - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        private static double Line(double distance, double halfWidth)
        {
            return 1 - Ramp(halfWidth * .22, halfWidth, Math.Abs(distance));
        }
    }
}
