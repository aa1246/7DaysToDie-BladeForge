using System;

namespace MaryBladeForge
{
    // In-game prop albedo only: no light emission and no gameplay properties.
    // Basis waves are built once per map; the pixel loop has no trigonometry.
    internal static class BladeSurfaceArt
    {
        internal const int Size=256;
        internal static byte[] Albedo(int blade,int part,float metal,byte r,byte g,byte b)
        {
            var pixels=new byte[Size*Size*4];
            double phase=(blade*17+part*7)*.28317;
            double tau=2*Math.PI;
            var brush=new double[Size];
            var longWave=new double[Size];
            var shortWave=new double[Size];
            var patina=new double[Size];
            bool steel=metal>=.44f;
            for(int i=0;i<Size;i++)
            {
                double x=tau*i/Size;
                brush[i]=Math.Sin((62+blade)*x+phase);
                longWave[i]=Math.Sin((11+part)*x+phase+1.1*Math.Sin(2*x));
                shortWave[i]=Math.Cos((26+blade)*x+phase);
                patina[i]=Math.Sin(2*x+Math.Cos(x*5+phase)*.7+phase);
            }
            for(int y=0;y<Size;y++)
            {
                int offset=(y/4)%9-4;
                for(int x=0;x<Size;x++)
                {
                    uint fine=Hash(unchecked((uint)(x*374761393+y*668265263+part*241271+blade*819283)));
                    uint coarse=Hash(unchecked((uint)((x/7)*334214467+(y/11)*51385211+part*307331+blade*667291)));
                    double grain=(fine&255)/255.0-.5;
                    var flow=patina[(x*3+y*2)&255]*patina[(x-2*y)&255];
                    double amount;
                    if(steel)
                    {
                        // Brushing crosses the direction of polish; oxidized patches sit darker.
                        double oxide=(coarse&31)==0?(-10.5-Math.Abs(flow)*7):0;
                        double microScratch=(fine&1023)<2?13:0;
                        double longitudinal=((fine>>12)&31)==0?(brush[x]*8):0;
                        amount=brush[(x+offset)&255]*2.8+longWave[(x+2*y)&255]*2.2+
                               grain*7.0+flow*(metal>.75f?9:6)+oxide+microScratch+longitudinal;
                    }
                    else
                    {
                        bool leather=(blade is 1 or 4 or 6 or 7)||part%2==0;
                        double fibre=longWave[(x+offset+(y/19))&255];
                        double weave=shortWave[(x+y)&255]*shortWave[(x-y)&255];
                        double pores=(fine&255)<9?-13:0;
                        double compression=patina[(x-y)&255]*(coarse&1);
                        amount=fibre*(leather?5:14)+weave*(leather?9:3)+flow*9+
                               grain*18+pores+compression*5;
                    }
                    double light=1.0+amount/255;
                    int i=(y*Size+x)*4;
                    pixels[i]=Channel(r,light);pixels[i+1]=Channel(g,light);pixels[i+2]=Channel(b,light);pixels[i+3]=255;
                }
            }
            return pixels;
        }
        static uint Hash(uint x)
        {
            x=(x^(x>>13))*1274126177u;
            return x^(x>>16);
        }
        static byte Channel(byte b,double l)=>(byte)Math.Clamp(Math.Round(b*l),0d,255d);
    }
}
