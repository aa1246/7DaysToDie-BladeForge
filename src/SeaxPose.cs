using System;

namespace MaryBladeForge
{
    // Visual-only offsets in the custom mesh's local plane. No sockets,
    // targets, damage windows or player/camera movement are authored here.
    internal static class SeaxPose
    {
        internal readonly struct Key
        {
            internal readonly double T, Roll, Tilt;
            internal Key(double t, double roll, double tilt) { T = t; Roll = roll; Tilt = tilt; }
        }

        private static readonly Key[] Light = {
            new Key(0, 0, 0), new Key(.20, -1.8, .6), new Key(.44, 3.8, -.9),
            new Key(.70, .9, -.3), new Key(1, 0, 0)
        };
        private static readonly Key[] Heavy = {
            new Key(0, 0, 0), new Key(.38, -4.2, 1.8), new Key(.60, 6.2, -2.2),
            new Key(.77, 3.1, -.8), new Key(1, 0, 0)
        };

        private static readonly Key[] TantoLight = {
            new Key(0, 0, 0), new Key(.18, -.8, .5), new Key(.37, 2.8, -1.1),
            new Key(.65, .45, -.2), new Key(1, 0, 0)
        };
        private static readonly Key[] TantoHeavy = {
            new Key(0, 0, 0), new Key(.31, -2.4, 1.3), new Key(.52, 5.0, -2.0),
            new Key(.76, 1.1, -.35), new Key(1, 0, 0)
        };

        private static readonly Key[] ClearingLight = {
            new Key(0, 0, 0), new Key(.24, -2.0, .9), new Key(.46, 4.1, -1.4),
            new Key(.77, 1.0, -.4), new Key(1, 0, 0)
        };
        private static readonly Key[] ClearingHeavy = {
            new Key(0, 0, 0), new Key(.41, -4.8, 2.1), new Key(.64, 6.5, -2.4),
            new Key(.84, 2.0, -.6), new Key(1, 0, 0)
        };

        private static readonly Key[] BowieLight = {
            new Key(0, 0, 0), new Key(.15, -1.2, 1.1), new Key(.39, 3.7, -1.3),
            new Key(.68, 1.7, -.5), new Key(1, 0, 0)
        };
        private static readonly Key[] BowieHeavy = {
            new Key(0, 0, 0), new Key(.29, -3.9, 2.2), new Key(.51, 5.7, -2.6),
            new Key(.76, 1.9, -.8), new Key(1, 0, 0)
        };

        private static readonly Key[] KukriLight = {
            new Key(0, 0, 0), new Key(.23, -2.4, .9), new Key(.48, 4.2, -1.3),
            new Key(.75, 1.4, -.5), new Key(1, 0, 0)
        };
        private static readonly Key[] KukriHeavy = {
            new Key(0, 0, 0), new Key(.39, -5.2, 2.4), new Key(.61, 6.6, -2.6),
            new Key(.86, 2.7, -.9), new Key(1, 0, 0)
        };

        private static readonly Key[] TangLight = {
            new Key(0, 0, 0), new Key(.19, -1.5, .6), new Key(.44, 3.0, -.9),
            new Key(.72, .7, -.3), new Key(1, 0, 0)
        };
        private static readonly Key[] TangHeavy = {
            new Key(0, 0, 0), new Key(.27, -3.2, 1.4), new Key(.47, 5.8, -1.9),
            new Key(.64, 2.6, -.5), new Key(.78, 3.3, -.9), new Key(1, 0, 0)
        };

        // Arcback rolls through the cut and sweeps back past neutral.
        private static readonly Key[] ArcbackLight = {
            new Key(0, 0, 0), new Key(.16, -1.6, .8), new Key(.41, 4.0, -1.5),
            new Key(.63, 2.4, -.4), new Key(.84, -.35, .2), new Key(1, 0, 0)
        };
        private static readonly Key[] ArcbackHeavy = {
            new Key(0, 0, 0), new Key(.32, -4.3, 1.7), new Key(.55, 6.0, -2.3),
            new Key(.71, 4.2, -1.1), new Key(.90, -.6, .25), new Key(1, 0, 0)
        };

