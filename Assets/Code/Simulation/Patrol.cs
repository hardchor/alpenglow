using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Rescue
    {
        public Vector2 pos, heading;
        public int person, phase;
        public Vector2[] path;
        public int next;
        public float wait, speed;
    }

    public sealed partial class ResortData
    {
        public Rescue patrol;
        public float lastFall=-20;
        public int evacuations,pickups,crashDay,crashSpeed;
        public string crashSite;
        public bool severeCrash;
    }
    public sealed partial class Season
    {
        public Visitor Patient=>s.patrol==null?null:Person(s.patrol.person);
        public string PatrolStatus=>s.patrol?.phase switch {
            0=>"En route", 1=>Patient?.injured==true?"Treating rider":"Helping guest",
            2=>"Returning to base", _=>"On standby"
        };
        void Strand(Visitor p,bool injury=false)
        {
            EndTour(p,"Patrol pickup");
            p.injured=injury;
            p.plan=p.Leg.run!=0?new[]{p.Leg}:Array.Empty<Leg>();
            p.step=p.plaza=p.quote=p.service=0;
            p.trip=null; p.party=-1; p.bus=-1; p.coachSeat=0;
            p.speed=p.bank=p.push=p.tuck=0;
            p.Enter(Activity.Stranded);
            Notify(injury?$"Ski patrol called to {s.crashSite}":$"Pickup requested for {p.name}");
        }
        void Crash(Visitor a,Visitor b,float impact)
        {
            bool severe=impact>=7.8f;
            Visitor patient=a.speed>=b.speed?a:b;
            s.crashSite=Trail(patient.Leg.run).name;
            s.crashDay=s.day;
            s.crashSpeed=FloorToInt(impact*3.6f+.5f);
            s.severeCrash=severe;
            void Fall(Visitor p)
            {
                p.mood=severe?25:54;
                p.sore=true;
                p.speed=p.bank=p.tuck=p.push=0;
                p.recovery=3.1f+Min(3,impact*.3f);
                p.reaction="Collision";
                if(Story(p) is GuestStory story)
                {
                    story.falls++;
                    NoteStory(story,p,"Collision on "+s.crashSite+(p==patient && severe?" · Patrol called":""));
                }
                p.reactUntil=s.elapsed+CeilToInt(p.recovery*Hz);
                if(p==patient && severe) Strand(p,true);
                else p.Enter(Activity.Fall);
            }
            Fall(a); Fall(b);
            s.tumbles++;
            s.reputation=Max(10,s.reputation-(severe?1.85f:.38f));
            if(!severe && Seconds-s.lastFall>14)
            {
                s.lastFall=Seconds;
                Notify($"Two riders fell on {s.crashSite}");
            }
        }
        void Patrol()
        {
            var job=s.patrol;
            var person=Patient;
            if(person==null)
            {
                // Keep the ambulance with its current patient. Take the oldest
                // injury first when idle, then handle non-injury calls in order.
                foreach(var p in s.people)
                {
                    if(p.mode!=Activity.Stranded) continue;
                    if(person==null || p.injured && !person.injured || p.injured==person.injured && p.time>person.time)
                        person=p;
                }
                if(person==null) { s.patrol=null; return; }
                var run=Trail(person.Leg.run);
                var from=map.Beside(run?.Finish.x??person.pos.x,map.Bank(person.pos)<0?-53:63);
                if(Dist(from,person.pos)<7) from=person.pos-person.heading*7;
                var route=paths.Path(from,person.pos);
                route.Insert(0,from);
                route.Add(person.pos);
                job=s.patrol=new Rescue {person=person.id,path=route.ToArray(),next=1,pos=from,heading=(person.pos-from).normalized};
            }
            if(job.phase==1)
            {
                job.wait-=Dt;
                if(job.wait<1.6f) Face(job.path[job.path.Length-2]-job.pos);
                if(job.wait>0) return;
                job.phase=2;
                job.next=job.path.Length-2;
                person.Enter(Activity.Rescue);
                Notify(person.injured?"Rider on board    Returning to the valley":"Guest on board    Heading home");
            }
            bool back=job.phase==2;
            Vector2 delta=job.path[job.next]-job.pos;
            if(!back && job.next==job.path.Length-1 && delta.magnitude<3)
            {
                job.phase=1; job.wait=4.2f; job.speed=0;
                return;
            }
            float speed=back?7:9;
            foreach(var p in s.people)
            {
                if(p==person || !p.PhysicallyHere) continue;
                var relative=p.pos-job.pos;
                if(relative.sqrMagnitude<17 && Vector2.Dot(relative,delta)>0) speed=1.5f;
            }
            job.speed=MoveTowards(job.speed,speed,Dt*5);
            job.pos=Vector2.MoveTowards(job.pos,job.path[job.next],job.speed*Dt);
            Face(delta);
            void Face(Vector2 direction)
            {
                if(direction.sqrMagnitude<.0001f) return;
                // The homeward leg reverses direction, often by exactly 180 degrees.
                float h=Heading(job.heading);
                job.heading=Unit(h+Angle(Heading(direction)-h)*.24f);
            }
            if(back) { person.pos=job.pos-job.heading*2; person.heading=job.heading; }
            if(delta.sqrMagnitude>.15f) return;
            job.next+=back?-1:1;
            if(job.next<0)
            {
                s.rescues++;
                s.patrol=null;
                if(person.injured) s.evacuations++;
                else s.pickups++;
                person.assisted=true;
                person.Enter(Activity.Home);
                s.people.Remove(person);
                Notify(person.injured?"Ski patrol reached the valley":"Patrol brought a guest home");
            }
        }
        partial void BusySite(Vector2 pos,float radius,ref string reason)
        {
            if(s.patrol!=null && Dist(pos,s.patrol.pos)<radius+4) reason="Leave space for patrol";
            CheckMachines(pos,radius,ref reason);
        }
        partial void CheckMachines(Vector2 pos,float radius,ref string reason);
    }
}
