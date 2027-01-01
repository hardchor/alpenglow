using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Flags] public enum DayKey { None=0, Left=1, Right=2, Go=4, Wait=8, Race=16, Hut=32, Party=64, Assist=128, Meet=256 }

    // Only these inputs cross the wire. Player order and simultaneous actions are
    // resolved by slot, never by arrival order, local camera or frame rate.
    public readonly struct DayFrame
    {
        public readonly int mask,a,b,c;
        public DayFrame(int mask,int a,int b,int c)
        {
            this.mask=mask; this.a=a; this.b=b; this.c=c;
        }
        public int this[int i]=>i==0?a:i==1?b:c;
        public static int Pack(Control input,DayKey key=0)=>
            (RoundToInt(Clamp(input.turn,-1,1)*127)&255)|(input.tuck?256:0)|
            (input.brake?512:0)|(input.skate?1024:0)|((int)key<<11);
        public Control Ski(int i)=>new(-1-i,unchecked((sbyte)this[i])/127f,
            (this[i]&256)!=0,(this[i]&512)!=0,(this[i]&1024)!=0);
    }

    public sealed class DayRider
    {
        public readonly int slot;
        public string Name=>slot switch {0=>"Josh",1=>"Paul",_=>"Burkhard"};
        public bool Board=>slot==1;
        public DayRider(int slot) { this.slot=slot; }
        public Slalom run;
        public int next,departure,completed,points,falls,wins,visited,finds;
        public int follow=-1;
        public bool foundJump;
        public float best,vertical;
        public bool waiting,direct,skip;
        public Visitor stop,queue;
        public Visitor Body=>stop??queue??run.ride?.passenger??run.rider;
        public bool AtBase=>run.finished && run.ride==null;
        public float Best=>Max(best,run.Longest);
        public int Total=>points+(run.finished?0:run.Form.points);
        public string Status=>stop!=null?(stop.Dancing?"Après-ski":"Hut"):
            queue!=null?"In line":run.ride!=null?"Riding up":AtBase?"Base":Body.mode==Activity.Fall?"Getting up":run.course.run.name;
    }

    public sealed class SkiDay
    {
        public readonly Season game;
        public readonly DayRider[] team={new(0),new(1),new(2)};
        public readonly Building hut;
        public int Tick {get; private set;}
        public bool Lobby {get; private set;}
        public int Active {get; private set;}
        public int Invite {get; private set;}=-1;
        public int Accept {get; private set;}
        public int Racing {get; private set;}
        public int Remaining {get; private set;}
        string news;
        Visitor invitation;
        public string NewsFor(DayRider viewer)
        {
            if(invitation==null) return news;
            // Each client gets the same event, but only riders free to move
            // to a different stop can act on its invitation.
            if(RiderFor(invitation)==null || viewer.stop?.mode==invitation.mode) return null;
            if(!viewer.AtBase || InRace(viewer.slot)) return news;
            return news+(invitation.Dancing?"   ·   P to join":"   ·   H to join");
        }
        int opening,newsEnd,invitePiste,finished;
        readonly float[] times=new float[3];
        public int Count=>game.s.runs.Count;
        public Piste Slope(int n)=>game.s.runs[n];
        public Lift Feeder(int n)=>game.s.lifts.Find(l=>l.plan==Slope(n).plan);
        public bool Here(int i)=>(Active&(1<<i))!=0;
        public DayRider RiderFor(Visitor body)
        {
            foreach(var rider in team)
                if(Here(rider.slot) && rider.Body==body) return rider;
            return null;
        }
        public bool InRace(int i)=>(Racing&(1<<i))!=0;
        public string Challenge=>Slope(invitePiste).name;
        public string Surface(int n)=>Slope(n).plan switch {1 or 6=>"Bumps",2=>"Ice",5=>"Jumps",3 or 7=>"Powder",_=>"Groomed"};
        public float Drop=>team[0].vertical+team[1].vertical+team[2].vertical;
        public int Stamps
        {
            get
            {
                int count=0;
                for(int marks=team[0].visited|team[1].visited|team[2].visited;marks!=0;marks&=marks-1) count++;
                return count;
            }
        }
        public const int Shortcut=1, Drift=2, Kicker=4, Friends=8;
        public int Finds=>team[0].finds|team[1].finds|team[2].finds;
        public string Tip
        {
            get
            {
                if((Finds&Shortcut)==0) return "Cut a bend through the trees in Direct. Rejoin after 10 m.";
                if((Finds&Drift)==0) return "Link three turns in powder without braking.";
                if((Finds&Kicker)==0) return "Tuck left on "+game.s.runs.Find(r=>r.plan==7).name+" for a hidden jump.";
                if((Finds&Friends)==0) return "Meet a friend on the dance floor at après-ski.";
                return Stamps==Count?"All eight pistes and all four discoveries!":"Try a piste nobody has skied yet.";
            }
        }
        void Find(DayRider p,int item,string label)
        {
            if((p.finds&item)!=0) return;
            p.finds|=item;
            p.points+=150;
            Say(p.Name+"   ·   "+label+"   +150");
        }
        public SkiDay(Valley map)
        {
            game=Season.Playground(map);
            foreach(var r in game.s.runs)
            {
                var sites=game.Plazas(r);
                if(sites.Count==0) continue;
                var plaza=game.Construct(sites[0]);
                if(plaza!=null) hut=game.RentLot(plaza,1,"restaurant");
                if(hut!=null) break;
            }
            game.snow.PracticeSnow(5);
            game.s.tick=Season.Hour/2;
        }
        void Say(string s,Visitor stop=null)
        {
            news=s; invitation=stop; newsEnd=Tick+5*Season.Hz;
        }
        void Start(DayRider p,int n,int delay)
        {
            var run=p.run=game.FreeSki(Slope(n),p.Board,!p.direct);
            run.count=delay;
            p.queue=p.stop=null; p.waiting=p.skip=p.foundJump=false;
            var rider=run.rider;
            rider.id=1001+p.slot;
            rider.name=p.Name;
            rider.profile=p.slot==0?1:p.slot+2;
            rider.jacket=p.slot switch {0=>0,1=>2,_=>4};
            rider.pos+=Valley.Right(run.course.start.dir)*((p.slot-1)*1.45f);
            p.next=n;
        }

        void Stop(DayRider p,bool dance)
        {
            if(!dance && hut==null) return;
            var body=p.run.rider;
            var v=p.stop=new Visitor{id=body.id,profile=body.profile,jacket=body.jacket,
                board=p.Board,name=p.Name,seat=p.slot,party=dance?1:-1};
            v.mode=dance?Activity.Party:Activity.Break;
            if(dance)
            {
                v.pos=game.Terrace(1,v.seat);
                v.heading=(game.StageCentre-v.pos).normalized;
            }
            else
            {
                v.seat=p.slot*2;
                v.service=hut.id;
                v.pos=hut.Seat(v.seat);
                v.heading=-hut.Forward*hut.SeatSide(v.seat);
            }
            p.waiting=true;
            Say(p.Name+(dance?" is at après-ski":" is at the mountain hut"),v);
        }

        void Finish(DayRider p)
        {
            var r=p.run;
            p.best=Max(p.best,r.Longest);
            p.falls+=r.Falls;
            if(!r.timeout)
            {
                p.completed++;
                p.points+=r.Form.points;
                p.visited|=1<<p.next;
                p.vertical+=Max(0,game.map.Height(r.course.start.pos)-game.map.Height(r.course.finish.pos));
            }
            if(InRace(p.slot))
            {
                times[p.slot]=r.timeout?float.PositiveInfinity:r.Score;
                finished|=1<<p.slot;
            }
            p.next=(p.next+1)%Count; p.departure=Tick+9*Season.Hz;
            p.waiting=false;
        }

        void Challenges(DayFrame frame)
        {
            Racing&=Active; Accept&=Active;
            if(Invite>=0 && !Here(Invite)) Invite=-1;
            if(Racing!=0 && (Racing&(Racing-1))==0)
            {
                Racing=0; Say("Race cancelled   ·   Rider left"); return;
            }
            if(Racing!=0)
            {
                if((finished&Racing)!=Racing) return;
                int winner=-1; float best=float.PositiveInfinity;
                for(int i=0;i<3;i++) if(InRace(i) && times[i]<best)
                    { winner=i; best=times[i]; }
                bool tie=false;
                foreach(var p in team) if(InRace(p.slot))
                {
                    if(p.slot!=winner && times[p.slot]==best) tie=true;
                    p.departure=Tick+9*Season.Hz;
                }
                if(winner>=0 && !tie)
                {
                    team[winner].wins++;
                    Say(team[winner].Name+" wins   ·   "+best.ToString("0.00")+" s");
                }
                else Say(winner<0?"Race timed out":"Dead heat");
                Racing=0; return;
            }
            for(int i=0;i<3;i++) if(Here(i) && ((DayKey)(frame[i]>>11)&DayKey.Race)!=0)
            {
                if(Invite<0)
                {
                    Invite=i; invitePiste=team[i].next; Accept=1<<i; Remaining=10*Season.Hz;
                }
                else Accept|=1<<i;
            }
            if(Invite<0 || --Remaining>0 && (Accept!=Active || (Active&(Active-1))==0)) return;
            if((Accept&(Accept-1))!=0)
            {
                Racing=Accept; finished=0;
                foreach(var p in team) if(InRace(p.slot)) Start(p,invitePiste,90);
                Say("Race   ·   "+Challenge);
            }
            else Say("No takers this time");
            Invite=-1; Accept=0;
        }

        void Base(DayRider p,DayKey key)
        {
            p.run.Coast(Season.Dt);
            if(p.stop!=null) p.stop.time+=Season.Dt;
            if(InRace(p.slot)) return;
            if((key&DayKey.Hut)!=0) { Stop(p,false); return; }
            if((key&DayKey.Party)!=0) { Stop(p,true); return; }
            if((key&DayKey.Wait)!=0) { p.waiting=!p.waiting; p.departure=Tick+9*Season.Hz; }
            if((key&(DayKey.Left|DayKey.Right))!=0)
            {
                p.next=(p.next+((key&DayKey.Left)!=0?Count-1:1))%Count;
                p.departure=Tick+9*Season.Hz;
            }
            if((key&DayKey.Meet)!=0)
                for(int j=1;j<=3;j++)
                {
                    int i=((p.follow<0?p.slot:p.follow)+j)%3;
                    if(!Here(i) || i==p.slot) continue;
                    p.follow=i;
                    var friend=team[i];
                    p.next=friend.next;
                    Say(p.Name+"   →   "+friend.Name+"   ·   "+Slope(p.next).name);
                    if(friend.AtBase && !InRace(i))
                    {
                        if(friend.stop!=null) { Stop(p,friend.stop.Dancing); return; }
                        p.departure=Tick+3*Season.Hz;
                        p.waiting=friend.waiting;
                        if(!friend.waiting) friend.departure=p.departure;
                    }
                    break;
                }
            if((key&DayKey.Go)!=0)
            {
                p.waiting=false;
                // Give friends time to follow out of a hut before the gates open.
                p.departure=Tick+(p.stop!=null?3*Season.Hz:0);
            }
            if(!p.waiting) p.stop=null;
        }

        void Transfers()
        {
            foreach(var p in team)
            {
                if(!Here(p.slot) || !p.AtBase) continue;
                if(p.stop?.Dancing==true && (p.finds&Friends)==0)
                    foreach(var q in team)
                        if(q!=p && Here(q.slot) && q.stop?.Dancing==true) Find(p,Friends,"Dance partners");
                if(p.waiting || InRace(p.slot) || Tick<p.departure-90) { p.queue=null; continue; }
                var lift=Feeder(p.next);
                var c=lift.cable;
                int lane=p.slot%c.Lanes;
                var r=p.run.rider;
                if(p.queue?.Leg.lift!=lift.id) p.queue=new Visitor{id=r.id,name=r.name,profile=r.profile,board=r.board,jacket=r.jacket,
                    mode=Activity.Queue,plan=new[]{new Leg{lift=lift.id}},lane=lane,onSnow=true,heading=c.Uphill};
                var line=p.queue;
                line.line=4.6f+Max(0,p.departure-Tick)*.05f+1.4f*(p.slot/c.Lanes);
                line.pos=c.Station(c.LaneX(lane),line.line);
                line.speed=Tick>=p.departure?0:1.5f;
            }
            // Reserve one moving carrier per line. A second party waits its turn.
            foreach(var leader in team)
            {
                if(!Here(leader.slot) || !leader.AtBase || leader.waiting || InRace(leader.slot) || Tick<leader.departure) continue;
                var lift=Feeder(leader.next);
                if(RideFor(lift)!=null) continue;
                int seat=0;
                foreach(var p in team)
                {
                    if(!Here(p.slot) || !p.AtBase || p.next!=leader.next || p.queue==null || p.waiting || InRace(p.slot)) continue;
                    p.queue=null;
                    p.run.ride=new SkiLiftRide(lift,p.run.rider,seat++);
                    if(seat>=lift.cable.seats) break;
                }
            }
            foreach(var p in team)
            {
                if(!Here(p.slot) || p.run.ride==null) continue;
                var ride=p.run.ride;
                ride.Advance(Season.Dt);
                if(ride.Progress>=1) Start(p,p.next,45);
            }
        }
        public SkiLiftRide RideFor(Lift l)
        {
            foreach(var p in team) if(Here(p.slot) && p.run.ride?.lift==l) return p.run.ride;
            return null;
        }
        // A per-tick divergence alarm, independent of display, locale and object IDs.
        public int Digest()
        {
            int hash=17;
            void Add(int x)=>hash=unchecked(hash*31+x);
            void Real(float x)=>Add(BitConverter.SingleToInt32Bits(x));
            Add(Tick); Add(Active); Add(Invite); Add(Accept); Add(Racing); Add(Remaining); Add(finished);
            foreach(var p in team) if(Here(p.slot))
            {
                var r=p.run; var b=p.Body;
                Add(p.next); Add(p.departure); Add(p.waiting?1:0); Add(p.skip?1:0); Add(p.direct?1:0);
                Add(p.completed); Add(p.visited); Add(p.finds); Add(p.follow); Add(p.Total); Add(p.wins); Add(p.falls+r.Falls);
                Add(r.count); Add(r.ticks); Add(r.penalty); Add((int)b.mode); Add(b.seat);
                Real(b.pos.x); Real(b.pos.y); Real(b.heading.x); Real(b.heading.y); Real(b.metres);
                Real(b.speed); Real(b.jump.height); Real(b.jump.vertical); Real(r.Instability);
                Real(p.Best); Real(p.vertical); Real(r.CleanMetres); Real(r.Form.spin);
            }
            return hash;
        }
        // Online rosters can change before the first confirmed downhill tick.
        public void SetLobby(int riders)
        {
            if(Tick!=0 || riders<1 || riders>7) throw new InvalidOperationException("Invalid lobby update.");
            SetRiders(riders|8);
        }
        void SetRiders(int mask)
        {
            for(int i=0;i<3;i++) if(!Here(i) && (mask&(1<<i))!=0)
            {
                // Keep earned records when the same named seat reconnects.
                var old=team[i];
                team[i]=new DayRider(i) {points=old.points,completed=old.completed,best=old.best,vertical=old.vertical,
                    wins=old.wins,falls=old.falls,visited=old.visited,finds=old.finds};
                Start(team[i],0,90);
            }
            Active=mask&7;
            Lobby=(mask&8)!=0;
        }
        public void Step(DayFrame frame)
        {
            Tick++;
            if(Tick>=newsEnd) { news=null; invitation=null; }
            // 24 minutes from the first chair to sunset. Keep the slopes open after dusk.
            int elapsed=Tick-opening;
            game.s.elapsed=elapsed;
            game.s.tick=Min(9*Season.Hour,Season.Hour/2+(int)((long)elapsed*17*Season.Hour/(48*60*Season.Hz)));
            if(elapsed%1800==1)
            {
                bool snow=elapsed/1800%9 is 4 or 5;
                game.Weather.cm=snow?12:0;
                game.Weather.sun=snow?.26f:.97f;
                game.Weather.wind=snow?32:10;
            }
            SetRiders(frame.mask);
            if(Lobby) { opening=Tick; return; }
            Challenges(frame);
            foreach(var p in team)
            {
                if(!Here(p.slot)) continue;
                var key=(DayKey)(frame[p.slot]>>11);
                if((key&DayKey.Assist)!=0)
                {
                    p.direct=!p.direct;
                    p.run.Form.guided=!p.direct;
                }
                if(p.run.ride!=null)
                {
                    if((key&DayKey.Go)!=0) p.skip=true;
                    continue;
                }
                if(p.AtBase) { Base(p,key); continue; }
                var run=p.run;
                run.Step(frame.Ski(p.slot));
                if(run.Form.gladeTotal>=10) Find(p,Shortcut,"Through the trees");
                if(run.course.run.plan is 3 or 7)
                {
                    if(run.Form.chain>=3) Find(p,Drift,"Powder turns");
                    if(run.rider.jump.flying) p.foundJump=true;
                    else if(p.foundJump)
                    {
                        if(run.rider.mode!=Activity.Fall && run.rider.lastJump.flying) Find(p,Kicker,"Hidden jump");
                        p.foundJump=false;
                    }
                }
                if(p.run.finished) Finish(p);
            }
            foreach(var p in team) if(Here(p.slot) && p.skip && p.run.ride!=null)
            {
                var l=p.run.ride.lift;
                bool all=true;
                foreach(var q in team) if(Here(q.slot) && q.run.ride?.lift==l && !q.skip) all=false;
                if(all) p.run.ride.Advance(20);
            }
            Transfers();
        }
    }
}
