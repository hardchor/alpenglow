using System;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckBookings()
        {
            count=0; v=Valley.Read();
            Bookings();
            Debug.Log($"PASS bookings {count} checks");
        }
        static void Bookings()
        {
            var g=Resort(0,100000);
            var hotel=g.Construct(g.Plots("lodge",g.s.runs[0].Finish)[0]);
            Check(hotel!=null,"build a hotel");
            g.s.visitorId=70;
            g.s.day=2;
            g.s.fare+=6;
            // A guest whose reservation was made yesterday. The room and pass
            // prices must survive a new tariff, loading and a delayed arrival.
            string ticket="{\"profile\":45,\"name\":\"Anna P.\",\"board\":true,\"jacket\":6,"+
                "\"group\":45,\"skill\":0,\"lessons\":2,\"visits\":1,\"pass\":52,\"hotel\":"+hotel.id+
                ",\"price\":"+hotel.Price(v)+"}";
            int price=hotel.Price(v);
            JsonUtility.FromJsonOverwrite("{\"stays\":{\"due\":["+ticket+"],\"next\":[]}}",g.s);
            g.SetPrice(hotel,2);
            var h=Season.Restore(v,g.Save());
            var l=h.s.lifts[0];
            Check(h.Toggle(l) && h.Spawn()==null && h.s.books.venues==0,"no check-in without a route");
            h.Toggle(l);
            var guest=h.Spawn();
            Check(guest.name=="Anna P." && guest.id==71 && guest.skill==1 && guest.board && guest.jacket==6 &&
                guest.passPrice==52 && h.s.books.venues==price,"returning visitor, paid lessons and price lock");
            Check(guest.profile==45 && guest.visits==2 && guest.lessons==2 && !guest.trained &&
                h.s.stays.graduates==1 && h.s.stays.due.Count==0 && h.Shop(hotel.id).occupied==1,"skill advances once at next check-in");
            h=Season.Restore(v,h.Save());
            Check(h.s.stays.regulars==1 && h.s.books.venues==price && h.s.books.passes==52 &&
                h.s.stays.graduates==1 && h.Person(71).profile==45,"loading does not charge or graduate twice");
            ReturningPair();
            RoomCapacity();
            GroupLunch();
            WinterContracts();
        }

        static void AtDoor(Season g,Visitor p,Building b)
        {
            p.trip=null;
            p.plan=Array.Empty<Leg>(); p.step=0;
            p.pos=b.Local(0,b.spec.size*.88f+1.4f);
            p.service=b.id; p.menu=b.tariff; p.quote=b.Price(v);
            p.Enter(Activity.Visit);
            g.Step();
            Check(p.mode==Activity.Break && p.service==b.id && p.quote==0,"paid at "+b.name);
        }
        static Season Tomorrow(Season g)
        {
            g.s.people.Clear();
            g.s.tick=Season.MidnightToMorning-1;
            var copy=Season.Restore(v,g.Save());
            copy.Step();
            Check(copy.s.tick==0 && copy.s.day==g.s.day+1,"next opening");
            return copy;
        }
        static void ReturningPair()
        {
            var g=Resort(0,200000);
            g.s.opening=true;
            var r=g.s.runs[0];
            var lodge=g.Construct(g.Plots("lodge",r.Finish)[0]);
            var school=g.Construct(g.Plots("school",r.Finish)[0]);
            var cafe=g.Construct(g.Plots("cafe",r.Finish)[0]);
            var p=g.Spawn();
            p.segment=GuestKind.Enthusiast; p.bring=false; p.group=0;
            p.skill=0; p.lessons=1; p.mood=96;
            g.s.reviews.Add(new Review{person=p.id,profile=p.profile});
            var t=g.BookReturn(p);
            Check(t.hotel==lodge.id && t.price==lodge.Price(v) && t.pass==52 && g.s.stays.next.Count==2 &&
                g.s.reviews[0].invited && g.BookReturn(p)==null && g.s.books.venues==0,"one invitation, two locked quotes, no advance charge");
            AtDoor(g,p,school);
            Check(t.lessons==2 && g.s.lessons==1 && g.s.stays.next.Count==2 && p.skill==0,"update existing reservation after a paid lesson");
            AtDoor(g,p,cafe);
            Check(t.favorite==cafe.id && p.favorite==cafe.id,"remember favorite table");
            g.s.fare+=6;
            g.SetPrice(lodge,2);
            var next=Tomorrow(g);
            Check(next.s.stays.due.Count==2 && next.s.stays.next.Count==0,"preserve the party until check-in");
            var invited=next.Spawn(0,null,true);
            Check(invited.profile!=p.profile && next.s.stays.due.Count==2,"an event invitation does not consume a reservation");
            var rider=next.Spawn();
            next=Season.Restore(v,next.Save());
            rider=next.Person(rider.id);
            var friend=next.Spawn();
            var hotel=next.Shop(lodge.id);
            Check(rider.id!=p.id && rider.name==p.name && rider.profile==p.profile && rider.jacket==p.jacket &&
                rider.board==p.board && rider.favorite==cafe.id && rider.skill==1 && rider.visits==2,"returning visitor identity");
            Check(next.Companion(rider)==friend && next.Companion(friend)==rider && friend.segment==GuestKind.Friends &&
                friend.visits==1 && friend.profile==friend.id && friend.group==rider.group,"pair survives mid-arrival reload");
            Check(rider.passPrice==52 && friend.passPrice==52 && next.s.books.passes==162 &&
                next.s.stays.arrivals==2 && next.s.stays.regulars==1,"honour quoted passes");
            Check(hotel.occupied==2 && hotel.visitsToday==2 && hotel.soldToday==2*t.price && next.s.books.venues==2*t.price &&
                next.Booked(hotel.id)==0 && next.s.stays.due.Count==0,"charge once for each bed, separate from walk-ins");
            rider.mood=95;
            var third=next.BookReturn(rider);
            Check(third!=null && next.s.stays.next.Count==1,"group does not generate another invitation");
            var closed=Tomorrow(next);
            closed.Toggle(closed.Shop(hotel.id));
            var dayGuest=closed.Spawn();
            Check(dayGuest.visits==3 && dayGuest.hotel==0 && closed.Shop(hotel.id).occupied==0 &&
                closed.s.books.venues==0 && closed.s.books.passes==58,"closed hotel admits paying day skier");
            var sold=Tomorrow(next);
            Check(sold.SellFacility(sold.Shop(hotel.id)) && sold.Spawn().hotel==0 && sold.s.books.venues==0,"removed hotel cannot collect");
        }
        static void RoomCapacity()
        {
            var g=Resort(0,200000);
            var hotel=g.Construct(g.Plots("lodge",g.s.runs[0].Finish)[0]);
            g.s.opening=true;
            Check(hotel.Beds==15 && g.BookingLimit==24 && g.Hire(true) && g.BookingLimit==32,"room and guest limits");
            for(int i=1;i<=35;i++)
            {
                var p=g.Spawn();
                p.lessons=1; p.group=p.id; p.bring=false; p.mood=92;
                var t=g.BookReturn(p);
                if(i==16) Check(t!=null && t.hotel==0 && g.ReservedBeds(hotel)==15,"day booking after fifteen rooms");
                if(i==17) Check(g.Upgrade(hotel) && hotel.Beds==20,"twenty rooms");
                if(i==23) Check(g.Upgrade(hotel) && hotel.Beds==25,"twenty-five rooms");
            }
            Check(g.s.stays.next.Count==32 && g.ReservedBeds(hotel)==25,"booking limit and upgraded capacity");
            var next=Tomorrow(g);
            next.Advance(23*33);
            Check(next.s.stays.due.Count==0 && next.s.stays.arrivals==32 && next.Shop(hotel.id).occupied==25,
                "scheduled arrivals consume the queue");
            var last=Resort();
            last.s.opening=true;
            for(int i=0;i<12;i++)
            {
                var p=last.Spawn();
                p.lessons=1; p.bring=false; p.group=i==11?0:p.id; p.mood=92;
                last.s.reviews.Add(new Review {person=p.id});
                last.BookReturn(p);
            }
            Check(last.s.stays.next.Count==12 && !last.s.reviews.Last().invited,"last ticket cannot promise a guest");
        }
        static void GroupLunch()
        {
            var g=Resort(0,100000);
            g.s.opening=true;
            g.Build(1);
            var people=Enumerable.Range(0,22).Select(i=>g.Spawn()).ToArray();
            var first=people.FirstOrDefault(p=>g.Companion(p)!=null && p.segment==GuestKind.Family);
            Check(first!=null,"family arrivals");
            var child=g.Companion(first);
            Check(child.skill==0 && child.plan.Select(l=>l.Id).SequenceEqual(first.plan.Select(l=>l.Id)),"family chooses the same itinerary");
            var cafe=g.Construct(g.Plots("cafe",g.s.runs[0].Finish)[0]);
            AtDoor(g,first,cafe);
            Check(first.recovery>=18 && first.recovery<=31 && first.favorite==cafe.id,"allow ten extra seconds to meet");
        }
        static void WinterContracts()
        {
            var g=Resort(0,100000);
            float cost=g.Daily, factor=g.DemandFactor;
            var normal=g.Appeal(1);
            Check(g.Appeal(3).family==normal.family+3 && g.Appeal(15).family==normal.family+3 &&
                g.Appeal(22).family==normal.family,"school holidays draw families");
            Check(g.Hire(true) && !g.Hire(true) && g.StaffCost==135 && g.DemandFactor>factor,"hosts boost demand");
            Check(g.Hire(false) && !g.Hire(false) && g.StaffCost==315 && g.Daily==cost+315,"single operating charge");
            g.s.opening=true;
            g.s.day=28;
            g.s.tick=Season.LastLift-1;
            g.Step();
            Check(Math.Abs(g.s.books.running-(cost+315.0)/Season.LastLift)<.00001,"charge only while open");
            var next=Tomorrow(g);
            Check(next.StaffCost==0 && next.Daily==cost && !next.s.hosts && !next.s.maintenance,"winter contracts expire");
        }
    }
}
