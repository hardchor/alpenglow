using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable] public sealed class Winter
    {
        public uint seed;
        public int legacy;
        public double load,cap;
    }

    public sealed partial class Season
    {
        readonly Dictionary<int,Forecast> forecasts=new();
        uint forecastSeed;
        public int ForecastDay => s.day+(AfterHours?1:0);
        Forecast practiceWeather;
        public Forecast Weather => practiceWeather??ForecastFor(ForecastDay);
        public int Temperature => Weather.Temperature(s.tick/Hour);
        public static int WinterDay(int day) => (day-1)%28+1;
        public static string Chapter(int day) => ((WinterDay(day)-1)/7) switch
        { 0=>"Christmas",1=>"New Year",2=>"School break",_=>"Spring skiing" };

        // This generator is independent of guests, the render frame and the order in
        // which forecasts are requested. Preserve all 32 bits for the browser fixture.
        struct Rolls
        {
            uint state;
            public Rolls(uint seed,int series)
            {
                state=unchecked(seed^(0x9e3779b9u*(uint)series));
                Next(); Next(); Next();
            }
            public double Next()
            {
                state=unchecked(state*1664525u+1013904223u);
                return state/4294967296.0;
            }
        }
        static int Nearest(double n) => (int)Math.Floor(n+.5);
        public Forecast ForecastFor(int day)
        {
            uint seed=s.winter.seed;
            if(day<=Max(2,s.winter.legacy)) return map.climate[(day-1)%map.climate.Length];
            if(forecastSeed!=seed) { forecasts.Clear(); forecastSeed=seed; }
            if(forecasts.TryGetValue(day,out var known)) return known;
            if(forecasts.Count>24) forecasts.Clear();

            int front=(day-3)/3+1;
            var weather=new Rolls(seed,front);
            var roll=new Rolls(unchecked(seed+10217),day);
            bool spring=WinterDay(day)>21;
            double chance=weather.Next();
            bool mild=chance<(spring?.64:.3);
            bool storm=!mild && chance>(spring?.84:.68);
            bool powder=day>3 && (day-3)%3==0 && !mild && !storm && new Rolls(seed,front-1).Next()>.68;
            int cm=storm?Nearest(5+roll.Next()*18):0;
            int high=mild?Nearest(4+weather.Next()*3+roll.Next()*2)+(spring?2:0):
                Min(storm?0:2,Nearest(-6+weather.Next()*6+roll.Next()*2));
            int night=mild?Nearest(-4+roll.Next()*6):high-5;
            int wind=Nearest(8+weather.Next()*24+roll.Next()*16+(storm?15:0)+(roll.Next()>.87?23:0));
            string name=storm?(cm>=16?"Heavy snow":"Snowfall"):mild?(night<=0?"Spring thaw":"Warm front"):
                powder?"Powder":wind>47?"Blustery":"Bluebird";
            return forecasts[day]=new Forecast {
                name=name,temperature=high-5,cm=cm,demand=storm?.84f:mild?.92f:powder?1.34f:1.13f,
                hourly=new[]{high-5,high-4,high-3,high-2,high-1,high,high,high-1,high-3,night},
                wind=wind,sun=storm?.12f:mild?1:.75f,direction=(float)(weather.Next()*2*Math.PI)
            };
        }
        public (string name,string peak,string detail) Outlook(int offset)
        {
            int day=ForecastDay+offset;
            var w=ForecastFor(day);
            int high=w.Temperature(0);
            for(int i=1;i<9;i++) high=Max(high,w.Temperature(i));
            if(offset<2) return (w.name,high+"°C",(w.cm>0?w.cm+" cm snow":"Dry")+" · "+w.Wind+" km/h");
            int spread=offset-1;
            int centre=high+Nearest(spread*(new Rolls(unchecked(s.winter.seed+19),day).Next()-.5));
            return (w.Wind>=52?"Wind possible":w.cm>0?"Snow front":high>0?"Mild":"Cold",
                $"{centre} ± {spread}°C",w.cm>0?"Snow possible":high>0?"Thaw likely":"Mostly dry");
        }
        public int HeightMetres(Vector2 p) => Nearest(990+map.Height(p)*6.0);
        int Cooling(Vector2 p) => Max(0,Nearest((HeightMetres(p)-1000)*.006));
        bool LocalWeather => ForecastDay>s.winter.legacy;
        public int TemperatureAt(Vector2 p) => Temperature-(LocalWeather?Cooling(p):0);
        public float Aspect(Vector2 p) => Clamp((map.Height(p+Vector2.up*3)-map.Height(p-Vector2.up*3))/1.8f,-1,1);
        public float Solar => AfterHours?0:Weather.sun*Max(0,Sin(PI*(Hours+.25f)/9.5f));
        int RidgeWind(Forecast w) => Nearest(w.Wind*(.78+.27*Math.Sin((s.tick/Hour-2)*.68)));
        public int Wind => RidgeWind(Weather);
        public int WindAt(Lift l) => Nearest(Wind*Clamp(.45f+map.Height(l.top)/260,.42f,1.15f));
        public static int WindLimit(string type) => type=="gondola"?64:53;

        // A wind hold never releases a manual closure or a grid fault. The station
        // continues to turn until all passengers already on the cable have left.
        bool CheckWind(bool notify)
        {
            bool changed=false;
            foreach(var l in s.lifts)
            {
                bool hold=!AfterHours && WindAt(l)>=WindLimit(l.type);
                if(l.windHold==hold) continue;
                l.windHold=hold;
                if(notify && !l.closed && !l.blocked) Notify(l.name+(hold?" · wind hold":" · winds eased"));
                changed=true;
            }
            return changed;
        }
        void HourlyWind()
        {
            if(CheckWind(true)) { Connect(); Revision++; }
        }
    }
}
