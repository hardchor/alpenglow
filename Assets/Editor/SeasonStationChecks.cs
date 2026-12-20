using System;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckStations()
        {
            count=0; v=Valley.Read();
            StationChecks();
            Debug.Log($"PASS stations {count} checks");
        }
        static void StationChecks()
        {
            var g=Resort();
            for(int i=0;i<4700 && g.s.lifts[0].longest<.85f;i++) g.Step();
            var users=g.s.people.Where(x=>x.mode==Activity.Queue).ToArray();
            Check(users.Length>0,"real queue formed");
            var loaded=Season.Restore(v,g.Save());
            var baseLift=loaded.s.lifts[0];
            float wait=users.Max(x=>x.wait);
            Debug.Log($"TRACE queue {users.Length} guests, oldest ticket {wait:F2}s. Resort {g.LiftQueueCount}. Reopened {baseLift.waiting} guests, {baseLift.longest:F2}s.");
            Check(g.LiftQueueCount==users.Length,"guest panel counts actual queues");
            Check(baseLift.waiting==users.Length && Abs(wait-baseLift.longest)<.0001f,"paused queue after reload");
            Check(loaded.s.tickets==g.s.tickets && loaded.s.tick==g.s.tick && loaded.s.riders==g.s.riders &&
                Math.Abs(baseLift.rope-g.s.lifts[0].rope)<.00001,"reconstruct without advancing");
            int open=0,stopped=0;
            for(int i=0;i<900;i++)
            {
                g.Step();
                loaded.Step();
                if(loaded.Boarding(baseLift)) open++; else stopped++;
            }
            Check(open>0 && stopped>0,"alternate load and stop at the reader");
            Check(loaded.s.riders==g.s.riders && loaded.s.tickets==g.s.tickets,"boarding continues");
            foreach(int seats in new[]{2,4,6})
            {
                int plan=Array.FindIndex(v.routes,r=>r.seats==seats);
                Check(plan>=0,"starter for "+seats);
                CheckWaitingLine(plan,seats);
                foreach(bool gap in new[]{false,true})
                {
                    var test=Resort(plan);
                    var l=test.s.lifts[0];
                    var c=l.cable;
                    test.s.opening=true;
                    l.rope=c.spacing-l.Speed*Season.Dt*.5;
                    // Place the next row at pickup. A guest still on the approach
                    // must not be pulled forward just because a seat remains empty.
                    for(int i=0;i<seats;i++)
                    {
                        int lane=i%c.Lanes;
                        float line=gap && i==seats-1?11:2.05f+i/c.Lanes*3;
                        test.s.people.Add(new Visitor{id=++test.s.visitorId,mode=Activity.Queue,pace=1,
                            plan=test.net.trips[0].legs,ticket=++test.s.tickets,lane=lane,onSnow=true,line=line,
                            pos=line>10?c.Station(c.LaneX(lane),line):c.Pickup(i),heading=c.Uphill,loading=true});
                    }
                    test.Step();
                    var on=test.s.people.Where(x=>x.mode==Activity.Lift).ToArray();
                    int expected=seats-(gap?1:0);
                    Check(on.Length==expected && on.Select(x=>x.seat).Distinct().Count()==expected &&
                        on.All(x=>x.seatCode==1 && x.seat==x.id-1),$"{seats} seats, assigned {on.Length} of {expected}");
                    Check(l.waiting==seats-expected && l.boardedToday==expected,$"{seats} seat accounting");
                }
            }
        }

        static void CheckWaitingLine(int plan,int seats)
        {
            var g=Resort(plan);
            var lift=g.s.lifts[0];
            var c=lift.cable;
            g.s.opening=true;
            // Start with the three-metre rows from older saves.
            var row=new Visitor[4];
            for(int i=0;i<row.Length;i++)
            {
                float d=5.75f+3*i;
                row[i]=new Visitor{id=++g.s.visitorId,mode=Activity.Queue,pace=1,
                    plan=g.net.trips[0].legs,ticket=++g.s.tickets,lane=0,onSnow=true,line=d,
                    pos=c.Station(c.LaneX(0),d),heading=c.Uphill,board=i%2==1};
                g.s.people.Add(row[i]);
            }
            for(int tick=0;tick<100;tick++)
            {
                lift.rope=0; // Hold the reader closed until the line has settled.
                g.Step();
            }
            Check(Abs(c.Pen(row[0].pos).y-5.75f)<.1f,"wait behind reader");
            for(int i=1;i<row.Length;i++)
            {
                float gap=c.Pen(row[i].pos).y-c.Pen(row[i-1].pos).y;
                Check(seats==6?gap>=.9f && gap<=1.3f:gap>=1.8f && gap<=2.2f,
                    $"{seats} seats, waiting gap {gap:F2} m");
            }
            int first=seats==6?2:1;
            for(int i=0;i<360 && lift.boardedToday==0;i++) g.Step();
            Check(row.Take(first).All(p=>p.mode==Activity.Lift) &&
                row.Skip(first).All(p=>p.mode==Activity.Queue && !p.loading),
                $"{seats} seats, only the front group boards in ticket order");
        }
    }
}