        // Sawback has a short, distinct pull on the return stroke.
        private static readonly Key[] SawbackLight = {
            new Key(0, 0, 0), new Key(.22, -2.1, 1.2), new Key(.43, 3.5, -1.7),
            new Key(.62, -.95, .55), new Key(.78, .7, -.2), new Key(1, 0, 0)
        };
        private static readonly Key[] SawbackHeavy = {
            new Key(0, 0, 0), new Key(.34, -4.6, 2.3), new Key(.56, 5.5, -2.7),
            new Key(.73, -1.8, .9), new Key(.86, .8, -.35), new Key(1, 0, 0)
        };

        // Broadcleaver settles briefly at the bottom of a late, heavier chop.
        private static readonly Key[] BroadcleaverLight = {
            new Key(0, 0, 0), new Key(.30, -2.9, 1.4), new Key(.54, 4.8, -1.9),
            new Key(.68, 4.2, -1.7), new Key(.86, 1.0, -.25), new Key(1, 0, 0)
        };
        private static readonly Key[] BroadcleaverHeavy = {
            new Key(0, 0, 0), new Key(.45, -5.6, 2.5), new Key(.66, 6.8, -2.8),
            new Key(.75, 6.1, -2.3), new Key(.90, 1.5, -.4), new Key(1, 0, 0)
        };

        // Indexed by SeaxAppearance.Profile.Style. Preserve the original six
        // durations and the precedence of the optional flags in the old API.
        private static readonly Key[][] LightKeys = { Light, TantoLight, ClearingLight, BowieLight, KukriLight, TangLight, ArcbackLight, SawbackLight, BroadcleaverLight };
        private static readonly Key[][] HeavyKeys = { Heavy, TantoHeavy, ClearingHeavy, BowieHeavy, KukriHeavy, TangHeavy, ArcbackHeavy, SawbackHeavy, BroadcleaverHeavy };
        private static readonly double[] LightSeconds = { .29, .22, .34, .31, .39, .36, .33, .37, .42 };
        private static readonly double[] HeavySeconds = { .54, .43, .65, .57, .72, .63, .61, .69, .76 };

        internal static int Style(bool tanto, bool clearing, bool bowie, bool kukri, bool tang)
            => tang ? 5 : kukri ? 4 : bowie ? 3 : clearing ? 2 : tanto ? 1 : 0;

        internal static double Duration(bool heavy, bool tanto = false, bool clearing = false, bool bowie = false, bool kukri = false, bool tang = false)
            => Duration(heavy, Style(tanto, clearing, bowie, kukri, tang));

        internal static double Duration(bool heavy, int style)
            => (heavy ? HeavySeconds : LightSeconds)[style];

        internal static Key Evaluate(bool heavy, double elapsedSeconds, bool tanto = false, bool clearing = false, bool bowie = false, bool kukri = false, bool tang = false)
            => Evaluate(heavy, elapsedSeconds, Style(tanto, clearing, bowie, kukri, tang));

        internal static Key Evaluate(bool heavy, double elapsedSeconds, int style)
        {
            if (elapsedSeconds <= 0 || double.IsNaN(elapsedSeconds)) return new Key(0, 0, 0);
            double t = elapsedSeconds / Duration(heavy, style);
            if (t >= 1) return new Key(1, 0, 0);
            var keys = (heavy ? HeavyKeys : LightKeys)[style];
            for (int i = 1; i < keys.Length; i++)
            {
                var b = keys[i];
                if (t > b.T) continue;
                var a = keys[i - 1];
                double f = (t - a.T) / (b.T - a.T);
                f = f * f * (3 - 2 * f);
                return new Key(t, a.Roll + (b.Roll - a.Roll) * f, a.Tilt + (b.Tilt - a.Tilt) * f);
            }
            return new Key(1, 0, 0);
        }
    }
}
