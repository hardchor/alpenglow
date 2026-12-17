using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class WinterEvent
    {
        public string name,need,goal,button;
        public int target,fee,prize;
    }

    [Serializable]
    public sealed class WinterWin
    {
        public int winter,day,eventId;
    }

    [Serializable]
    public sealed class Championship
    {
        // A one-based week leaves zero for seasons created before the calendar existed.
        public int entered,done,celebration;
        public bool podium;
        public List<WinterWin> history=new();
    }

    public sealed partial class Valley
    {
        public WinterEvent[] calendar;
    }
    public sealed partial class ResortData
    {
        public Championship campaign=new();
    }

    public sealed partial class Season
    {
        public Vector2 MarketSite=>map.Beside(map.towns[2].x+21.5f,16.25f);
        public int WinterNumber=>(s.day-1)/28+1;
        public int EventIndex=>(WinterDay(s.day)-1)/7;
        public WinterEvent Fixture=>map.calendar[EventIndex];
        public int WinterWins
        {
            get { int n=0; foreach(var w in s.campaign.history) if(w.winter==WinterNumber) n++; return n; }
        }
        int EventWeek=>(s.day-1)/7+1;
        public bool Entered=>s.campaign.entered==EventWeek;
        public bool EntriesClosed=>InCareer && WeekDay>5 && !Entered;
        public int WinterScore=>Entered?s.campaign.done:0;
        public int EventQuota=>InCareer?Fixture.target/3:Fixture.target;
        public int EventUsed=>InCareer && s.career.eventDay==s.day?s.career.eventToday:0;
        public bool Won=>WinterScore>=Fixture.target;
        public bool Fireworks=>(s.campaign.celebration==s.day || WinterDay(s.day)==10) && s.tick>=13*Hour && s.tick<14*Hour;
        public bool RaceRun(Piste r)=>r!=null && !r.park && r.Grade>0 && r.path.distance>=200 && r.quality>=70 && r.Open && net.active.Contains(r.id);
        bool TwoLifts()
        {
            int n=0;
            foreach(var l in s.lifts) if(net.active.Contains(l.id) && ++n==2) return true;
            return false;
        }
        public bool Qualified()
        {
            switch(EventIndex)
            {
                case 0:
                    return net.trips.Count>0 && (Count("cafe")>0 || Count("restaurant")>0);
                case 1:
                    return s.show.day==s.day && s.tick<7*Hour && net.active.Contains(s.show.run);
                case 2:
                    if(!TwoLifts()) return false;
                    foreach(var piste in s.runs) if(RaceRun(piste)) return true;
                    return false;
                default:
                    if(!s.tours.guests || s.shuttles<3) return false;
                    int first=-1;
                    bool different=false;
                    foreach(var stage in s.tours.stages)
                    {
                        var trip=RouteFor(stage);
                        if(trip==null) return false;
                        int village=map.District(Chair(trip.First).bottom.x);
                        if(first<0) first=village;
                        else if(first!=village) different=true;
                    }
                    return different;
            }
        }

        public bool EnterEvent()
        {
            if(Entered || EntriesClosed || !Qualified() || !Spend(Fixture.fee,true)) return false;
            var c=s.campaign;
            c.entered=EventWeek; c.done=0; c.podium=false;
            Notify($"{Fixture.name}    {Fixture.goal}    0 / {Fixture.target}");
            return true;
        }

        void Podium(Piste piste,int medal)
        {
            var c=s.campaign;
            if(EventIndex!=2 || !Entered || Won || c.podium || medal<1 || !RaceRun(piste) || !TwoLifts()) return;
            if(InCareer && EventUsed>=EventQuota) return;
            c.podium=true;
            Credit(2,15);
        }

        void Credit(int chapter,int amount=1)
        {
            if(chapter!=EventIndex || !Entered || Won || chapter==2 && !TwoLifts()) return;
            var c=s.campaign;
            if(InCareer)
            {
                var job=s.career;
                if(job.eventDay!=s.day) { job.eventDay=s.day; job.eventToday=0; }
                amount=Min(amount,EventQuota-job.eventToday);
                if(amount<=0) return;
                job.eventToday+=amount;
                if(job.eventToday==EventQuota && c.done+amount<Fixture.target)
                    Notify(Fixture.name+"    Today's leg complete");
            }
            c.done=Min(Fixture.target,c.done+amount);
            if(!Won) return;
            c.history.Insert(0,new WinterWin{winter=WinterNumber,day=s.day,eventId=EventIndex});
            if(c.history.Count>16) c.history.RemoveAt(16);
            c.celebration=s.day+(s.tick>=14*Hour?1:0);
            Prize(Fixture.prize);
            BroadcastResult();
            bool tv=InCareer && s.career.sponsored;
            int cash=Fixture.prize+(tv?BroadcastPrize:0);
            Notify((WinterWins==4?"Winter champion":Fixture.name)+$"    +€{cash:N0}    "+(tv?"Broadcast    +6 pts":"Fireworks at 21:00"));
        }

        void RestoreChampionship()
        {
            var c=s.campaign??=new Championship();
            if(c.entered<0 || c.entered>EventWeek || c.celebration<0 || c.celebration>s.day+1 ||
               c.history==null || c.history.Count>16 || c.done<0 || c.done>(c.entered==0?0:map.calendar[(c.entered-1)%4].target) ||
               c.podium && ((c.entered-1)%4!=2 || c.done<15))
                throw new InvalidDataException("Winter calendar");
            int next=EventWeek+1;
            foreach(var w in c.history)
            {
                if(w==null || w.day<1 || w.day>s.day || (w.day-1)/7+1>=next ||
                    w.eventId!=(WinterDay(w.day)-1)/7 || w.winter!=(w.day-1)/28+1)
                    throw new InvalidDataException("Winter honours");
                next=(w.day-1)/7+1;
            }
            int latest=c.history.Count>0?(c.history[0].day-1)/7+1:0;
            bool complete=c.entered>0 && c.done==map.calendar[(c.entered-1)%4].target;
            if(latest>c.entered || (latest>0 && latest==c.entered)!=complete)
                throw new InvalidDataException("Winter result");
        }
    }
}
