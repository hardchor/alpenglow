using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Alpenglow
{
    [Serializable]
    public struct SurveyPin
    {
        public double east,south;
        public Vector2 Point=>new((float)east,(float)-south);
    }

    // Race invitations identify gates to the centimetre and the milliradian.
    // Use the surveyed control points, before the one-metre render resampling.
    // Coordinates in this class have the Web heading convention (positive Z south).
    internal sealed class RaceLine
    {
        internal readonly struct Sample
        {
            public readonly double x,z,h,d;
            public Sample(double x,double z,double h=0,double d=0) { this.x=x; this.z=z; this.h=h; this.d=d; }
            public Vector2 Position=>new((float)x,(float)-z);
            public Vector2 Direction=>new((float)Sin(h),(float)-Cos(h));
            public Sample Offset(double side)=>new(x+Cos(h)*side,z-Sin(h)*side,h,d);
            public Gate Gate(double width)=>new(Position,Direction,(float)d,(float)width);
            public string Signature(int origin,double half)
                =>$"{RoundLikeWeb((origin+x)*100)}.{RoundLikeWeb(z*100)}.{RoundLikeWeb(h*1000)}.{RoundLikeWeb(half*100)}";
        }

        public static int RoundLikeWeb(double n)=>(int)Floor(n+.5);
        static double Length(double x,double z)=>Sqrt(x*x+z*z);
        static double Mix(double a,double b,double t)=>a+(b-a)*t;
        public static double Wrap(double angle)=>Atan2(Sin(angle),Cos(angle));
        readonly List<Sample> samples=new();
        public double Metres=>samples[^1].d;

        public RaceLine(SurveyPin[] pins)
        {
            samples.Add(new Sample(pins[0].east,pins[0].south));
            for(int i=1;i<pins.Length;i++)
            {
                var a=pins[Max(0,i-2)];
                var b=pins[i-1];
                var c=pins[i];
                var f=pins[Min(pins.Length-1,i+1)];
                int n=(int)Ceiling(Length(b.east-c.east,b.south-c.south)/1.45);
                for(int j=1;j<=n;j++)
                {
                    double t=(double)j/n,u=.45*t*(1-t)*(1-t),v=-.45*t*t*(1-t),blend=t*t*(3-2*t);
                    double Pos(double back,double start,double end,double next)
                        =>Mix(start,end,blend)+(end-back)*u+(next-start)*v;
                    double x=Pos(a.east,b.east,c.east,f.east),z=Pos(a.south,b.south,c.south,f.south);
                    var last=samples[^1];
                    double gap=Length(x-last.x,z-last.z);
                    if(gap>=.0001) samples.Add(new Sample(x,z,0,last.d+gap));
                }
            }
            for(int i=0;i<samples.Count;i++)
            {
                var a=samples[Max(i-2,0)];
                var b=samples[Min(i+2,samples.Count-1)];
                var p=samples[i];
                samples[i]=new Sample(p.x,p.z,Atan2(b.x-a.x,b.z-a.z),p.d);
            }
        }

        public Sample At(double d)
        {
            int first=0,last=samples.Count-1;
            d=Max(0,Min(Metres,d));
            while(last-first>1)
            {
                int i=(last+first)/2;
                if(samples[i].d<d) first=i;
                else last=i;
            }
            var p=samples[first];
            var q=samples[last];
            double t=(d-p.d)/(q.d-p.d);
            return new Sample(Mix(p.x,q.x,t),Mix(p.z,q.z,t),p.h+Wrap(q.h-p.h)*t,d);
        }
    }

    public sealed partial class Route
    {
        [NonSerialized] RaceLine racing;
        public SurveyPin[] controls;
        public SurveyPin[] SurveyPins=>controls??=Array.ConvertAll(pins,p=>new SurveyPin{east=p.x,south=-p.y});
        internal RaceLine Racing=>racing??=new RaceLine(SurveyPins);
    }
}
