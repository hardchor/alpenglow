using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Evening
    {
        public int day, run, tickets, slots, host=-1, paid, cover;
        public int[] admissions=new int[3];
    }
    public sealed partial class ResortData
    {
        public Evening show=new();
        public int litWeek;
    }
    public sealed partial class Season
    {
        public const int LightsFee=310;
        public readonly int[] PromoFees={128,42,88}, PromoCover={36,11,20};
        public readonly Chalet[] clubs=new Chalet[3];
        public float Rush => SmoothStep(0,1,(Hours-5)/3);
        public Journey NightTrip { get; private set; }
        public Vector2 StageCentre
        {
            get {
                var a=clubs[1].at; var b=clubs[2].at;
                return (a+b)*.5f+Valley.Right((b-a).normalized)*6.52f;
            }
        }
        public float StageYaw => Valley.Yaw(Valley.Right((clubs[2].at-clubs[1].at).normalized));
        void RefreshLighting()
        {
            NightTrip=null;
            if(s.show.run<=0 || s.tick>=NightSki) return;
            foreach(var trip in net.trips)
                if(trip.Includes(s.show.run) && (NightTrip==null || trip.distance<NightTrip.distance)) NightTrip=trip;
        }
        public bool BookLights(Piste r)
        {
            if(r==null || Get(r.id)!=r || s.show.run!=0 || s.tick>=7*Hour || !net.active.Contains(r.id) ||
                s.incident?.facility==r.id || !Spend(LightsFee,true)) return false;
            s.show.run=r.id; s.show.day=s.day;
            RefreshLighting();
            Revision++;
            Notify(r.name+"    Floodlights booked");
            return true;
        }
        void LateArrivals()
        {
            var show=s.show;
            if(AfterHours || show.run<=0 || show.slots>=16 || s.tick<7*Hour+show.slots*4*Hz) return;
            show.slots++;
            if(NightTrip!=null && Trail(show.run).quality>=55 && Spawn(NightTrip.skill,NightTrip)!=null)
            {
                show.tickets++;
                StyleCredit(4);
                Credit(1);
            }
            if(show.slots==16) Record($"Floodlights    {show.tickets}/16 passes    €{show.tickets*34-LightsFee}");
        }
        public bool Promote(int club)
        {
            if(club<0 || club>2 || s.tick>=7*Hour || s.show.host!=-1 || !Spend(PromoFees[club],true)) return false;
            s.show.host=club;
            Notify(clubs[club].apres+"    Cover starts at 15:00");
            return true;
        }
        public Vector2 Terrace(int index,int slot)
        {
            var b=clubs[index];
            return Valley.Local(b.at,Valley.Forward(b.yaw),-((slot%5-2)*2.22f+(slot>=5?.41f:0)),
                b.scale*8.83f+1.96f+(slot>=5?2.36f:0));
        }

        // Pair the two rows of dancers with the nearest side of the chalet steps.
        public const float RackSeconds=.9f;
        public Vector3 Rack(int club,int seat)
        {
            var b=clubs[club];
            int slot=seat%5*2+seat/5;
            float x=(slot<5?3.96f:-3.96f)+(2-slot%5)*.39f;
            return map.Ground(b.at)+Quaternion.Euler(0,b.yaw,0)*new Vector3(x,.3405f,8.35f)*b.scale;
        }

        public Vector2 RackStop(int club,int seat)
        {
            var point=Rack(club,seat);
            return Valley.Local(new Vector2(point.x,point.z),Valley.Forward(clubs[club].yaw),.18f,.54f);
        }

        bool AtRack(Visitor p,RackStep action)
        {
            var stop=RackStop(p.party,p.seat);
            if(p.rack!=action)
            {
                if(!Walk(p,stop,p.onSnow?4.1f:2.6f,.035f,p.rack==RackStep.ToRack)) return false;
                p.rack=action;
                p.rackTime=0;
                p.speed=0;
                p.onSnow=false;
                p.detour=null;
            }
            p.heading=Valley.Forward(MoveTowardsAngle(Valley.Yaw(p.heading),clubs[p.party].yaw+180,Dt*540));
            p.rackTime+=Dt;
            return p.rackTime>=RackSeconds;
        }

        bool Invite(Visitor p)
        {
            if(p.trip!=null || p.partied==s.day || map.District(p.pos.x)!=2 || Hours<3.5f || s.tick>LastDance-29*Hz ||
                Dist(p.pos,clubs[1].at)>245 || Hosting("lunch")) return false;
            int host=s.show.host;
            if(Random01()>=(p.segment==GuestKind.Friends?.46f:.07f)+Rush*(host<0?.43f:.61f)+(AfterHours?.31f:0)) return false;
            int winner=-1,seat=-1;
            float best=float.NegativeInfinity;
            for(int i=0;i<3;i++)
            {
                if(i==0 && p.mood<65 && p.evening==0) continue;
                float score=Random01()+(host==i && s.tick>=7*Hour-55*Hz?(i==1?.93f:i==2?.75f:.55f):0);
                if(i==0) score+=Rush*.52f-.31f+(p.evening>0?.16f:0);
                if(i==2 && p.segment==GuestKind.Friends) score+=1.2f;
                if(i==0 && p.segment==GuestKind.Luxury) score+=.75f;
                if(score<best) continue;
                for(int j=0;j<10;j++)
                {
                    int slot=(p.id*3+j)%10;
                    var point=Terrace(i,slot);
                    if(map.Offset(point)>-8.3f || snow.At(point)?.edge>.5f) continue;
                    bool available=true;
                    foreach(var q in s.people) if(q.party==i && q.seat==slot) { available=false; break; }
                    if(!available) continue;
                    winner=i; seat=slot; best=score; break;
                }
            }
            if(winner<0) return false;
            p.party=winner; p.seat=seat; p.service=p.quote=0;
            p.plan=Array.Empty<Leg>(); p.step=0; p.wait=p.bank=0;
            p.Enter(Activity.ToParty);
            TransferTo(p,RackStop(winner,seat));
            return true;
        }
        void Dance(Visitor p)
        {
            if(p.mode==Activity.ToParty && p.time>155 || s.tick>=LastDance || p.mode==Activity.Party && p.time>p.recovery)
            {
                p.party=-1; ContinueTrip(p); return;
            }
            var spot=Terrace(p.party,p.seat);
            if(p.mode==Activity.ToParty)
            {
                if(Abs(map.Offset(p.pos))<39) p.onSnow=false;
                if(p.rack!=RackStep.ToFloor)
                {
                    if(!AtRack(p,RackStep.Stow)) return;
                    p.rack=RackStep.ToFloor;
                }
                if(!Walk(p,spot,2.6f,.18f,true)) return;
                p.Enter(Activity.Party);
                p.partied=s.day; p.onSnow=false; p.speed=0;
                p.recovery=p.segment==GuestKind.Friends && s.tick>=7*Hour?(LastDance-s.tick)*Dt:
                    16+Random01()*18+Rush*(19+Random01()*21);
                s.show.admissions[p.party]++;
                bool ticket=s.show.host==p.party && s.tick>=7*Hour;
                if(ticket)
                {
                    int price=PromoCover[p.party];
                    s.show.paid++; s.show.cover+=price;
                    s.cash+=price; s.books.venues+=price;
                }
                p.mood=Min(100,p.mood+(ticket?(p.party==1?9:p.party==2?5:2):3));
                s.reputation=Lerp(s.reputation,p.mood,.016f);
            }
            // Reserve the end of the visit for the walk back and pickup. Keep
            // closing time and the guest's original departure deadline.
            float left=Min(p.recovery-p.time,(LastDance-s.tick)*Dt);
            // Allow 0.28 s to accelerate to walking pace and 0.8 s to turn
            // and step clear of the raised deck before resuming the trip.
            if(p.rack==RackStep.None && left<=RackSeconds+.28f+.8f+Dist(spot,RackStop(p.party,p.seat))/2.6f)
            {
                p.rack=RackStep.ToRack;
                p.rackTime=0;
            }
            if(p.rack==RackStep.StepAway)
            {
                var outward=Valley.Forward(clubs[p.party].yaw);
                var clear=RackStop(p.party,p.seat)+outward*1.35f;
                Walk(p,clear,2.6f,.06f,true);
                p.heading=outward;
                return;
            }
            if(p.rack!=RackStep.None)
            {
                if(p.rack==RackStep.ToRack) p.rackTime+=Dt;
                if(AtRack(p,RackStep.Collect)) p.rack=RackStep.StepAway;
                return;
            }
            p.heading=Valley.Forward(MoveTowardsAngle(Valley.Yaw(p.heading),Valley.Yaw(StageCentre-p.pos),Dt*370));
        }
    }
}
