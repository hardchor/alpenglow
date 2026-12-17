using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        partial void RebuildRoutes()
        {
            paths.Set(map,s);
            walks.Clear();
            machineryReady=false;
            RefreshLighting();
            foreach(var p in s.people) p.detour=null;
        }
        partial void Groom(Control machine);
        partial void Dispatch();
        public void Advance(int ticks,Control input=default,Control machine=default)
        {
            for(int i=0;i<ticks;i++) Step(input,machine);
        }
        public void Step(Control input=default,Control machine=default)
        {
            s.elapsed++;
            Drive();
            if(!s.opening)
            {
                if(net.trips.Count==0) return;
                s.opening=true;
                for(int i=0;i<8;i++) Spawn();
                Notify("Opening day    The first guests have arrived");
            }
            if(s.tick*60/Hour!=(s.tick+1)*60/Hour) WeatherMinute();
            if(!AfterHours)
            {
                double daily=(double)Daily/LastLift;
                s.cash-=daily;
                s.books.running+=daily;
            }
            s.tick++;
            if(s.tick<=LastLift && s.tick%Hour==0) HourlyWind();
            if(s.tick<=LastLift || s.incident!=null) Radio();
            if(s.tick==LastLift)
            {
                Repay(false);
                Record($"Last lift    {s.dayGuests} guests    {s.dayLaps} descents");
            }
            if(s.tick==NightSki) { RefreshLighting(); Notify("Floodlit skiing has ended"); }
            if(AfterHours) Gates(); else LateArrivals();
            foreach(var p in s.people)
            {
                p.lastPos=p.pos; p.lastHeading=p.heading; p.lastBank=p.bank;
                p.lastMode=p.mode; p.previous=true;
            }
            Stations();
            ArrangePlatforms();
            for(int i=0;i<s.people.Count;i++)
            {
                var p=s.people[i];
                p.time+=Dt;
                switch(p.mode)
                {
                    case Activity.Approach: ApproachGate(p); break;
                    case Activity.Waiting: case Activity.Bus: case Activity.Crossing: Travel(p); break;
                    case Activity.Lift: Ride(p); break;
                    case Activity.Unload: Unload(p); break;
                    case Activity.Ski: Descend(p,input); break;
                    case Activity.Fall: if(p.time>=p.recovery) BeginRun(p,p.metres,true); break;
                    case Activity.Rest: Rest(p); break;
                    case Activity.Visit: case Activity.Break: Visit(p); break;
                    case Activity.Rejoin: Rejoin(p); break;
                    case Activity.Party: case Activity.ToParty: Dance(p); break;
                    case Activity.Leave:
                        if(Abs(map.Offset(p.pos))<39 || Dist(p.pos,p.platform)<5) p.onSnow=false;
                        if(Walk(p,p.platform,p.onSnow?4.1f:2.6f,1.15f) || p.time>185) p.Enter(Activity.Home);
                        break;
                }
                Progress(p,input);
            }
            s.people.RemoveAll(p=>p.mode==Activity.Home);
            Patrol();
            Groom(machine);
            if(s.tick%23==0)
            {
                if(!AfterHours)
                {
                    float rate=(Temperature>-3?24:16)*(23f/LastLift)*(.65f+.35f*Wear);
                    foreach(var r in s.runs) if(!r.grooming) r.quality=Max(12,r.quality-rate);
                    float chance=(23f/Hz)*Demand*(.175f+net.active.Count*.043f+Count("lodge")*.035f);
                    if(net.trips.Count>0 && s.people.Count<Capacity && (s.stays.due.Count>0 || Random01()<chance)) Spawn();
                    RewardGoals();
                }
                Dispatch();
            }
            if(!AfterHours && s.tick%180==0) snow.Age(180f/LastLift,Temperature,s.runs);
            if(s.tick>=MidnightToMorning)
            {
                StartDay();
                s.show=new Evening{day=s.day};
                s.contract=s.status=null;
                s.baseline=s.invited=0;
                RefreshLighting();
                Revision++;
            }
        }
    }
}
