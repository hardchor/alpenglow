using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckStories()
        {
            count=0; v=Valley.Read();
            var g=Resort();
            Check(g.s.favourites.Count==0 && g.BeginClass()==null,"a ski school is required");
            var school=g.Construct(g.Plots("school",g.s.lifts[0].bottom).First());
            var teacher=g.BeginClass();
            Check(teacher!=null && teacher.Instructor && g.s.people.Count==4 && g.s.guests==3,"one teacher and three paying learners");
            var kid=g.s.people[1];
            int id=kid.profile,guide=teacher.id;
            Check(!g.Pin(teacher) && g.Pin(kid) && !g.Pin(kid),"follow a pupil once");
            Check(g.s.people.All(p=>p.group==guide && p.plan[0].lift==teacher.plan[0].lift),"same route from school");
            Check(g.BeginClass()==null && g.RemovalIssue(school)!=null,"one class and an occupied school");
            bool saved=false;
            int onLift=0,downhill=0;
            for(int i=0;i<Season.LastLift;i++)
            {
                g.Step();
                if(g.s.people.Any(p=>p.group==guide && p.mode==Activity.Lift))
                {
                    if(!saved) { g=Season.Restore(v,g.Save()); saved=true; }
                    onLift++;
                }
                if(g.s.people.Count(p=>p.group==guide && p.mode==Activity.Ski)>=2) downhill++;
                if(g.s.classFinishes==3) break;
            }
            var log=g.s.favourites.Single();
            Check(saved && onLift>0 && downhill>0 && g.s.classFinishes==3,"group shares real lift and slope");
            Check(log.profile==id && log.lessons>=1 && log.entries.Any(e=>e.Contains("Lesson")),"record the completed lesson");
            Check(g.BeginClass()==null,"no duplicate class");
            var guest=g.FindGuest(log);
            Check(guest!=null && !g.InviteBack(log),"cannot duplicate guest");
            g.Advance(Season.MidnightToMorning-g.s.tick);
            g=Season.Restore(v,g.Save());
            log=g.s.favourites.Single();
            if(!g.s.stays.due.Any(b=>b.profile==id))
            {
                Check(g.InviteBack(log),"reinvite departed guest");
                g.Advance(Season.MidnightToMorning);
            }
            for(int i=0;i<Season.LastLift && g.FindGuest(log)==null;i++) g.Step();
            guest=g.FindGuest(log);
            Check(guest?.visits>1 && guest.name==log.name && guest.lessons>=1 && guest.jacket==log.jacket,"recognise pupil on return");
            Check(!g.InviteBack(log) && g.Unpin(log) && g.s.favourites.Count==0,"remove only the story");
            Check(g.Person(guest.id)==guest,"removing a favourite leaves the visitor");
            var friends=Resort();
            var a=friends.Spawn(); var b=friends.Spawn();
            b.group=a.group=a.profile; a.segment=b.segment=GuestKind.Family;
            a.skill=0; a.lessons=2;
            Check(friends.Pin(a) && friends.Pin(b) && friends.TravelMate(friends.Story(a))==friends.Story(b),"family link");
            friends=Season.Restore(v,friends.Save());
            var fam=friends.s.favourites.Single(o=>o.profile==a.profile);
            friends.s.people.Clear(); friends.s.stays.next.Clear();
            double money=friends.s.cash;
            Check(friends.InviteBack(fam,true) && friends.s.stays.next.Count==2 && friends.s.cash==money-2*Season.InviteFee &&
                !friends.InviteBack(fam,true),"reserve both together and charge once");
            friends=Season.Restore(v,friends.Save());
            friends.Advance(Season.MidnightToMorning+160);
            var adult=friends.s.people.Find(p=>p.profile==b.profile);
            var child=friends.s.people.Find(p=>p.profile==a.profile);
            Check(adult!=null && child!=null && friends.Companion(child)==adult && child.skill==1 &&
                friends.Story(child).reached==2,"family returns and reaches goal");
            var extra=Resort();
            var p=extra.Spawn();
            extra.Pin(p);
            var entry=extra.s.favourites.Single();
            extra.s.people.Clear();
            extra.s.fare=64;
            Check(extra.InviteBack(entry) && !extra.InviteBack(entry) && extra.s.stays.next.Single().pass==64,"invitation fixes tariff");
            extra.s.favourites.Add(entry);
            try { Season.Restore(v,extra.Save()); throw new Exception("accepted duplicate journal"); }
            catch(InvalidDataException) { count++; }
            Debug.Log($"PASS stories {count} checks    lift {onLift} ticks    multiple riders skiing {downhill} ticks");
        }
    }
}
