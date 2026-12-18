using System;

namespace MaryBladeForge
{
    // Original game-prop surface recipes. Albedo, tangent normals and packed
    // metallic/smoothness are separate maps; the latter two are read as linear.
    internal static class BladeSurfaceArt
    {
        internal const int Size=256;
        internal const int DetailSize=128;
        internal static byte[] Albedo(int blade,int part,float metal,byte r,byte g,byte b)
        {
            var dst=new byte[Size*Size*4];
            bool organic=Organic(blade,part,metal);
            double phase=(blade*21+part*11)*.3476;
            for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
            {
                double u=x/(double)Size,v=y/(double)Size;
                double grain=Grain(blade,part,u,v,organic);
                double oxide=Noise(x/9,y/13,blade,part);
                bool wood=organic&& (blade is 0 or 3 or 4 or 6 or 8);
                double a=grain*(wood?.15:organic?.095:.072)+(oxide-.5)*.044;
                double gold=part==0?Inlay(blade,u,v):part==3?GripInlay(blade,u,v):part==5?GuardEtch(blade,u,v):0;
                var i=(y*Size+x)*4;
                dst[i]=AlbedoChannel(r,a,gold,163);
                dst[i+1]=AlbedoChannel(g,a,gold,111);
                dst[i+2]=AlbedoChannel(b,a,gold,57);
                dst[i+3]=255;
            }
            return dst;
        }
        internal static byte[] Normal(int blade,int part,float metal)
        {
            var dst=new byte[DetailSize*DetailSize*4];
            bool organic=Organic(blade,part,metal);
            for(int y=0;y<DetailSize;y++)for(int x=0;x<DetailSize;x++)
            {
                double u=x/(double)DetailSize,v=y/(double)DetailSize;
                double h=1.0/DetailSize;
                double fx=(Height(blade,part,u-h,v,organic)-Height(blade,part,u+h,v,organic))*.46;
                double fy=(Height(blade,part,u,v-h,organic)-Height(blade,part,u,v+h,organic))*.46;
                double k=1/Math.Sqrt(1+fx*fx+fy*fy);
                int i=(y*DetailSize+x)*4;
                dst[i]=Byte((1+fx*k)*127.5);
                dst[i+1]=Byte((1+fy*k)*127.5);
                dst[i+2]=Byte((1+k)*127.5);
                dst[i+3]=255;
            }
            return dst;
        }
        internal static byte[] Finish(int blade,int part,float metal,float rough)
        {
            var dst=new byte[DetailSize*DetailSize*4];
            bool organic=Organic(blade,part,metal);
            for(int y=0;y<DetailSize;y++)for(int x=0;x<DetailSize;x++)
            {
                double u=x/(double)DetailSize,v=y/(double)DetailSize;
                double patina=Noise(x/13,y/9,blade,part);
                double g=part==0?Inlay(blade,u,v):0;
                double m=organic?.02:Math.Clamp(metal*.69+(patina-.5)*.15+g*.3,.04,.91);
                double smooth=Math.Clamp(1-rough-(patina-.5)*.20+g*.12,.15,.86);
                int i=(y*DetailSize+x)*4;
                dst[i]=Byte(255*m);dst[i+1]=0;dst[i+2]=0;dst[i+3]=Byte(255*smooth);
            }
            return dst;
        }
        static bool Organic(int blade,int part,float metal)=>part==3||part==4||(part==6&&blade>=6)||metal<.20f;
        static double Height(int blade,int part,double u,double v,bool organic)
        {
            double grain=Grain(blade,part,u,v,organic);
            double recess=part==0?Inlay(blade,u,v):0;
            return grain*(organic?.28:.14)-recess*.25;
        }
        static double Grain(int b,int p,double u,double v,bool organic)
        {
            u-=Math.Floor(u);v-=Math.Floor(v);
            double t=2*Math.PI, phase=(b*17+p*7)*.472;
            double noise=Noise((int)(u*256),(int)(v*256),b,p)-.5;
            double fibre=Math.Sin(t*((organic?21:61)*u+v*.93)+phase+Math.Sin(v*t*2+phase)*.85);
            double rings=Math.Cos(t*((organic?15:42)*u-.78*v)+phase+Math.Sin(v*t*3+phase)*.5);
            double patina=Math.Sin(t*(u*3+v*2)+phase)*Math.Cos(t*(v*3-u));
            if(organic)
            {
                double weave=Math.Cos(t*32*u+phase)*Math.Cos(t*21*v);
                return fibre*.37+rings*.22+weave*.17+patina*.18+noise*.24;
            }
            double abrasion=Math.Sin(t*(u*19+v*7)+phase)>.971?.28:0;
            return fibre*.26+rings*.21+patina*.29+noise*.26+abrasion;
        }
        // Fine warm inlay etched into the blade face, not a raised plaque.
        static double Inlay(int b,double u,double v)
        {
            if(u<.10||u>.90||v<.09||v>.91)return 0;
            double x=Math.Abs(u-.50);
            double y=(v-.09)/.82;
            double w=2*Math.PI*y;
            double span=b is 2 or 7?.205:.268;
            double stem=b switch {
                0=>.132*Math.Abs(Math.Sin(w*2.5)),
                1=>.090+.045*Math.Sin(w*3),
                2=>.091+.027*Math.Abs(Math.Sin(w*2)),
                3=>.093+.070*Math.Sin(w*2.5),
                4=>.112+.079*Math.Cos(w*3),
                5=>.094+.055*Math.Sin(w*3),
                6=>.095+.056*Math.Sin(w*2.5),
                7=>.084+.041*Math.Sin(w*4),
                _=>.104+.065*Math.Abs(Math.Sin(w*2.4))
            };
            double fade=Math.Min(1,Math.Min(y,1-y)*15);
            double trace=Line(x-stem,.019);
            double outer=Line(x-(span+.019*Math.Cos(w)),.008)*.63;
            double inner=Line(x-(span-.042+.01*Math.Cos(w)),.007)*.40;
            double phase=(y*(b is 1 or 7?6:5))%1;
            double leafRadius=(phase-.50)*(phase-.50)*9;
            double leaf=phase>.16&&phase<.84?Line(x-(stem+.083*Math.Sin(phase*Math.PI)),.011)*Math.Clamp(1.2-leafRadius,.15,1):0;
            double stipple=Line(phase-.5,.046)*Line(x-(span-.026),.022)*.68;
            return Math.Max(Math.Max(trace,outer),Math.Max(Math.Max(inner,leaf),stipple))*fade*(b is 2 or 7?.46:.90);
        }
        static double GripInlay(int blade,double u,double v)
        {
            if(v<.15||v>.85)return 0;
            double row=(v-.15)/.70;
            double quarter=Math.Abs(((u+.005)*4)%1-.5);
            double bead=Math.Abs((row*(blade is 1 or 5?9:4))%1-.5);
            double diamond=Line(quarter*1.05+bead,.109);
            double seam=Line(Math.Abs(quarter-.30)+bead*.12,.025);
            double linked=Line(quarter- .14*Math.Abs(Math.Sin(row*2*Math.PI*2)),.023)*.78;
            double weight=blade is 1 or 5?.36:blade is 2 or 7?.26:.76;
            return Math.Max(Math.Max(diamond,linked),seam*.6)*weight;
        }
        static double GuardEtch(int blade,double u,double v)
        {
            if(v<.18||v>.82)return 0;
            double k=Math.Abs((u*(blade%3+6))%1-.5);
            double crest=Math.Abs(v-.50)*.73+k;
            return Line(crest-.24,.017)*.53;
        }
        static double Line(double x,double width)=>Math.Clamp(1-Math.Abs(x)/width,0,1);
        static double Noise(int x,int y,int blade,int part)
        {
            uint h=unchecked((uint)(x*374761393+y*668265263+part*1274126177+blade*819283));
            h=(h^(h>>13))*1274126177u;
            return ((h^(h>>16))&1023)/1023.0;
        }
        static byte AlbedoChannel(byte v,double g,double a,int motif)=>Byte(v*(1+g)*(1-a)+motif*a);
        static byte Byte(double v)=>(byte)Math.Clamp(Math.Round(v),0,255);
    }
}
