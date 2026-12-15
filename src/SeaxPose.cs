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

        internal static double Duration(bool heavy, bool tanto = false, bool clearing = false, bool bowie = false, bool kukri = false, bool tang = false)
            => tang ? (heavy ? .63 : .36) : kukri ? (heavy ? .72 : .39) : bowie ? (heavy ? .57 : .31) : clearing ? (heavy ? .65 : .34) : tanto ? (heavy ? .43 : .22) : (heavy ? .54 : .29);

        internal static Key Evaluate(bool heavy, double elapsedSeconds, bool tanto = false, bool clearing = false, bool bowie = false, bool kukri = false, bool tang = false)
        {
            if (elapsedSeconds <= 0 || double.IsNaN(elapsedSeconds)) return new Key(0, 0, 0);
            double t = elapsedSeconds / Duration(heavy, tanto, clearing, bowie, kukri, tang);
            if (t >= 1) return new Key(1, 0, 0);
            var keys = tang ? (heavy ? TangHeavy : TangLight) : kukri ? (heavy ? KukriHeavy : KukriLight) : bowie ? (heavy ? BowieHeavy : BowieLight) : clearing ? (heavy ? ClearingHeavy : ClearingLight) : tanto ? (heavy ? TantoHeavy : TantoLight) : (heavy ? Heavy : Light);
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
