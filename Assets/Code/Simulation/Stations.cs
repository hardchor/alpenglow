using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        public bool Accepting(Facility f) => f!=null && f.Open && (!AfterHours || NightTrip?.Includes(f.id)==true);

        const float ReleaseSeconds=2.02f;
        public int LiftQueueCount
        {
            get
            {
                int n=0;
                foreach(var l in s.lifts) n+=l.waiting;
                return n;
            }
        }
        public bool Boarding(Lift l) => l.Open && l.NextChair<=(l.cable.SurfaceLift?2.65f:ReleaseSeconds) &&
            (l.admitting && net.active.Contains(l.id) || l.returning);

        static void SetLines(Lift lift)
        {
            if(lift.lines!=null) return;
            lift.lines=new List<Visitor>[lift.cable.Lanes];
            for(int i=0;i<lift.lines.Length;i++) lift.lines[i]=new List<Visitor>();
        }

        // Position along the very same loop as the visible carrier, including the fractional
        // distance past departure. This also keeps existing riders attached after a speed upgrade.
        public static float ChairMetres(Lift lift,int carrier)
        {
            double at=lift.rope-carrier*lift.cable.spacing;
            if(at<0) at+=lift.cable.length;
            return (float)at;
        }
        public static Vector3 RiderSeat(Lift l,Visitor p,out Vector2 heading,float motion=0)
        {
            var c=l.cable;
            var grip=c.Carrier(Max(0,ChairMetres(l,p.seatCode)-motion),out heading);
            if(c.SurfaceLift) return c.SurfaceFoot(p.seat,Max(0,ChairMetres(l,p.seatCode)-motion));
            var seat=ChairAnchor(c.seats,p.seat);
            return grip+Valley.Flat(Valley.Right(heading)*seat.x+heading*seat.z)+Vector3.up*seat.y;
        }
        // Gondola riders carry their gear. Chairlift queues need room for
        // tips and tails. Keep each guest's small variation stable on reload.
        static float QueueGap(Route c,Visitor p) =>
            (c.kind=="gondola"?1.02f:1.93f)+.03f*(p.id%5);

        void ApproachGate(Visitor p)
        {
            var l=Chair(p.Leg.lift);
            if(l==null || !l.Open && p.step==0) { PlanTrip(p); return; }
            if(!l.Open) { if(p.time>18) Strand(p); return; }
            var r=l.cable;
            if(p.lane<0)
            {
                SetLines(l);
                float best=float.MaxValue;
                for(int i=0;i<r.Lanes;i++)
                {
                    float distance=Dist(p.pos,r.Station(r.LaneX(i),16.75f));
                    int inbound=0;
                    foreach(var q in s.people)
                        if(q!=p && q.mode==Activity.Approach && q.Leg.lift==l.id && q.lane==i) inbound++;
                    float weight=distance+.17f*((p.id+i)%r.Lanes)+8*l.lines[i].Count+inbound*3;
                    if(weight<best) { best=weight; p.lane=i; }
                }
            }
            var lane=l.lines[p.lane];
            float depth=16.75f;
            if(lane.Count>0) depth=Max(depth,r.Pen(lane[^1].pos).y+QueueGap(r,p));
            var pos=r.Station(r.LaneX(p.lane),depth);
            if(Abs(map.Offset(p.pos))>44 || Dist(p.pos,pos)<12) p.onSnow=true;
            if(!Walk(p,pos,p.onSnow?3.82f*p.pace:2.26f*p.pace,lane.Count>0?.2f:.68f)) return;
            p.onSnow=true;
            p.ticket=++s.tickets;
            p.wait=0; p.line=depth; p.speed=0;
            p.loading=false;
            p.Enter(Activity.Queue);
            lane.Add(p);
            l.waiting++;
        }

        // A paused save must show the same passengers and reader lamps on its first
        // frame. Rebuild the derived lines without making a departure or moving a guest.
        void ArrangeStations(bool advance)
        {
            foreach(var l in s.lifts)
            {
                SetLines(l);
                foreach(var line in l.lines) line.Clear();
                l.spinning=Accepting(l);
                l.admitting=l.spinning;
                l.returning=false;
                l.waiting=0; l.longest=0;
            }
            foreach(var p in s.people)
            {
                // Keep the turning cabin moving until its passengers can leave
                // the island, including the last departure before a wind hold.
                if(p.mode==Activity.Unload && Chair(p.lastLift) is Lift stop && stop.type=="gondola")
                    stop.spinning=true;
                if(!p.Leg.IsLift) continue;
                var l=Chair(p.Leg.lift);
                if(l==null) continue;
                if(p.mode==Activity.Lift) l.spinning=true;
                if(p.step>0 && l.Open && (p.mode==Activity.Queue || p.mode==Activity.Approach))
                {
                    l.spinning=true;
                    l.returning=AfterHours;
                }
                if(p.mode==Activity.Queue)
                {
                    if(!advance)
                    {
                        if(p.lane<0 || p.lane>=l.lines.Length) continue; // Restore validates malformed tickets separately.
                        l.lines[p.lane].Add(p);
                        l.waiting++;
                        l.longest=Max(p.wait,l.longest);
                        continue;
                    }
                    if(!l.Open)
                    {
                        if(p.step==0) PlanTrip(p);
                        else if(p.time>18) Strand(p);
                        continue;
                    }
                    var local=l.cable.Pen(p.pos);
                    // Past the reader the outside chair seat can lie beyond the pen.
                    if(!p.loading && (local.y<14.7f && Abs(local.x-l.cable.QueueX)>l.cable.PenWidth ||
                        local.y>=14.1f && Abs(local.x-l.cable.LaneX(p.lane))>1.65f))
                    {
                        p.lane=-1; p.Enter(Activity.Approach); continue;
                    }
                    l.lines[p.lane].Add(p);
                }
            }
        }
        void Stations()
        {
            ArrangeStations(true);
            foreach(var l in s.lifts)
            {
                var c=l.cable;
                float spacing=c.spacing;
                int before=(int)(l.rope/spacing);
                if(l.spinning)
                {
                    if(c.SurfaceLift) l.surfaceTravel+=Dt*l.Speed;
                    l.rope=(l.rope+Dt*l.Speed)%c.length;
                }
                int current=(int)(l.rope/spacing);
                int depth=c.seats/c.Lanes;
                bool depart=current!=before && l.Open;
                bool release=Boarding(l);
                for(int i=0;i<c.Lanes;i++)
                {
                    var lane=l.lines[i];
                    if(lane.Count>1) lane.Sort((a,b)=>a.ticket.CompareTo(b.ticket));
                    if(depart)
                        for(int row=0;row<depth && lane.Count>0;row++)
                        {
                            var p=lane[0];
                            if(!l.admitting && p.step==0) break;
                            if(!p.loading || (p.pos-c.Pickup(i+row*c.Lanes)).sqrMagnitude>.14f*.14f) break;
                            lane.RemoveAt(0);
                            p.seat=i+row*c.Lanes; p.seatCode=current;
                            p.platform=c.Pickup(p.seat);
                            p.delay=p.wait; p.wait=0; p.metres=ChairMetres(l,current);
                            p.Enter(Activity.Lift);
                            l.visits++; l.visitsToday++; l.boardedToday++; s.riders++;
                            s.service[map.District(l.bottom.x)*2+(map.Bank(l.bottom)>0?1:0)]++;
                        }
                    float tail=-4;
                    for(int rank=0;rank<lane.Count;rank++)
                    {
                        var p=lane[rank];
                        if(release && rank<depth) p.loading=true;
                        bool gate=p.loading && rank<depth;
                        // Close up to the reader as soon as the front group
                        // moves through, without reserving their old rows.
                        p.line=Max(gate?2.05f:5.75f,tail+QueueGap(c,p));
                        p.wait+=Dt;
                        l.waiting++;
                        l.longest=Max(p.wait,l.longest);
                        // Pass through our own reader first. From here on the
                        // actual feet determine readiness. A missed second row
                        // glides into the next position without changing origin.
                        var at=gate && c.Pen(p.pos).y<4.8f?c.Pickup(i+rank*c.Lanes):
                            c.Station(c.LaneX(i),gate?4.6f:p.line);
                        if(Walk(p,at,gate?4.75f:2.92f,.075f,true))
                            p.heading=Vector2.Lerp(p.heading,c.Uphill,.32f).normalized;
                        tail=c.Pen(p.pos).y;
                    }
                }
            }
        }
        void Ride(Visitor p)
        {
            var l=Chair(p.Leg.lift);
            p.metres=ChairMetres(l,p.seatCode);
            p.speed=l.Speed;
            p.heading=l.cable.Uphill;
            var seat=l.cable.PassengerAt(p.seat,p.metres,out _);
            p.pos=new Vector2(seat.x,seat.z);
            if(p.metres<l.cable.RideLength) return;
            FirstAscent(l,p);
            if(l.type=="gondola") p.pos=CabinExit(l,p.seat);
            p.speed=3.5f;
            p.platform=p.pos;
            NextLeg(p);
        }
        // The skier is on the centre island. Test the first six metres of the
        // glide against both the departing cabin and the next one. Rope metres
        // include the uneven speed through the turn on short spans.
        static bool ClearExit(Lift lift,Vector2 start,Vector2 exit,Vector2 downhill)
        {
            var c=lift.cable;
            var path=exit-start;
            float distance=path.magnitude;
            var heading=path.normalized;
            float phase=Repeat((float)(lift.rope%c.spacing)-c.span%c.spacing,c.spacing);
            // Stations advance before walkers. The first step happens with
            // the cabin already at this phase, not one tick further round.
            float speed=3.5f,d=0;
            for(int step=0;d<6;step++)
            {
                speed=WalkingSpeed(speed,4);
                d+=speed*Dt;
                var point=d<distance?start+heading*d:exit+downhill*(d-distance);
                float now=phase+step*Dt*lift.Speed;
                // At the piste the skier can start turning and gaining speed.
                float clearance=d<distance-.28f?.43f:.82f;
                for(int offset=0;offset<=1;offset++)
                {
                    float progress=now-offset*c.spacing;
                    if(progress<-8 || progress>c.turn+8) continue;
                    var grip=c.Rope(c.CarrierDistance(c.span+progress),out var axis);
                    var diff=point-new Vector2(grip.x,grip.z);
                    if(Abs(Vector2.Dot(diff,Valley.Right(axis)))<1.43f+clearance &&
                        Abs(Vector2.Dot(diff,axis))<1.48f+clearance) return false;
                }
            }
            return true;
        }

        void Unload(Visitor p)
        {
            var leg=p.Leg;
            var r=Trail(leg.run);
            float start=leg.start+Min(3,(leg.end-leg.start)*.18f);
            var lift=Chair(p.lastLift);
            var exit=p.landing??=lift?.cable.Landing(p,r,start)??r.path.Centre(start);
            if((p.pos-p.platform).sqrMagnitude<.0001f && lift?.type=="gondola")
            {
                if(p.time<lift.cable.spacing/lift.Speed && !ClearExit(lift,p.pos,exit,r.path.Direction(start)))
                {
                    p.speed=0;
                    p.heading=lift.cable.Uphill;
                    return;
                }
                p.speed=3.5f;
            }
            if(lift?.cable.SurfaceLift==true)
            {
                // Coast out along the track, then arc towards the downhill tangent.
                // Keep the outside skier in a pair ahead through the merge.
                var c=lift.cable;
                float length=Dist(p.platform,exit);
                float t=Clamp01(p.time*3.1f/Max(3,length+2+p.seat*.65f));
                var a=p.platform+c.Uphill*(c.Carpet?2.45f:1.75f+p.seat*.55f);
                var b=exit-r.path.Direction(start)*Min(3,length*.36f);
                float u=1-t;
                var point=p.platform*(u*u*u)+a*(3*t*u*u)+b*(3*t*t*u)+exit*(t*t*t);
                var delta=point-p.pos;
                if(delta.sqrMagnitude>.000001f) p.heading=delta.normalized;
                p.speed=delta.magnitude/Dt;
                p.pos=point;
                if(t>=1) BeginRun(p,start);
                return;
            }
            if(Walk(p,exit,4,.28f,true)) BeginRun(p,start);
        }

        // Close only new valley departures. Transfer lifts and occupied carriers finish the
        // work they accepted. A guest changing buses can still complete that journey.
        void Gates()
        {
            foreach(var p in s.people)
            {
                if(p.step!=0 || p.trip!=null || p.mode!=Activity.Queue && p.mode!=Activity.Approach && p.mode!=Activity.Rest) continue;
                if(p.evening==s.day && NightTrip?.Includes(p.Leg.lift)==true) continue;
                Apres(p);
            }
        }
    }
}
