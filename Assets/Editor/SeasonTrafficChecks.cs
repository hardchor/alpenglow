using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckClosure()
        {
            count=0; v=Valley.Read();
            string file=Environment.GetEnvironmentVariable("ALPENGLOW_RESUME_TEST");
            if(!string.IsNullOrEmpty(file))
            {
                var sim=Season.Restore(v,File.ReadAllText(file));
                var job=sim.s.jobs.Single();
                var run=sim.Trail(job.run);
                Debug.Log($"TRACE loaded {sim.Clock}, {sim.s.people.Count} guests. {job.Activity} for {job.stopped:F1}s.");
                sim.Advance(330);
                Debug.Log($"TRACE after {sim.Clock} {job.Activity} {job.travel:F1} m");
                Check(sim.Job(run.id)==job && job.travel>0,"Loaded guests clear the first pass before the 45 second recall");
            }
            ClosedPiste();
            Debug.Log($"PASS temporary closure    {count} checks");
        }

        static void ShuttleChecks()
        {
            var g=Resort();
            var s=g.s;
            s.opening=true;
            for(int i=0;i<4;i++)
                for(int dir=-1;dir<=1;dir+=2)
                {
                    var p=v.Shelter(i,dir);
                    var stop=g.PlatformSlot(i,dir,0);
                    var side=v.ShelterAxis(i,dir);
                    Check(Abs(v.Offset(p)-9.22f*dir)<.001f && Abs(p.x-v.towns[i].x-14*dir)<.001f,"stop on local bank");
                    Check(Abs(Vector2.Dot(stop-p,side))>1.36f,"queue clear of shelter "+i+" / "+dir);
                }
            var price=g.Daily;
            Check(g.Shuttles(6) && g.Daily==price+4*295,"four hired ski buses");
            var coaches=s.road.Where(o=>o.Bus).ToArray();
            Check(coaches.Length==6 && coaches.Select(o=>o.id).Distinct().Count()==6,"six buses");
            Check(coaches.All(b=>!s.road.Any(o=>o!=b && o.dir==b.dir && Abs(o.x-b.x)<10)),"safe hiring gap");
            var bus=coaches.Last();
            const int town=1;
            float x=v.towns[town].x+14;
            bus.dir=1; bus.x=x-22; bus.speed=9; bus.town=-1;
            s.road.RemoveAll(o=>o!=bus && o.dir==1 && Abs(o.x-bus.x)<20);
            Check(g.NextBus(town,1).bus==bus && g.NextBus(town,1).seconds==2,"watch the next coach");
            for(int i=0;i<24;i++)
            {
                var place=g.PlatformSlot(town,1,i);
                var p=new Visitor{id=++s.visitorId,mode=Activity.Waiting,name="Waiting "+i,ticket=++s.tickets,
                    home=town,pos=place,time=58-i,trip=new Transfer {from=town,to=2,dir=1}};
                p.trip.points.Add(place);
                s.people.Add(p);
            }
            var queue=s.people.ToArray();
            s.people.Reverse();
            g.Step();
            Check(g.LongestWait()==queue[0] && g.Waiting(town,1)==24 && g.Waiting(town,-1)==0,"platform and wait");
            Check(queue.Select(p=>p.trip.slot).SequenceEqual(Enumerable.Range(0,24)),"two rows plus overflow");
            Check(g.Platform(queue[0],1).wave>.9f && queue.Skip(1).All(p=>g.Platform(p,1).wave==0),"only the first guest hails the approaching driver");
            Check(queue.All(p=>!g.Platform(p,1).photo),"watch the approaching coach instead of the phone");
            var photographer=queue[0];
            float peak=(PI*.5f/.39f-2.4f)/.901f;
            var photo=new Season.PlatformAction(photographer,peak,float.PositiveInfinity,0);
            Check(photo.photo && photo.adjust>.99f && photo.wave==0,"a moment for a photo");
            Check(!new Season.PlatformAction(photographer,peak,27,1).photo,"put the phone away for the bus");
            var skier=new Visitor{id=0,mode=Activity.Queue,onSnow=true};
            float bend=PI*.5f/1.12f;
            Check(Season.CheckBindings(skier,bend)>.99f && Season.CheckBindings(skier,0)==0,"check bindings when stationary");
            skier.speed=.35f;
            Check(Season.CheckBindings(skier,bend)==0,"moving queue");
            skier.speed=0; skier.loading=true;
            Check(Season.CheckBindings(skier,bend)==0,"hands free for boarding");
            Check(bus.Pose(0)<bus.Pose(.5f) && bus.Pose(.5f)<bus.Pose(1),"interpolate a moving coach");
            bus.x=x; bus.town=town; bus.hold=4.2f; bus.door=0;
            g.Step();
            Check(g.NextBus(town,1).here && g.NextStop(bus)==town && queue[0].bus==bus.id,"passenger boards at assigned stop");
            g.Step();
            Check(queue[1].trip.slot==1 && queue[1].trip.rank==0 && queue[2].trip.slot==0,"advance without switching rows");
            Check(queue[18].trip.slot==18 && queue[19].trip.slot==19,"overflow stays beyond the shelter");
            var copy=Season.Restore(v,g.Save());
            Check(copy.Person(queue[1].id).trip.slot==1 && copy.Person(queue[18].id).trip.slot==18,"persist platform rows");
            g.Advance(96);
            Check(g.Passengers(bus.id)==Season.BusSeats && g.NextBus(town,1).full && queue[12].mode==Activity.Waiting,"full bus leaves the remaining queue");
            Check(queue.Take(12).Select(p=>p.coachSeat).SequenceEqual(Enumerable.Range(1,12).Reverse()) &&
                queue[12].coachSeat==0,"no standing or duplicate seats, front fills last");
            var ride=Season.Restore(v,g.Save());
            Check(queue.Take(12).All(p=>ride.Person(p.id).coachSeat==p.coachSeat),"preserve the actual seats");
            foreach(var p in ride.s.people) p.coachSeat=0;
            var old=Season.Restore(v,ride.Save());
            Check(old.s.people.FindAll(p=>p.mode==Activity.Bus).Select(p=>p.coachSeat).Distinct().Count()==12,
                "seat people from a legacy save");
            ride.Person(queue[1].id).coachSeat=ride.Person(queue[0].id).coachSeat=5;
            bool duplicate=false;
            try { Season.Restore(v,ride.Save()); } catch(InvalidDataException) { duplicate=true; }
            Check(duplicate,"reject the same seat twice");
            Check(g.Shuttles(2) && s.road.Contains(bus) && g.NextBus(town,1).bus!=bus && g.Daily==price,"finish last trip without new pickups");
            bus.x=v.towns[2].x+14; bus.hold=4.2f; bus.town=2;
            g.Step();
            Check(queue.All(p=>p.coachSeat==0),"return the seats to the driver");
            Check(s.busRides==Season.BusSeats && s.books.buses==Season.BusSeats*8 && g.Passengers(bus.id)==0,"passengers pay at their destination");
            g.Step();
            Check(!s.road.Contains(bus),"withdraw an empty coach");
        }

        static void ClosedPiste()
        {
            var g=Resort();
            var s=g.s;
            s.opening=true;
            var run=s.runs[0];
            Check(g.AdjustFleet(1) && g.Staff(1) && g.Request(run),"Reserve crew");
            var job=g.Job(run.id);
            var exit=job.Lane.Point(0);
            for(int i=0;i<8;i++)
            {
                var p=new Visitor{id=++s.visitorId,home=2,pos=exit+Vector2.right*((i-4)*.33f),
                    name="Guest "+i,onSnow=true,limit=4,pace=1,restDay=s.day};
                p.Enter(Activity.Rest);
                s.people.Add(p);
            }
            g.Step();
            Check(job.travel==0,"Wait at an occupied start");
            var paused=Season.Restore(v,g.Save());
            var held=paused.Job(run.id);
            Check(paused.CanRecall(held) && paused.Recall(held),"Recall a waiting assignment");
            Check(paused.Busy==0 && paused.Trail(run.id).Open && paused.s.groomed==0 && !paused.Recall(held),"Do not double-count recall");
            paused.Advance(152);
            Check(paused.s.people.All(q=>q.mode!=Activity.Rest),"Reopen in waves");
            g.Advance(320);
            Check(job.metres>1 && job.Working,"Waiting guests move away from the closed piste");
            Check(s.people.Count==8 && s.people.All(p=>Vector2.Distance(p.pos,exit)>8),"Guests still in town");
            Check(!g.Recall(job),"Moving crew stays at work");
            Check(s.people.Count(p=>p.hasWalk)==s.people.Select(p=>p.stroll).Distinct().Count(),"Distinct paths during closure");
            var saved=Season.Restore(v,g.Save());
            Check(saved.s.people.Count==8,"Remember visitors during a closure");
            foreach(var p in saved.s.people)
                Check(p.hasWalk && p.stroll==g.Person(p.id).stroll,"Resume at the same destination");
            saved.Advance(45*Season.Hz);
            Check(saved.s.people.Any(p=>p.hasWalk || p.indoors) && saved.s.laps==0,"No fictional laps while closed");
            Check(saved.s.people.All(p=>!p.indoors || !p.PhysicallyHere),"Chalet visitors off the path");
        }
    }
}
