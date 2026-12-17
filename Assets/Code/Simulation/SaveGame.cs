using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        public string Save()
        {
            s.field=snow.Pack();
            try { return JsonUtility.ToJson(s); }
            finally { s.field=null; }
        }

        public static Season Restore(Valley map,string json)
        {
            if(string.IsNullOrEmpty(json) || json.Length>96*1024*1024) throw new InvalidDataException("Save size");
            var s=JsonUtility.FromJson<ResortData>(json);
            if(s==null || (s.schema!=2 && s.schema!=ResortData.CurrentSchema) || s.lifts==null || s.buildings==null || s.runs==null || s.people==null ||
                s.service?.Length!=8 || s.bridges?.Length!=4 || s.shuttles<2 || s.shuttles>8 || s.crew<0 || s.crew>8 ||
                s.fleet<0 || s.fleet>8 || s.jobs.Count>Min(s.crew,s.fleet) || s.people.Count>220 ||
                s.buildings.FindAll(b=>b.type=="gate").Count!=1 || s.show.admissions?.Length!=3 || s.week<1)
                throw new InvalidDataException("Expected a Glemmtal season save");
            // Unity can expand empty nested objects and arrays into default-valued objects.
            if((uint)s.soloStars>9 || (uint)s.teamStars>18) throw new InvalidDataException("Challenge scores");
            if(s.patrol?.person==0) s.patrol=null;
            if(s.incident?.facility==0) s.incident=null;
            foreach(var r in s.runs)
            {
                if(r.records!=null && (r.records.Count>20 || r.records.Exists(o=>o==null || (uint)o.category>=20 || o.points<0 || !(o.seconds>0 && o.seconds<=360))))
                    throw new InvalidDataException("Free ski records");
                if(r.bands?.Length==0) r.bands=null;
                if(r.plan<0)
                {
                    if(r.pins==null || r.pins.Length<2 || r.pins.Length>512) throw new InvalidDataException("Piste layout");
                    foreach(var pin in r.pins) if(!map.Inside(pin)) throw new InvalidDataException("Piste outside valley");
                }
            }
            foreach(var l in s.lifts)
                if(!map.Inside(l.bottom) || !map.Inside(l.top)) throw new InvalidDataException("Station outside valley");
            foreach(var p in s.people)
            {
                if(p.trip?.points==null || p.trip.points.Count==0) p.trip=null;
                if(p.step<0 || p.plan==null || p.step>p.plan.Length || !Enum.IsDefined(typeof(Activity),p.mode))
                    throw new InvalidDataException("Visitor itinerary");
            }
            var restored=new Season(map,s);
            restored.Validate();
            restored.ArrangePlatforms();
            return restored;
        }
        void Validate()
        {
            var book=s.stays;
            if(book.next==null || book.due==null || book.next.Count>BookingMax || book.due.Count>BookingMax ||
                book.arrivals<0 || book.arrivals+book.due.Count>BookingMax || book.regulars<0 ||
                book.regulars>book.arrivals || book.graduates<0)
                throw new InvalidDataException("Reservation totals");
            void CheckList(List<Booking> tickets)
            {
                var profiles=new HashSet<int>();
                foreach(var t in tickets)
                    if(t==null || t.pass<25 || t.pass>104 || t.price<0 || t.hotel<0 || t.hotel>=s.next ||
                        t.group<1 || t.group>s.visitorId || t.profile<0 || t.profile>s.visitorId ||
                        t.profile>0 && (!profiles.Add(t.profile) || string.IsNullOrEmpty(t.name) || t.visits<1) ||
                        t.skill<0 || t.skill>2 || t.lessons<0 || (uint)t.segment>(uint)GuestKind.Day)
                        throw new InvalidDataException("Reservation details");
            }
            CheckList(book.due);
            CheckList(book.next);
            foreach(var b in s.buildings)
                if(b.occupied<0 || b.occupied>b.Beds) throw new InvalidDataException("Hotel occupancy");
            var visitors=new HashSet<int>();
            foreach(var p in s.people)
            {
                bool transit=p.mode==Activity.Crossing || p.mode==Activity.Waiting || p.mode==Activity.Bus;
                if(!visitors.Add(p.id) || p.id<=0 || p.id>s.visitorId || p.home<0 || p.home>3 ||
                    transit!=(p.trip!=null) || p.party>=clubs.Length || p.plaza>0 && Shop(p.plaza)==null ||
                    p.service>0 && Shop(p.service)==null || !(p.pos.sqrMagnitude<4000000))
                    throw new InvalidDataException("Visitor record");
                if(transit && (p.trip.from<0 || p.trip.from>3 || p.trip.to<0 || p.trip.to>3 ||
                    p.trip.next<0 || p.trip.next>p.trip.points.Count || Abs(p.trip.dir)>1 ||
                    p.mode!=Activity.Crossing && p.trip.dir==0)) throw new InvalidDataException("Shuttle itinerary");
                for(int i=p.step;i<p.plan.Length;i++)
                {
                    var leg=p.plan[i];
                    if(leg.IsLift ? Chair(leg.lift)==null : Trail(leg.run)==null ||
                        leg.start<0 || leg.end>Trail(leg.run).path.distance+.1f || leg.start>=leg.end)
                        throw new InvalidDataException("Broken connection");
                }
                if(p.mode==Activity.Approach || p.mode==Activity.Queue || p.mode==Activity.Lift)
                {
                    var lift=Chair(p.Leg.lift);
                    if(lift==null || p.lane>=lift.cable.Lanes || p.lane<0 && p.mode==Activity.Queue ||
                        p.mode==Activity.Lift && (p.seat<0 || p.seat>=lift.cable.seats || p.seatCode<0 || p.seatCode>=lift.cable.count))
                        throw new InvalidDataException("Lift passenger");
                }
                if(p.mode==Activity.Rescue && (s.patrol?.person!=p.id || s.patrol.phase!=2))
                    throw new InvalidDataException("Missing rescue sled");
                bool visit=p.mode is Activity.Party or Activity.ToParty;
                bool validStep=p.rack switch
                {
                    RackStep.None=>true,
                    RackStep.Stow or RackStep.ToFloor=>p.mode==Activity.ToParty,
                    RackStep.ToRack or RackStep.Collect or RackStep.StepAway=>p.mode==Activity.Party,
                    _=>false
                };
                if(!validStep || visit && (p.party<0 || p.seat<0 || p.seat>=10 || !float.IsFinite(p.rackTime) || p.rackTime<0))
                    throw new InvalidDataException("Terrace visit");
                if(p.Skiing && Trail(p.Leg.run)==null) throw new InvalidDataException("Missing skier route");
                var jump=p.jump;
                if(!float.IsFinite(jump.height) || !float.IsFinite(jump.vertical) ||
                    !(jump.peak>=0 && float.IsFinite(jump.peak) && jump.seconds>=0 && float.IsFinite(jump.seconds)) ||
                    !(jump.landing>=0 && jump.landing<=1) || jump.flying && jump.landing>0 ||
                    (jump.flying || jump.landing>0) && p.mode!=Activity.Ski)
                    throw new InvalidDataException("Invalid jump");
                if(p.mode==Activity.Bus && (p.coachSeat<1 || p.coachSeat>BusSeats || !s.road.Exists(o=>o.id==p.bus && o.Bus)))
                    throw new InvalidDataException("Missing shuttle");
                if(p.mode!=Activity.Bus && p.coachSeat!=0) throw new InvalidDataException("Unoccupied shuttle seat");
            }
            foreach(var r in s.runs)
                if(r.bands!=null && r.bands.Length!=r.Sections || !(r.minimum>=0 && r.maximum<=125))
                    throw new InvalidDataException("Snow depth");
            foreach(var j in s.jobs)
            {
                if(!(Mathf.Abs(j.offset)<=WorkOrder.SteeringLimit) || Trail(j.run)==null || j.pass<0 || j.pass>=j.Count || j.Count!=Passes(Trail(j.run))) throw new InvalidDataException("Night shift");
                foreach(var lane in j.lanes)
                    if(lane.path.Length<2 || lane.path.Length!=lane.distance.Length) throw new InvalidDataException("Service lane");
            }
            if(s.incident!=null && Get(s.incident.facility)==null) throw new InvalidDataException("Missing incident target");
            if(s.patrol is Rescue patrol)
            {
                if(patrol.phase<0 || patrol.phase>2 || patrol.path==null || patrol.path.Length<2 ||
                    patrol.next<(patrol.phase==2?0:1) || patrol.next>=patrol.path.Length ||
                    Patient?.mode!=(patrol.phase==2?Activity.Rescue:Activity.Stranded) ||
                    !(patrol.pos.sqrMagnitude<4000000)) throw new InvalidDataException("Rescue dispatch");
                foreach(var point in patrol.path)
                    if(!(point.sqrMagnitude<4000000)) throw new InvalidDataException("Rescue route");
            }
        }
    }

    public sealed class SaveSlot
    {
        public readonly string path;
        public string Backup => path+".bak";
        public SaveSlot(string path) { this.path=path; }
        public bool Exists => File.Exists(path) || File.Exists(Backup);
        public bool Recovered {get; private set;}
        public Season Read(Valley map)
        {
            Recovered=false;
            try { return Season.Restore(map,File.ReadAllText(path)); }
            catch(Exception) when(File.Exists(Backup))
            {
                var game=Season.Restore(map,File.ReadAllText(Backup));
                Recovered=true;
                return game;
            }
        }
        public void Write(Season game)
        {
            if(game.Visiting!=null) throw new InvalidDataException("A visit cannot replace a home save");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,game.Save());
                if(File.Exists(path)) File.Replace(temp,path,Recovered?path+".damaged":Backup);
                else File.Move(temp,path);
                Recovered=false;
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }
}
