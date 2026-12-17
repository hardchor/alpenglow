using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public enum GuestKind { Family, Enthusiast, Luxury, Friends, Day }

    // Only the visitor's profile and the agreed prices cross the overnight boundary.
    // The party, queue, route and position belong to the visit, not to the profile.
    [Serializable] public sealed class Booking
    {
        public int profile,group,hotel,price,pass;
        public GuestKind segment;
        public int jacket,skill,visits,lessons,favorite;
        public string name;
        public bool board;
    }
    [Serializable] public sealed class Reservations
    {
        public List<Booking> due=new(),next=new();
        public int arrivals,regulars,graduates;
    }
    public sealed partial class ResortData
    {
        public Reservations stays=new();
    }

    public sealed partial class Season
    {
        public const int BookingMax=52;
        public int BookingLimit => Min(BookingMax,12+Count("lodge")*12+(s.hosts?8:0));
        public static string SegmentName(GuestKind kind) => kind switch {
            GuestKind.Family=>"Families", GuestKind.Enthusiast=>"Enthusiasts", GuestKind.Luxury=>"Luxury",
            GuestKind.Friends=>"Friends", _=>"Day visitors"
        };
        static bool HighSeason(int day)
        {
            int d=WinterDay(day);
            return d>=3 && d<=5 || d>=10 && d<=12 || d>=15 && d<=21;
        }
        // Five weights in the same order used to choose a new arrival. The guest
        // panel can read them without consuming a single random number.
        public readonly struct Market
        {
            public readonly int family,sport,luxury,friends,day;
            public Market(int family,int sport,int luxury,int friends,int day)
            { this.family=family;this.sport=sport;this.luxury=luxury;this.friends=friends;this.day=day; }
            public int Total => family+sport+luxury+friends+day;
            public int this[int i] => i switch { 0=>family,1=>sport,2=>luxury,3=>friends,_=>day };
        }
        public Market Appeal(int day)
        {
            bool easy=false,sport=false,longRun=false,quick=false,gondola=false,centre=false,value=false,premium=false;
            foreach(var trip in net.trips)
            {
                easy|=trip.skill==0;
                sport|=trip.skill>=1;
                longRun|=trip.distance>300;
                quick|=Chair(trip.First).waiting<6;
            }
            foreach(var l in s.lifts)
            {
                gondola|=l.type=="gondola" && net.active.Contains(l.id);
                centre|=map.District(l.bottom.x)==2;
            }
            foreach(var b in s.buildings)
            {
                if(b.type!="lodge" || !b.Open) continue;
                value|=b.tariff==0;
                premium|=b.tariff==2 || b.level>1;
            }
            int style=InCareer?s.career.style:0;
            return new Market(
                2+(style==1?7:0)+(easy?2:0)+(Count("school")>0?2:0)+(s.fare<=52?1:0)+(value?1:0)+(HighSeason(day)?3:0),
                2+(style==2?7:0)+(longRun?1:0)+(sport?2:0)+(ForecastFor(day).cm>=10?2:0),
                1+(style==3?7:0)+(premium?3:0)+(gondola?2:0)+(Count("restaurant")>0?2:0),
                1+(style==4?7:0)+(s.shuttles>2?1:0)+(Count("bar")>0?2:0)+(s.show.host>=0 && s.show.day==s.day?2:0)+(centre?1:0),
                3+(s.fare<=52?2:0)+(quick?1:0)+(s.shuttles>=3?1:0));
        }
        public float DemandFactor => Clamp(.89f+Appeal(s.day).Total*.005f+(s.hosts?.1f:0)+(HighSeason(s.day)?.14f:0),.96f,1.3f);
        GuestKind Segment(int id)
        {
            var mix=Appeal(s.day);
            uint state=unchecked((s.winter.seed^((uint)id*11939u))*1664525u+1013904223u);
            double pick=state/4294967296.0*mix.Total;
            for(int i=0;i<5;i++) if((pick-=mix[i])<0) return (GuestKind)i;
            return GuestKind.Day;
        }

        public int ReservedBeds(Building hotel)
        {
            int n=0;
            foreach(var t in s.stays.next) if(t.hotel==hotel.id) n++;
            return n;
        }
        public Booking BookReturn(Visitor p)
        {
            var next=s.stays.next;
            int limit=BookingLimit;
            if(p.tour!=null || p.passPrice==0 || p.reservedDay==s.day+1 || p.evening==s.day || p.profile==0 || next.Count>=limit) return null;
            bool regular=p.visits>1 || p.lessons>0 || p.segment==GuestKind.Family || p.group!=0;
            if(p.mood<(regular?66:80) || !regular && p.id%3!=1) return null;
            bool bring=p.group==0 && p.mood>=80 && next.Count+1<limit;
            Building room=null;
            float best=float.NegativeInfinity;
            foreach(var b in s.buildings)
            {
                if(b.type!="lodge" || !b.Open || ReservedBeds(b)+(bring?1:0)>=b.Beds) continue;
                float score=(b.id==p.hotel?10:0)+(p.segment==GuestKind.Luxury?2*b.level+b.tariff:-b.tariff)-Dist(p.pos,b.pos)/400;
                if(score>best) { best=score; room=b; }
            }
            var ticket=new Booking {profile=p.profile,group=p.group!=0?p.group:p.profile,segment=p.segment,name=p.name,
                visits=p.visits,board=p.board,jacket=p.jacket,skill=p.skill,lessons=p.lessons,favorite=p.favorite,
                hotel=room?.id??0,price=room?.Price(map)??0,pass=s.fare};
            next.Add(ticket);
            p.reservedDay=s.day+1;
            if(bring)
            {
                next.Add(new Booking {group=ticket.group,hotel=ticket.hotel,price=ticket.price,pass=ticket.pass,
                    segment=p.segment==GuestKind.Family?GuestKind.Family:GuestKind.Friends});
                var note=s.reviews.Find(r=>r.person==p.id);
                if(note!=null) note.invited=true;
                if(Story(p) is GuestStory invite) NoteStory(invite,p,"Bringing a friend tomorrow.");
            }
            return ticket;
        }

        void NewArrivals()
        {
            var book=s.stays;
            book.due=book.next;
            book.next=new List<Booking>();
            book.regulars=book.arrivals=0;
            foreach(var b in s.buildings) b.occupied=0;
        }
        Vector2? Welcome(Visitor p,bool ordinary)
        {
            var book=s.stays;
            Booking t=null;
            if(ordinary && book.due.Count>0)
            {
                t=book.due[0];
                book.due.RemoveAt(0);
                book.arrivals++;
                p.passPrice=t.pass;
                if(t.profile>0)
                {
                    p.profile=t.profile;
                    p.name=t.name; p.skill=t.skill; p.jacket=t.jacket; p.board=t.board;
                    p.lessons=t.lessons; p.favorite=t.favorite;
                    p.visits=t.visits+1;
                    book.regulars++;
                    if(p.skill==0 && p.lessons>=2 || p.skill==1 && p.lessons>=4)
                    {
                        p.skill++; book.graduates++;
                        Notify(p.name+(p.skill==1?"    Ready for sport runs":"    Ready for expert runs"));
                    }
                }
            }
            Visitor mate=null;
            if(ordinary && t==null)
                foreach(var a in s.people)
                    if(a.bring && a.arrived==s.day && a.mode!=Activity.Leave && a.mode!=Activity.Home)
                    { mate=a; a.bring=false; break; }
            p.arrived=s.day;
            p.segment=t?.segment??mate?.segment??Segment(p.id);
            p.group=t?.group??mate?.group??0;
            if(ordinary && t==null && mate==null && s.tick<6*Hour &&
                (p.segment==GuestKind.Family || p.segment==GuestKind.Friends))
            {
                p.group=p.profile;
                p.bring=true;
            }
            if(ordinary && (t==null || t.profile==0))
            {
                if(p.segment==GuestKind.Family) p.skill=mate!=null?0:Min(p.skill,1);
                if(p.segment==GuestKind.Enthusiast) p.skill=Max(1,p.skill);
            }
            if(p.visits>1) Returned(p);
            if(p.segment==GuestKind.Friends) p.limit+=2;
            if(t!=null && Shop(t.hotel) is Building hotel && hotel.Open && hotel.type=="lodge" && hotel.occupied<hotel.Beds)
            {
                p.hotel=hotel.id;
                hotel.occupied++;
                Sale(hotel,t.price);
                return hotel.pos;
            }
            var other=Companion(p);
            if(other!=null && other.plan.Length>0) return Chair(other.plan[0].lift)?.bottom;
            return null;
        }
        public Visitor Companion(Visitor p)
        {
            if(p.group==0) return null;
            foreach(var m in s.people)
                if(m!=p && m.group==p.group && m.arrived==p.arrived && m.mode!=Activity.Leave && m.mode!=Activity.Home)
                    return m;
            return null;
        }
        Journey Together(Visitor p)
        {
            if(p.mode==Activity.Queue) return null;
            var mate=Companion(p);
            if(mate==null || mate.laps<p.laps || mate.plan.Length==0) return null;
            foreach(var trip in net.trips)
            {
                if(trip.legs.Length!=mate.plan.Length) continue;
                bool same=true;
                for(int i=0;i<mate.plan.Length;i++)
                {
                    var leg=trip.legs[i];
                    if(mate.plan[i].Id!=leg.Id || Abs(mate.plan[i].end-leg.end)>.001f)
                    { same=false; break; }
                }
                if(same) return trip;
            }
            return null;
        }
        void RememberVisit(Visitor p,Building b)
        {
            if(b.type=="school" && !p.trained)
            {
                StyleCredit(1);
                s.lessons++; p.lessons++; p.trained=true;
                if(Story(p) is GuestStory pupil) NoteStory(pupil,p,"Lesson "+p.lessons+" at "+b.name);
                if(p.reservedDay==0) BookReturn(p);
            }
            if(b.spec.Food)
            {
                p.favorite=b.id;
                var mate=Companion(p);
                bool meal=mate!=null && mate.service==b.id;
                if(Story(p) is GuestStory diner)
                {
                    NoteStory(diner,p,meal?"Met "+mate.name+" at "+b.name:b.name+" · "+b.spec.name);
                    if(meal) Reach(diner,p,4);
                }
                if(meal && Story(mate) is GuestStory friend) Reach(friend,mate,4);
                if(p.group!=0 && !AfterHours) p.recovery+=10;
            }
            if(b.type=="lodge") p.hotel=b.id;
            foreach(var t in s.stays.next)
                if(p.profile>0 && t.profile==p.profile)
                {
                    t.lessons=p.lessons; t.favorite=p.favorite;
                    break;
                }
        }
        void Sale(Building b,int amount)
        {
            if(b.type=="lodge") StyleCredit(3);
            if(b.type=="bar") StyleCredit(4);
            b.visits++; b.visitsToday++; b.sales+=amount; b.soldToday+=amount;
            s.services++; s.sales+=amount; s.cash+=amount; s.books.venues+=amount;
            if(b.visits==1) Notify($"{b.name}    First sale +€{amount}");
        }
    }
}
