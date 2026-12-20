using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckMotion()
        {
            count=0; v=Valley.Read();
            MotionChecks();
            Debug.Log($"PASS motion {count} checks");
        }
        static void CheckLoading()
        {
            var game=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            foreach(var l in game.s.lifts)
            {
                l.level=3;
                var c=l.cable;
                float step=0,rise=0,drift=0,peak=0;
                for(int seat=0;seat<c.seats;seat++)
                {
                    var p=new Visitor{seat=seat,seatCode=0};
                    var start=c.PassengerAt(seat,0,out _);
                    Check(Vector2.Distance(c.Pickup(seat),new Vector2(start.x,start.z))<.002f,"wait at the correct seat");
                    foreach(bool top in new[]{false,true})
                    {
                        float end=top?c.span:0;
                        Vector3 last=c.PassengerAt(seat,end,out _);
                        if(top && c.seats==6)
                            Check(Vector2.Distance(Season.CabinExit(l,seat),new Vector2(last.x,last.z))<.002f,"step out onto the island");
                        for(float t=0;t<14;t+=l.Speed*Season.Dt)
                        {
                            float d=top?end-t:t;
                            var now=c.PassengerAt(seat,d,out float sit);
                            if(Vector3.Distance(last,now)>step)
                            {
                                step=Vector3.Distance(last,now);
                                peak=d;
                            }
                            // Beyond the guide a steep span can rise faster
                            // than the platform. Check that against the seat.
                            if(c.CarrierDistance(t)<=c.Guide) rise=Max(rise,Abs(now.y-last.y));
                            last=now;
                            if(sit<1) continue;
                            l.rope=d;
                            var anchor=Season.RiderSeat(l,p,out _);
                            if(c.seats!=6) anchor.y-=.87f;
                            drift=Max(drift,Vector3.Distance(anchor,now));
                        }
                    }
                }
                Debug.Log($"TRACE lift path {c.seats} seats, max step {step:F3} at {peak:F3}/{c.span:F1}, platform rise {rise:F3}, drift {drift:F4}");
                Check(drift<.002f,"rider stays with assigned seat");
                Check(step<.51f && rise<.19f,"continuous pickup and exit at top speed");
            }
        }

        static void CheckLiftWind()
        {
            var g=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            g.PracticeConditions(0,0);
            foreach(var lift in g.s.lifts.ToArray())
            {
                g.s.lifts.Clear();
                g.s.lifts.Add(lift);
                var q=lift.cable;
                float d=(Floor(q.span*.4f/q.Bay)+.5f)*q.Bay;
                float limit=q.seats==6?9:12;
                float cross=Atan2(q.Uphill.x,q.Uphill.y);
                var axis=Valley.Flat(q.Uphill);
                float Angle(LiftWind wind)=>Vector3.SignedAngle(Vector3.up,wind.Tilt(lift,0)*Vector3.up,axis);
                var empty=new LiftWind();
                var full=new LiftWind();
                var back=new LiftWind();
                g.s.people.Clear();
                var group=new Visitor[q.seats];
                for(int seat=0;seat<q.seats;seat++)
                    group[seat]=new Visitor{mode=Activity.Lift,seat=seat,seatCode=0,plan=new[]{new Leg{lift=lift.id}}};

                g.Weather.direction=cross;
                g.Weather.wind=120;
                float peak=0,loaded=0,drift=0,step=0,last=0;
                for(int i=0;i<90*Season.Hz;i++)
                {
                    g.s.elapsed=i;
                    lift.rope=q.length*.5f+q.span-q.CarrierDistance(d);
                    back.Update(g,1,null);
                    lift.rope=d;
                    empty.Update(g,1,null);
                    g.s.people.AddRange(group);
                    full.Update(g,1,null);
                    g.s.people.Clear();
                    float angle=Angle(empty);
                    drift=Max(drift,Abs(angle-Angle(back)));
                    step=Max(step,Abs(angle-last));
                    last=angle;
                    peak=Max(peak,Abs(angle));
                    loaded=Max(loaded,Abs(Angle(full)));
                }
                Debug.Log($"TRACE gust {lift.id} {lift.type} empty {peak:F2}, full {loaded:F2}, step {step:F3}, drift {drift:F4} degrees");
                Check(peak>limit*.78f && peak<=limit+.01f && step<1,"strong gusts ease into bounded sway");
                Check(loaded<peak && loaded>limit*.46f,"full carrier swings less than empty");
                Check(drift<.003f,"crosswind pushes both sides of the cable in the same direction");
                empty.Update(g,1,null);
                Check(Angle(empty)==last,"paused lift holds its exact angle");
                g.Weather.direction=cross+PI*.5f;
                float residual=0;
                for(int i=0;i<20*Season.Hz;i++)
                {
                    g.s.elapsed++;
                    empty.Update(g,1,null);
                    if(i<Season.Hz) residual=Max(residual,Abs(Angle(empty)));
                }
                Check(residual>.02f && Abs(Angle(empty))<.02f,"swing continues then settles in parallel wind");

                g.Weather.direction=cross;
                foreach(int speed in new[]{10,30})
                {
                    g.Weather.wind=RoundToInt(g.Weather.wind*(float)speed/g.WindAt(lift));
                    var breeze=new LiftWind();
                    float peakBreeze=0;
                    for(int i=0;i<60*Season.Hz;i++)
                    {
                        g.s.elapsed++;
                        breeze.Update(g,1,null);
                        peakBreeze=Max(peakBreeze,Abs(Angle(breeze)));
                    }
                    Debug.Log($"TRACE breeze {lift.id} {g.WindAt(lift)} km/h peak {peakBreeze:F2} degrees");
                    Check(speed==10 ? peakBreeze>0 && peakBreeze<(q.seats==6?.51f:1.01f) :
                        peakBreeze>(q.seats==6?1:2) && peakBreeze<limit*.55f,"sway builds with crosswind");
                }

                g.Weather.wind=120;
                var ride=new SkiLiftRide(lift,group[0]);
                float riding=0;
                while(ride.Progress<1)
                {
                    ride.Advance(Season.Dt);
                    empty.Update(g,1,ride);
                    riding=Max(riding,Abs(Angle(empty)));
                }
                Debug.Log($"TRACE transfer {lift.id} peak {riding:F3}, arrival {Angle(empty):F4} degrees");
                Check(riding>1 && riding<=limit,"free ski sways on the transfer clock");
                Check(empty.Tilt(lift,0)==Quaternion.identity,"free ski settles at arrival");
                foreach(float end in new[]{0f,q.length*.5f})
                    foreach(float at in new[]{0f,12f,q.span-12,q.span,q.span+q.turn*.5f})
                    {
                        lift.rope=end+at;
                        g.s.elapsed+=15;
                        empty.Update(g,1,null);
                        Check(empty.Tilt(lift,0)==Quaternion.identity,"level at terminals and through turns");
                    }
            }
        }

        static void MotionChecks()
        {
            CheckLoading();
            CheckLiftWind();
            var speed=new float[3];
            var edge=new float[3];
            var lean=new float[3];
            var arcs=new float[3];
            for(int k=0;k<3;k++)
            {
                int samples=0;
                for(int i=0;i<8;i++)
                {
                    var g=Resort(2);
                    g.s.opening=true;
                    var p=Rider(g,"Solo",27,6);
                    p.id=1000+i; p.skill=k; p.board=i>=4;
                    p.steadyUntil=long.MaxValue;
                    int side=0;
                    for(int t=0;t<3200 && p.mode==Activity.Ski && p.metres<260;t++)
                    {
                        g.Step();
                        if(p.metres<60 || p.mode!=Activity.Ski) continue;
                        samples++;
                        speed[k]+=p.speed;
                        edge[k]+=Abs(p.side)/g.s.runs[0].width;
                        lean[k]+=Abs(p.bank);
                        int next=p.bank>.16f?1:p.bank<-.16f?-1:0;
                        if(next!=0 && next!=side) { arcs[k]++; side=next; }
                    }
                }
                speed[k]/=samples; edge[k]/=samples; lean[k]/=samples; arcs[k]/=8;
                Debug.Log($"TRACE motion skill {k}, speed {speed[k]:F2} m/s, offset {edge[k]:P1}, bank {lean[k]:F3}, edge changes {arcs[k]}");
            }
            for(int k=0;k<3;k++)
            {
                float gap=100;
                for(int i=0;i<8;i++)
                {
                    var g=Resort(i);
                    g.s.opening=true;
                    var back=Rider(g,"Overtaking",42,11);
                    var front=Rider(g,"Ahead",54,3.8f);
                    back.skill=k; front.skill=0;
                    back.steadyUntil=front.steadyUntil=long.MaxValue;
                    for(int t=0;t<88;t++)
                    {
                        g.Step();
                        gap=Min(gap,(back.pos-front.pos).magnitude);
                    }
                }
                Check(gap>1.5f,"passing a slower rider without clipping skis");
                Debug.Log($"TRACE avoid skill {k}, closest {gap:F2} m");
            }
            var h=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            int laps=h.s.laps,collisions=h.s.tumbles-h.s.slips,slips=h.s.slips;
            int pickups=0,exits=0,queues=0;
            float queueStep=0,pickupStep=0,exitStep=0;
            while(h.s.tick<Season.LastLift)
            {
                h.Step();
                foreach(var p in h.s.people)
                {
                    if(!p.previous) continue;
                    float gap=(p.pos-p.lastPos).magnitude;
                    if(p.lastMode==Activity.Queue && p.mode==Activity.Queue) { queueStep=Max(queueStep,gap); queues++; }
                    if(p.lastMode==Activity.Queue && p.mode==Activity.Lift) { pickupStep=Max(pickupStep,gap); pickups++; }
                    if(p.lastMode==Activity.Lift && p.mode==Activity.Unload) { exitStep=Max(exitStep,gap); exits++; }
                }
            }
            Debug.Log($"TRACE boarding {queues} queue steps up to {queueStep:F3} m, {pickups} pickups up to {pickupStep:F3} m, {exits} exits up to {exitStep:F3} m");
            Check(queues>1000 && pickups>140 && exits>140,"traverse busy platforms");
            Check(queueStep<.2f && pickupStep<.4f && exitStep<.28f,"no position jumps at readers, seats or exits");
            Debug.Log($"TRACE traffic {h.s.laps-laps} descents, {h.s.slips-slips} slips and {h.s.tumbles-h.s.slips-collisions} collisions");
            Check(h.s.laps-laps>140 && h.s.slips>slips && h.s.tumbles-slips-collisions<(h.s.laps-laps)*.2f,
                "Saalbach keeps moving with occasional falls");
            Check(speed[2]>speed[1] && speed[1]>speed[0],"faster by skill");
            Check(edge[2]>edge[0]+.07f && edge[2]>edge[1],"experts prefer the outside");
            Check(arcs[2]>arcs[0]+2 && lean[2]>lean[0]+.13f,"faster edge changes and stronger lean");
        }
    }
}
