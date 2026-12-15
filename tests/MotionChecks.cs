using System;
namespace MaryBladeForge
{
    internal static class MotionChecks
    {
        private static int checks;
        private static void Need(bool v) { if (!v) throw new InvalidOperationException("Check " + (checks + 1)); checks++; }
        private static void Main()
        {
            Need(SeaxPose.Duration(false) < SeaxPose.Duration(true));
            foreach (var heavy in new[]{false, true})
            {
                var duration=SeaxPose.Duration(heavy);
                Need(SeaxPose.Evaluate(heavy,0).Roll==0);
                Need(SeaxPose.Evaluate(heavy,-.2).Tilt==0);
                Need(SeaxPose.Evaluate(heavy,double.NaN).Roll==0);
                Need(SeaxPose.Evaluate(heavy,double.PositiveInfinity).Roll==0);
                Need(SeaxPose.Evaluate(heavy,duration).Roll==0);
                Need(SeaxPose.Evaluate(heavy,duration+.01).Tilt==0);
                bool backward=false, forward=false;
                for(int i=0;i<=1000;i++)
                {
                    var p=SeaxPose.Evaluate(heavy,duration*i/1000);
                    Need(p.T>=0 && p.T<=1);
                    Need(Math.Abs(p.Roll)<7 && Math.Abs(p.Tilt)<3);
                    backward|=p.Roll<-.1;forward|=p.Roll>.1;
                }
                Need(backward && forward);
            }
            Console.WriteLine(checks+" bounded visual timing assertions");
        }
    }
}
