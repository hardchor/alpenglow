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

        static void MotionChecks()
        {
            CheckLoading();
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
