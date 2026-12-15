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

        internal static double Duration(bool heavy, bool tanto = false)
            => tanto ? (heavy ? .43 : .22) : (heavy ? .54 : .29);

        internal static Key Evaluate(bool heavy, double elapsedSeconds, bool tanto = false)
        {
            if (elapsedSeconds <= 0 || double.IsNaN(elapsedSeconds)) return new Key(0, 0, 0);
            double t = elapsedSeconds / Duration(heavy, tanto);
            if (t >= 1) return new Key(1, 0, 0);
            var keys = tanto ? (heavy ? TantoHeavy : TantoLight) : (heavy ? Heavy : Light);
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
