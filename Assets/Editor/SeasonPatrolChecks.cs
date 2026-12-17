using System;
using System.IO;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckPatrol()
        {
            count=0; v=Valley.Read();
            PatrolChecks();
            Debug.Log($"PASS patrol {count} checks");
        }

        static Visitor Rider(Season g,string name,float d,float speed)
        {
            var s=g.s;
            var r=s.runs[0];
            var p=new Visitor{id=++s.visitorId,skill=1,home=2,pace=1,limit=1,onSnow=true,name=name,
                pos=r.path.Centre(d),heading=r.path.Direction(d),metres=d,nextMark=d,speed=speed,
                plan=new[]{new Leg{run=r.id,end=r.path.distance}}};
            p.Enter(Activity.Ski);
            s.people.Add(p);
            return p;
        }

        internal static Season CallPatrol(Valley map,float speed=13)
        {
            var g=new Season(map);
            if(!g.Build(0)) throw new InvalidOperationException(g.Message);
            var s=g.s;
            s.opening=true;
            var stuck=Rider(g,"Waiting rider",127,2);
            stuck.stall=28;
            var patient=Rider(g,"First rider",78,speed);
            var other=Rider(g,"Second rider",78.61f,3);
            other.pos=patient.pos+patient.heading*.61f;
            other.heading=patient.heading;
            g.Step();
            return g;
        }
        static void PatrolChecks()
        {
            var g=CallPatrol(v);
            var s=g.s;
            Check(s.people.Count==3 && s.tumbles==1 && s.people[2].mode==Activity.Fall,"impact on piste and one fall");
            Check(s.people[0].mode==Activity.Stranded && s.people[1].mode==Activity.Stranded,"two calls in one tick");
            Debug.Log($"TRACE patrol sent for {g.Person(s.patrol.person)?.name} first");
            Check(s.patrol.person==s.people[1].id,"injury first, even when the other call was earlier");
            Check(g.Patient.injured && !s.people[0].injured && s.crashDay==1 && s.severeCrash &&
                s.crashSpeed==36 && s.crashSite==s.runs[0].name,"collision record");
            s.tick=Season.NightSki+120;
            var slower=s.people[2];
            g.Advance(220);
            Check(slower.mode==Activity.Ski,"other rider got up");
            s.people.Remove(slower);
            Check(s.laps==0 && s.books.pool==0,"no payout for falling");
            for(int trip=0;trip<2;trip++)
            {
                if(s.patrol==null) g.Step();
                int id=trip==0?2:1;
                Check(s.patrol!=null && s.patrol.person==id,"dispatch "+trip);
                for(int phase=0;phase<=2;phase++)
                {
                    for(int i=0;i<4200 && s.patrol!=null && s.patrol.phase!=phase;i++) g.Step();
                    Check(s.patrol?.phase==phase,"arrive at stage "+phase);
                    g.Advance(14);
                    string save=g.Save();
                    g=Season.Restore(v,save);
                    s=g.s;
                    Check(s.patrol?.phase==phase && s.patrol.person==id &&
                        g.Person(id).mode==(phase==2?Activity.Rescue:Activity.Stranded),"resume stage "+phase);
                    if(phase==2)
                    {
                        Vector2 home=s.patrol.path[s.patrol.next]-s.patrol.pos;
                        Check(Vector2.Dot(s.patrol.heading,home.normalized)>.9f,"patrol turns to face home");
                        var invalid=Season.Restore(v,save);
                        invalid.s.patrol.next=invalid.s.patrol.path.Length;
                        bool rejected=false;
                        try { Season.Restore(v,invalid.Save()); }
                        catch(InvalidDataException) { rejected=true; }
                        Check(rejected,"invalid rescue route must fall back to backup");
                    }
                }
                for(int i=0;i<4200 && s.patrol!=null;i++) g.Step();
                Check(s.patrol==null && s.rescues==trip+1 && g.Person(id)==null,"returned to safety exactly once");
                Check(s.evacuations==1 && s.pickups==trip && s.crashSpeed==36,"separate pickup and evacuation totals");
                Check(s.laps==0 && s.books.pool==0,"no payout for a pickup");
            }
            var mild=CallPatrol(v,6);
            Check(mild.s.people[1].mode==Activity.Fall && mild.s.people[2].mode==Activity.Fall &&
                mild.s.patrol.person==1,"minor collision needs no rescue");
            var manual=Resort();
            manual.s.opening=true;
            manual.s.tick=Season.NightSki;
            var held=Rider(manual,"Taking a break",85,0);
            held.stall=28;
            manual.Advance(1100,new Control(held.id,0,false,true));
            Check(held.mode==Activity.Ski && held.stall==0 && manual.s.patrol==null,"manual braking does not call patrol");
        }
    }
}
