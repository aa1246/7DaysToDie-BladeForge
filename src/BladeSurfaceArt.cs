using System;

namespace MaryBladeForge
{
    // Original, deterministic game artwork. Independent surface textures
    // for brushed steel, forged faces and natural grip materials.
    internal static class BladeSurfaceArt
    {
        internal const int Size=128;
        internal static byte[] Albedo(int blade,int part,float metal,byte r,byte g,byte b)
        {
            var pixels=new byte[Size*Size*4];
            bool steel=metal>=.45f;
            double tau=2*Math.PI;
            double phase=(blade*17+part*7)*.28317;
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
            {
                double u=tau*x/Size,v=tau*y/Size;
                uint seed=unchecked((uint)(x*374761393+y*668265263+part*241271+blade*819283));
                seed=(seed^(seed>>13))*1274126177u;
                double n=(seed&255)/255.0-.5;
                double light;
                if(steel)
                {
                    double brush=Math.Sin((48+part*3)*u+Math.Sin(v*2+phase)*.85+phase);
                    double bloom=Math.Sin(3*u+2*v+phase)*Math.Cos(4*v-u-phase);
                    double wear=(seed&1023)==0?10:0;
                    light=1.0+(brush*6+bloom*9+n*11+wear)/255;
                }
                else
                {
                    // Alternate straight-grained wood, dark stippled wrap
                    // and modest woven grip marks across the six profiles.
                    double grain=Math.Sin((17+blade)*u+Math.Sin(4*v+phase)*1.4);
                    double weave=Math.Cos(24*u+phase)*Math.Cos((16+part*2)*v);
                    double flow=Math.Sin(4*u+2*v+phase);
                    light=1.0+(grain*(blade%2==0?14:5)+weave*(blade%2==0?5:13)+flow*11+n*17)/255;
                }
                int i=(y*Size+x)*4;
                pixels[i]=Channel(r,light);pixels[i+1]=Channel(g,light);
                pixels[i+2]=Channel(b,light);pixels[i+3]=255;
            }
            return pixels;
        }
        static byte Channel(byte baseValue,double ratio)=>(byte)Math.Clamp(Math.Round(baseValue*ratio),0d,255d);
    }
}
