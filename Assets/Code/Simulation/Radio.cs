using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Incident
    {
        public int facility, ticks;
        public bool avalanche,rush;
        public string phase;
        public float start,end;
        public const int SlideTicks=14*Season.Hz, CrewTicks=24*Season.Hz;
        public bool CanRush => (phase=="Offline" || phase=="Buried") && ticks>CrewTicks && !rush;
        public int Seconds => CeilToInt(ticks/(float)Season.Hz);
        public float Front => phase=="Buried"?end:phase=="Sliding"?
            Lerp(start,end,SmoothStep(0,1,Pow(Clamp01(1-ticks/(float)SlideTicks),1.25f))):start;
    }
    public sealed partial class ResortData
    {
        public List<string> journal=new();
        public int bulletin,won,lost,prevented,slides,lastSlide,baseline,invited,inviteAt;
        public string contract,status;
        public Incident incident;
    }
    public sealed partial class Season
    {
        public const int SignBy=196*Hz;
        public bool Hosting(string id) => s.status=="Active" && s.contract==id;
        public string[] Offers => map.invitations[WeekDay-1].keys;
        public Deal Event(string id)
        {
            foreach(var job in map.deals) if(job.id==id) return job;
            return null;
        }
        int Score(string id) => id switch {
            "opening"=>s.laps, "tour"=>s.busRides, "school"=>s.beginner, "lunch"=>s.meals,
            "closing"=>s.happy, "circuit"=>s.bridgeRides, _=>0
        };
        public int EventScore => Max(0,Score(s.contract)-s.baseline);
        void Record(string line)
        {
            s.journal.Insert(0,$"D{s.day}   {Clock}    {line}");
            if(s.journal.Count>16) s.journal.RemoveAt(16);
            Notify(line);
        }
        public bool SignDeal(string id)
        {
            var job=Event(id);
            if(s.status!="Offer" || job==null || s.tick>=SignBy || Array.IndexOf(Offers,id)<0 ||
                net.trips.Count==0 || !Spend(job.fee,true)) return false;
            s.contract=id; s.status="Active"; s.baseline=Score(id);
            s.invited=id=="opening"?10:id=="school"?12:0;
            s.inviteAt=s.tick;
            Record($"{job.name}    Booked for €{job.fee}");
            return true;
        }

        public enum WarningType { None, Avalanche, Outage }
        public double LoadRisk(Piste r) => Risk(r,s.winter.load);
        static double Risk(Piste r,double load) =>
            load*Math.Clamp((r.path.Peak-13)/26.0,0,1.3)*(r.Grade==2?1.2:1);
        public int GridLimit => 61+(s.maintenance?8:0);
        int GridStrain(Forecast w) => (w.wind>0?w.wind:RidgeWind(w))+s.lifts.Count*2+Min(10,GunLinks*2);
        public int Strain => GridStrain(Weather);
        public WarningType WeatherEvent(int day)
        {
            var w=ForecastFor(day);
            double load=day>s.day?w.cm*.55+s.winter.load*Math.Exp(-(day-s.day)/1.5):s.winter.load;
            foreach(var r in s.runs)
                if(net.active.Contains(r.id) && Risk(r,load)>=9) return WarningType.Avalanche;
            return GridStrain(w)>GridLimit?WarningType.Outage:WarningType.None;
        }

        void Radio()
        {
            if(s.incident!=null) UpdateIncident();
            if(s.tick>=9*Hz && s.tick<194*Hz && s.bulletin!=s.day && s.incident==null && net.trips.Count!=0)
            {
                var warning=WeatherEvent(s.day);
                if(warning!=WarningType.None) Warning(warning==WarningType.Avalanche);
                else
                {
                    s.bulletin=s.day;
                    if(Offers.Length>0) { s.status="Offer"; Notify("New invitations on Resort radio"); }
                }
            }
            if(s.status=="Offer" && s.tick>=SignBy) s.status="Expired";
            if(s.status!="Active") return;
            var job=Event(s.contract);
            if(!AfterHours && s.invited>0 && s.tick>=s.inviteAt && Spawn(s.contract=="school"?0:-1,null,true)!=null)
            {
                s.invited--;
                s.inviteAt=s.tick+68;
            }
            if(EventScore>=job.target)
            {
                s.won++; s.status="Won";
                Prize(job.prize);
                s.reputation=Min(100,s.reputation+1.6f);
                Record($"{job.name}    Won +€{job.prize:N0}");
            }
            else if(AfterHours)
            {
                s.lost++; s.status="Missed";
                Record($"{job.name}    {EventScore}/{job.target}    Missed");
            }
        }

        void Warning(bool avalanche)
        {
            Facility risk=null;
            float best=float.NegativeInfinity;
            foreach(var f in index.Values)
            {
                if(!net.active.Contains(f.id) || !f.Open || avalanche!=(f is Piste)) continue;
                float score=f is Piste r ? (float)LoadRisk(r)*4+r.path.Peak*2+Min(34,r.path.drop*.25f)+(100-r.quality)*.16f+
                    (r.Grade==2?8:0)-(r.id==s.lastSlide?25:0) : f.visits+((Lift)f).cable.span*.28f;
                if(score>best || score==best && risk!=null && f.id<risk.id) { best=score; risk=f; }
            }
            if(risk==null) return;
            var e=s.incident=new Incident{facility=risk.id,avalanche=avalanche,phase="Warning",ticks=92*Hz};
            s.bulletin=s.day;
            if(risk is Piste run)
            {
                var path=run.path;
                var breaks=new List<float>{0,path.distance};
                foreach(var pos in net.junctions)
                {
                    var q=path.Closest(pos);
                    if(q.gap<run.width*.44f) breaks.Add(q.metres);
                }
                breaks.Sort();
                best=float.NegativeInfinity;
                for(int i=1;i<breaks.Count;i++)
                {
                    float lo=breaks[i-1],hi=breaks[i];
                    float score=(hi-lo)*.3f+map.Height(path.Centre(lo))-map.Height(path.Centre(hi));
                    if(score<=best) continue;
                    best=score;
                    e.start=Lerp(lo,hi,.12f); e.end=Lerp(lo,hi,.72f);
                }
                s.lastSlide=risk.id;
            }
            Record((avalanche?"Avalanche warning    ":"Power grid warning    ")+risk.name);
        }
        void Resolve(string text)
        {
            var f=Get(s.incident.facility);
            if(s.incident.avalanche && s.incident.phase!="Warning") s.winter.load*=.42;
            s.incident=null;
            if(f.blocked) { f.blocked=false; Connect(); Revision++; }
            Record(f.name+"    "+text);
        }

        public bool Respond(string response)
        {
            var e=s.incident;
            if(e==null) return false;
            var f=Get(e.facility);
            if(e.phase=="Warning")
            {
                if(response=="protect" && Spend(880,true))
                {
                    s.prevented++;
                    Resolve(e.avalanche?"Patrol secured the piste":"Backup power ready");
                    return true;
                }
                if(response=="close")
                {
                    f.blocked=true;
                    e.phase="Planned"; e.ticks+=32*Hz;
                    s.prevented++;
                    Connect(); Revision++;
                    Record(f.name+"    Planned shutdown");
                    return true;
                }
            }
            if(response=="rush" && e.CanRush && Spend(1450,true))
            {
                e.rush=true; e.ticks=Incident.CrewTicks;
                Record(f.name+"    Emergency crew called");
                return true;
            }
            return false;
        }
        void UpdateIncident()
        {
            var e=s.incident;
            var f=Get(e.facility);
            if(f==null) { s.incident=null; return; }
            if(e.phase=="Clearing")
            {
                if(Remaining((Piste)f)>0) return;
                e.phase="Sliding"; e.ticks=Incident.SlideTicks;
                s.slides++;
                s.reputation=Max(10,s.reputation-2);
                Record("Avalanche    "+f.name);
                return;
            }
            if(--e.ticks>0) return;
            if(e.phase=="Warning")
            {
                if(!f.Open) { Resolve("Out of service during warning"); return; }
                f.blocked=true;
                Connect(); Revision++;
                e.phase=e.avalanche?"Clearing":"Offline";
                e.ticks=e.avalanche?0:151*Hz;
                Record((e.avalanche?"Patrol clearing    ":"Power cut    ")+f.name);
            }
            else if(e.phase=="Sliding")
            {
                var r=(Piste)f;
                r.quality=Max(12,r.quality-31);
                snow.Debris(r,e.start,e.end);
                e.phase="Buried"; e.ticks=155*Hz;
                Record(f.name+"    Clearing debris");
            }
            else Resolve("All clear");
        }
    }
}
