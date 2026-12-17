using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class ResortData
    {
        public string field;
    }
    public sealed partial class Season
    {
        public const int GunLimit=-2, GunProduction=5;
        public Snowpack snow { get; private set; }
        public float Wear => .048f+.952f*SmoothStep(0,1,(s.tick/(float)LastLift-.442f)/.305f);
        public double NaturalRate => Temperature<=0?Max(0,Weather.cm)/24.0:-Temperature/3.0;
        public int GunRate => Temperature<=GunLimit?GunProduction:0;
        public int GunLinks {get; private set;}

        // Cache terrain at the centre of each two-metre (or shorter) section.
        // The coldest serving gun decides whether a section gets its single dose.
        partial void PrepareSurface()
        {
            snow??=new Snowpack(map);
            FitStations();
            snow.LayOut(s.runs);
            if(!string.IsNullOrEmpty(s.field)) { snow.Unpack(s.field); s.field=null; }
            GunLinks=0;
            foreach(var r in s.runs)
            {
                r.coverage=0;
                int n=r.Sections;
                r.served=new bool[n];
                r.gunCooling=new int[n];
                r.aspect=new float[n];
                r.cooling=new int[n];
                for(int i=0;i<n;i++)
                {
                    var p=SectionCentre(r,i);
                    r.cooling[i]=Cooling(p);
                    r.aspect[i]=Aspect(p);
                }
                foreach(var gun in s.buildings)
                {
                    if(gun.type!="cannon" || !r.path.Near(gun.pos,GunRange)) continue;
                    bool linked=false;
                    int cooling=Cooling(gun.pos);
                    for(int i=0;i<n;i++)
                    {
                        if(!InRange(r,i,gun.pos)) continue;
                        linked=true;
                        if(!gun.Open) break;
                        if(!r.served[i]) { r.served[i]=true; r.coverage++; }
                        r.gunCooling[i]=Max(cooling,r.gunCooling[i]);
                    }
                    if(linked) GunLinks++;
                }
            }
        }

        static Vector2 SectionCentre(Piste r,int i) => r.path.Centre((i+.5f)*r.path.distance/r.Sections);
        public static bool InRange(Piste run,int section,Vector2 point)
            => (SectionCentre(run,section)-point).sqrMagnitude<GunRange*GunRange;
        public float NewCoverage(Vector2 point)
        {
            float sum=0;
            foreach(var run in s.runs)
            {
                if(!run.path.Near(point,GunRange)) continue;
                for(int i=0;i<run.Sections;i++)
                    if(!run.served[i] && InRange(run,i,point)) sum+=run.path.distance/run.Sections;
            }
            return sum;
        }

        public bool Spraying(Building gun)
        {
            if(gun.type!="cannon" || !gun.Open || TemperatureAt(gun.pos)>GunLimit) return false;
            foreach(var r in s.runs)
            {
                if(r.minimum>=125 || !r.path.Near(gun.pos,GunRange)) continue;
                for(int i=0;i<r.Sections;i++)
                    if((r.bands==null || r.bands[i]<125) && InRange(r,i,gun.pos)) return true;
            }
            return false;
        }
        static double StoreDepth(double value)
        {
            double nearest=Math.Round(value);
            return Math.Clamp(Math.Abs(value-nearest)<1e-9?nearest:value,0,125);
        }

        // Apply the outgoing minute before the day or temperature changes. Snow is
        // saved in double precision so exactly 16 cm still admits guests after a thaw.
        void WeatherMinute()
        {
            int degrees=Temperature;
            double delta=NaturalRate/60;
            bool local=LocalWeather, melt=local && degrees>0;
            double sun=melt?Solar:0, fall=Weather.cm/1440.0;
            s.winter.load=Math.Max(0,s.winter.load*Math.Exp(-1.0/2160)+delta);
            s.winter.cap=Math.Clamp(s.winter.cap+delta,0,20);
            if(delta==0 && GunLinks==0) return;
            s.naturalSnow=StoreDepth(s.naturalSnow+delta);
            bool changed=false, update=false;
            foreach(var r in s.runs)
            {
                if(delta==0 && r.coverage==0) continue;
                bool before=r.Open;
                double prior=r.minimum;
                if(r.bands==null && !melt && r.coverage==0)
                    r.snow=r.minimum=r.maximum=StoreDepth(r.snow+delta);
                else
                {
                    if(r.bands==null) { r.bands=new double[r.Sections]; Array.Fill(r.bands,r.snow); }
                    for(int i=0;i<r.bands.Length;i++)
                    {
                        int t=degrees-r.cooling[i];
                        double natural=!melt?delta:t<=0?fall:-t*(1+.33*r.aspect[i]*sun)/180;
                        bool serving=r.served[i] && degrees-(local?r.gunCooling[i]:0)<=GunLimit;
                        r.bands[i]=StoreDepth(r.bands[i]+natural+(serving?GunProduction/60.0:0));
                    }
                    r.ReadDepth();
                    if(r.minimum==r.maximum) r.bands=null;
                }
                changed|=before!=r.Open;
                update|=prior<31 || r.minimum<31;
            }
            s.powder+=Math.Max(0,delta);
            if(s.powder>=1-1e-8) { s.powder=Math.Max(0,s.powder-1); snow.Fall(); }
            if(update) snow.Cover(s.runs);
            if(changed) { Connect(); Revision++; }
        }
    }
}
