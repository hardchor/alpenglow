using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Coach
    {
        public int id, dir, town=-1, paint;
        public float x, cruise, speed, hold, door, rotation;
        public bool Bus => id>=0;
        public float Length => Bus?5:2.4f;
        [NonSerialized] public float previous;
        [NonSerialized] public int previousDirection;
        public float Pose(float blend) => previousDirection==dir && Abs(x-previous)<3?Lerp(previous,x,blend):x;
        public Vector2 Position(Valley map,float blend=1) => map.Beside(Pose(blend),dir*2.12f);
        public float Circuit => dir==1?1174+x:3522-x;
    }
    [Serializable]
    public sealed class Transfer
    {
        public int from, to, dir, next, stop=-1, zebra=-1, zebra2=-1, side;
        public int row,rank,slot;
        public bool ski, traversing;
        public List<Vector2> points=new();
    }
    public sealed partial class ResortData
    {
        public List<Coach> road=new();
        public float busWait;
        public int bridgeRides;
    }
    public sealed partial class Season
    {
        public const int BusSeats=12;
        public float Signal(int town) => Repeat(Seconds+15.7f*town,29);
        public bool DevelopBridge(int town)
        {
            if(town<0 || town>3 || s.bridges[town]!=0 || !Spend(BridgeCost)) return false;
            s.bridges[town]=1;
            Revision++;
            return true;
        }
        public bool Shuttles(int count)
        {
            if(count<2 || count>8) return false;
            s.shuttles=count;
            s.road.RemoveAll(o=>o.Bus && o.id>=s.shuttles && Passengers(o.id)==0);
            InitTraffic();
            return true;
        }
        public int Waiting(int town,int dir)
        {
            int n=0;
            foreach(var p in s.people) if(p.mode==Activity.Waiting && p.trip.from==town && p.trip.dir==dir) n++;
            return n;
        }
        public int Passengers(int bus)
        {
            int n=0;
            foreach(var p in s.people) if(p.bus==bus) n++;
            return n;
        }
        public Visitor LongestWait()
        {
            Visitor first=null;
            foreach(var p in s.people)
            {
                if(p.mode!=Activity.Waiting) continue;
                if(first==null || p.time>first.time || p.time==first.time && p.ticket<first.ticket) first=p;
            }
            return first;
        }
        public (Coach bus,int seconds,bool here,bool full) NextBus(int town,int dir)
        {
            float x=map.towns[town].x+dir*14;
            int seconds=int.MaxValue;
            Coach coach=null;
            foreach(var b in s.road)
            {
                if(!b.Bus || b.id>=s.shuttles) continue;
                if(b.dir==dir && b.hold>0 && b.town==town) return (b,0,true,Passengers(b.id)>=BusSeats);
                float distance=Repeat((dir==1?1174+x:3522-x)-b.Circuit,4696);
                if(b.dir==dir && b.town==town && distance<.05f) distance=4696;
                int eta=Max(1,CeilToInt(distance/11.4f+Floor(distance/590)*4.2f+b.hold));
                if(eta>=seconds) continue;
                coach=b; seconds=eta;
            }
            return (coach,seconds,false,false);
        }
        public int NextStop(Coach bus)
        {
            if(bus.hold>0 && bus.town>=0) return bus.town;
            for(int j=0;j<4;j++)
            {
                int i=bus.dir>0?j:3-j;
                if(bus.town!=i && (map.towns[i].x-bus.x)*bus.dir+14>0) return i;
            }
            return bus.dir>0?3:0;
        }
        public Vector2 PlatformSlot(int from,int dir,int slot)
        {
            int place=slot/2;
            float dx=place<9?3.5f-place*1.22f:4.7f+(place-9)*1.22f;
            return map.Beside(map.towns[from].x+dir*(14+dx),dir*(6.18f+slot%2*1.27f));
        }

        // Ticket order controls boarding. The row survives a boarding and a save,
        // so people advance along the kerb without swapping sides of the shelter.
        readonly int[] rows=new int[32];
        readonly List<Visitor> waitingForBus=new();
        void ArrangePlatforms()
        {
            waitingForBus.Clear();
            foreach(var p in s.people)
                if(p.mode==Activity.Waiting) waitingForBus.Add(p);
            if(waitingForBus.Count==0) return;
            Array.Clear(rows,0,rows.Length);
            waitingForBus.Sort((a,b)=>a.ticket!=b.ticket?a.ticket.CompareTo(b.ticket):a.id.CompareTo(b.id));
            foreach(var p in waitingForBus)
            {
                var t=p.trip;
                int k=t.from*8+(t.dir>0?4:0);
                t.rank=rows[k]+rows[k+1]+rows[k+2]+rows[k+3];
                if(t.row<1 || t.row>4)
                {
                    int bank=Min(rows[k],rows[k+1])<9?0:2;
                    t.row=bank+(rows[k+bank]<=rows[k+bank+1]?1:2);
                }
                int row=t.row-1;
                t.slot=(row>=2?18:0)+2*rows[k+row]+++(row&1);
            }
        }
        // Use the nearest coach still approaching this platform. A stopped
        // vehicle or a coach leaving the opposite kerb must never draw a wave.
        public readonly struct PlatformAction
        {
            public readonly float wave,adjust,wrist,sway,look;
            public readonly bool photo;
            public PlatformAction(Visitor p,float time,float distance,float approach)
            {
                float phase=time*(.85f+p.id%7*.051f)+p.id*2.4f;
                bool first=p.trip.rank==0;
                float notice=first?58:36+p.id*13%21;
                float near=SmoothStep(0,1,(notice-distance)/21)*SmoothStep(0,1,distance/12);
                wave=first?approach*SmoothStep(0,1,(37-distance)/15)*SmoothStep(0,1,distance/8):0;
                adjust=(1-Max(near,wave))*SmoothStep(0,1,(Sin(phase*.39f)-.84f)/.15f);
                wrist=wave*Sin(time*8.6f+p.id);
                sway=Sin(phase*1.32f)*.069f+.027f*near;
                look=(1-adjust)*Lerp(.1f+.38f*Sin(phase*.71f),.75f+.19f*Cos(phase),near);
                photo=p.id%3==1 && near==0 && adjust>.67f;
            }
        }

        public PlatformAction Platform(Visitor p,float blend)
        {
            if(p.mode!=Activity.Waiting || p.speed>.05f || p.trip==null || p.onSnow) return default;
            var t=p.trip;
            float distance=float.PositiveInfinity,approach=0;
            foreach(var b in s.road)
            {
                if(!b.Bus || b.id>=s.shuttles || b.dir!=t.dir || b.town==t.from) continue;
                float gap=(map.towns[t.from].x-b.Pose(blend))*t.dir+14;
                if(gap<=0 || gap>=distance) continue;
                distance=gap;
                approach=SmoothStep(0,1,b.speed/4);
            }
            return new PlatformAction(p,Seconds-(1-blend)*Dt,distance,approach);
        }

        public static float CheckBindings(Visitor p,float time)
            => p.mode==Activity.Queue && p.onSnow && !p.loading && p.speed<.35f
                ? SmoothStep(0,1,(Sin(time*1.12f+p.id*4)-.82f)/.17f) : 0;
        void InitTraffic()
        {
            foreach(var bus in s.road) if(bus.Bus) SeatPassengers(bus.id);
            if(s.road.Count==0)
            {
                var rng=new System.Random(912);
                for(int i=0;i<40;i++)
                {
                    float x=-1150+116*(i/2)+(float)rng.NextDouble()*83;
                    int dir=i%2==0?1:-1;
                    if(Abs(x+dir*201)<19) continue;
                    float cruise=12.4f+3*(float)rng.NextDouble();
                    s.road.Add(new Coach {id=-i-1,dir=dir,x=x,cruise=cruise,speed=cruise,paint=i%8});
                }
            }
            for(int i=0;i<s.shuttles;i++)
            {
                if(s.road.Exists(o=>o.id==i)) continue;
                int dir=i==0?1:-1;
                float x=i==0?-201:202;
                if(i>1)
                {
                    var line=new List<float>();
                    foreach(var b in s.road) if(b.Bus) line.Add(b.Circuit);
                    line.Sort();
                    float widest=0,middle=0;
                    for(int j=0;j<line.Count;j++)
                    {
                        float gap=(j+1==line.Count?line[0]+4696:line[j+1])-line[j];
                        if(gap>widest) { widest=gap; middle=Repeat(line[j]+gap*.5f,4696); }
                    }
                    dir=middle<2348?1:-1;
                    x=dir==1?middle-1174:3522-middle;
                    // Place the bus in the nearest free part of the gap.
                    for(int j=0;j<128;j++)
                    {
                        bool blocked=s.road.Exists(o=>o.dir==dir && Abs(o.x-x)<15);
                        foreach(var town in map.towns) if(Abs(town.x-x)<12) blocked=true;
                        if(!blocked) break;
                        x=Repeat(x+1174+16,2348)-1174;
                    }
                }
                s.road.Add(new Coach {id=i,x=x,dir=dir,cruise=13.1f,speed=9});
            }
        }
        void Drive()
        {
            for(int j=s.road.Count-1;j>=0;j--)
            {
                var o=s.road[j];
                o.previous=o.x; o.previousDirection=o.dir;
                if(o.Bus && o.id>=s.shuttles && Passengers(o.id)==0) { s.road.RemoveAt(j); continue; }
                if(o.hold>0)
                {
                    o.speed=0; o.door-=Dt;
                    o.hold=Max(0,o.hold-Dt);
                    continue;
                }
                float space=10000, headway=4696;
                int station=-1;
                foreach(var other in s.road)
                {
                    if(o==other) continue;
                    if(o.Bus && other.Bus) headway=Min(headway,Repeat(other.Circuit-o.Circuit,4696));
                    if(other.dir!=o.dir) continue;
                    float gap=(other.x-o.x)*o.dir;
                    if(gap>0) space=Min(space,gap-o.Length-other.Length-1.65f);
                }
                for(int i=0;i<map.towns.Length;i++)
                {
                    float ahead=(map.towns[i].x-o.x)*o.dir;
                    if(ahead>0 && ahead<64 && Signal(i)<11.2f)
                    {
                        float line=ahead-o.Length-4;
                        if(line>=-.02f && line<space) { space=Max(0,line); station=-1; }
                    }
                    if(!o.Bus || o.town==i) continue;
                    float left=ahead+14;
                    if(left>=-.01f && left<space) { space=left; station=i; }
                }
                float cruise=o.cruise*(o.Bus?Clamp(.6f+.4f*headway*s.shuttles/4696,.62f,1.08f):1);
                float desired=Min(cruise*map.AlongRoad(o.x).x,Sqrt(Max(0,space)*9));
                o.speed=MoveTowards(o.speed,desired,(desired>o.speed?3.4f:7.5f)*Dt);
                float delta=Min(o.speed*Dt,Max(0,space));
                o.x+=o.dir*delta;
                o.rotation=Repeat(o.rotation+delta/(o.Bus?.51f:.34f)*Rad2Deg,360);
                if(station>=0 && space-delta<=.012f)
                {
                    o.town=station; o.x=map.towns[station].x+14*o.dir;
                    o.hold=4.2f; o.door=.36f; o.speed=0;
                }
                if(Abs(o.x)>1174)
                {
                    int dir=o.Bus?-o.dir:o.dir;
                    float x=-1173*dir;
                    bool available=true;
                    foreach(var other in s.road)
                        if(o!=other && dir==other.dir && Abs(other.x-x)<o.Length+other.Length+2) available=false;
                    if(available) { o.dir=dir; o.x=x; o.town=-1; }
                    else { o.x=o.dir*1174; o.speed=0; }
                }
            }
        }

        void TransferTo(Visitor p,Vector2 destination)
        {
            int from=map.District(p.pos.x),to=map.District(destination.x);
            int a=map.Bank(p.pos),b=map.Bank(destination),dir=Math.Sign(to-from);
            if(dir==0 && a==b) return;
            var t=p.trip=new Transfer {from=from,to=to,side=b,dir=dir,ski=dir==0 && p.onSnow && s.bridges[from]>0};
            float offset=(p.id%5-2)*.46f;
            void At(int town,int sign,float wide=7,float dx=0) =>
                t.points.Add(map.Beside(map.towns[town].x+offset+dx,sign*wide));
            void Cross(int town,int start,int finish)
            {
                if(start==finish) return;
                At(town,start);
                if(town==from) t.zebra=t.points.Count;
                else t.zebra2=t.points.Count;
                At(town,finish);
            }
            if(t.ski)
            {
                At(from,a,a<0?32:39,43+a*1.25f);
                At(to,b,b<0?32:39,43+a*1.25f);
            }
            else
            {
                At(from,a,a<0?19:29);
                if(dir!=0)
                {
                    Cross(from,a,dir);
                    At(from,dir);
                    t.stop=t.points.Count;
                    At(from,dir,7,dir*14);
                    At(to,dir);
                    Cross(to,dir,b);
                }
                else Cross(from,a,b);
                At(to,b,b<0?19:29);
            }
            p.Enter(Activity.Crossing);
        }
        public static float Deck(float d)=>5.85f*Min(SmoothStep(0,1,(d+31)/24),SmoothStep(0,1,(38-d)/22));
        public float CrossingHeight(Visitor p)
        {
            float d=map.Offset(p.pos);
            if(p.trip?.ski==true) return .16f+(p.trip.next==0?0:Deck(d));
            return d>9 && d<20?.48f:.16f;
        }

        void Travel(Visitor p)
        {
            var t=p.trip;
            if(p.mode==Activity.Waiting)
            {
                if(AfterHours && p.evening!=s.day && !p.homebound)
                {
                    t.dir=0; t.stop=t.zebra=t.zebra2=-1;
                    t.points.Clear(); t.next=0;
                    t.points.Add(map.Beside(map.towns[t.from].x,map.Bank(p.pos)<0?-20:29));
                    p.Enter(Activity.Crossing);
                    return;
                }
                var spot=PlatformSlot(t.from,t.dir,t.slot);
                if(Walk(p,spot,2.5f,.06f,true))
                {
                    p.speed=0;
                    p.heading=Vector2.Lerp(p.heading,(map.Beside(p.pos.x,0)-p.pos).normalized,.21f).normalized;
                }
                if(t.rank!=0) return;
                foreach(var o in s.road)
                {
                    if(!o.Bus || o.id>=s.shuttles || o.dir!=t.dir || o.town!=t.from || o.hold<=.1f || o.door>0 ||
                       Passengers(o.id)>=BusSeats) continue;
                    o.door=.24f;
                    p.bus=o.id; p.pos=o.Position(map); p.heading=map.AlongRoad(o.x)*o.dir;
                    p.rideWait=p.time; s.busWait+=p.time;
                    p.Enter(Activity.Bus);
                    SeatPassengers(o.id);
                    break;
                }
                return;
            }
            if(p.mode==Activity.Bus)
            {
                foreach(var o in s.road) if(o.id==p.bus)
                {
                    p.pos=o.Position(map); p.heading=map.AlongRoad(o.x)*o.dir; p.speed=o.speed;
                    if(o.hold<=0 || o.town!=t.to) return;
                    p.bus=-1; p.coachSeat=0; s.busRides++; s.cash+=8; s.books.buses+=8;
                    p.pos=map.Beside(map.towns[t.to].x+14*t.dir,t.dir*7);
                    p.speed=0;
                    p.Enter(Activity.Crossing);
                    break;
                }
                return;
            }
            if(t.next==t.points.Count)
            {
                if(t.ski) s.bridgeRides++;
                p.trip=null;
                if(p.homebound) p.Enter(Activity.Leave);
                else if(p.party!=-1) p.Enter(Activity.ToParty);
                else if(AfterHours && p.evening!=s.day || !net.active.Contains(p.Leg.lift) ||
                    p.tour!=null && RouteFor(p.tour.Current)==null) PlanTrip(p);
                else Approach(p);
                return;
            }
            if(!t.traversing && (t.next==t.zebra || t.next==t.zebra2))
            {
                int town=t.next==t.zebra?t.from:t.to;
                if(Signal(town)>5.7f) { p.speed=0; return; }
                foreach(var o in s.road)
                    if(Abs(o.x-map.towns[town].x)<(o.Bus?8.6f:5.8f)) { p.speed=0; return; }
                t.traversing=true;
            }
            if(!Walk(p,t.points[t.next],t.next==0?3.45f:t.ski?5.4f:t.traversing?3.2f:2.8f,.3f,t.next!=0)) return;
            t.traversing=false;
            p.onSnow=t.ski;
            if(t.next++==t.stop)
            {
                p.ticket=++s.tickets;
                p.speed=0; p.onSnow=false;
                p.Enter(Activity.Waiting);
            }
        }
    }
}
