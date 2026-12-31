using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        const float Departure=6;
        int bankedPoints,completedRuns,destination;
        float departureTime,bestClean;
        readonly HashSet<int> skied=new();
        readonly List<(Piste piste,Lift lift)> connections=new();
        bool Exploring=>Race?.free==true && Race.partner==null && peaks==null;
        bool AtBase=>Exploring && Race.Complete && !Race.timeout && replay<0 && connections.Count>0;

        void ResetSkiSession()
        {
            completedRuns=bankedPoints=0;
            bestClean=0;
            skied.Clear();
            connections.Clear();
        }

        void FindConnections()
        {
            connections.Clear();
            if(!Exploring || Race.timeout) return;
            var here=Race.course.finish.pos;
            skied.Add(freeRun);
            foreach(var run in Game.s.runs)
            {
                var leg=Game.FreeLeg(run);
                if(leg.end-leg.start<14) continue;
                // Find the last open lift feeding this exact section, including itineraries
                // where a short connector separates the top station from the selected piste.
                Lift best=null;
                float distance=float.PositiveInfinity;
                foreach(var trip in Game.net.trips)
                {
                    Lift feeder=null;
                    foreach(var part in trip.legs)
                    {
                        if(part.IsLift) feeder=Game.Chair(part.lift);
                        if(feeder==null || !feeder.Open || part.run!=run.id ||
                            part.start!=leg.start || part.end!=leg.end) continue;
                        float d=(feeder.bottom-here).sqrMagnitude;
                        if(d<distance) { best=feeder; distance=d; }
                    }
                }
                if(best!=null) connections.Add((run,best));
            }
            // Prefer a nearby unvisited piste. Keep the menu order stable while browsing.
            destination=0;
            (bool same,bool visited,float distance) priority=(true,true,float.PositiveInfinity);
            for(int i=0;i<connections.Count;i++)
            {
                var next=connections[i];
                var cost=(next.piste.id==freeRun,skied.Contains(next.piste.id),(next.lift.bottom-here).sqrMagnitude);
                if(cost.CompareTo(priority)<0) { priority=cost; destination=i; }
            }
            if(connections.Count>0 && connections.TrueForAll(c=>skied.Contains(c.piste.id))) skied.Clear();
            departureTime=Departure;
        }

        void ChooseDestination(int offset)
        {
            if(!AtBase || Race.ride!=null) return;
            destination=(destination+offset+connections.Count)%connections.Count;
            departureTime=Departure;
            needsHud=true;
        }

        void BoardLift()
        {
            if(!AtBase || Race.ride!=null) return;
            Race.ride=new SkiLiftRide(connections[destination].lift,Race.rider);
            Paused=false;
            needsHud=true;
        }

        void StartNextRun()
        {
            if(!AtBase || Race.ride==null) return;
            bankedPoints+=Race.Form.points;
            bestClean=Max(bestClean,Race.Longest);
            completedRuns++;
            freeRun=connections[destination].piste.id;
            StartFree();
        }

        void TravelOn(float dt)
        {
            if(!AtBase) return;
            if(Race.ride==null)
            {
                Race.Coast(dt);
                departureTime-=dt;
                if(departureTime<=0) BoardLift();
                return;
            }
            Race.ride.Advance(dt);
            if(Race.ride.Progress>=1) StartNextRun();
        }

        void TransferInput(Keyboard k,Gamepad pad)
        {
            if(k?.spaceKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true) Pause();
            else if(k?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)
            {
                if(Race.ride==null) BoardLift(); else StartNextRun();
            }
            else if(k?.aKey.wasPressedThisFrame==true || k?.leftArrowKey.wasPressedThisFrame==true ||
                pad?.dpad.left.wasPressedThisFrame==true) ChooseDestination(-1);
            else if(k?.dKey.wasPressedThisFrame==true || k?.rightArrowKey.wasPressedThisFrame==true ||
                pad?.dpad.right.wasPressedThisFrame==true) ChooseDestination(1);
        }

        void TransferHud()
        {
            var next=connections[destination];
            var ride=Race.ride;
            var box=Box(Box(Root,"ski-tools center"),"tray dark capture ski-transfer");
            var title=Row(box);
            if(ride==null)
            {
                var run=Race;
                Label(title,run.improved?"PERSONAL BEST":"FINISH","eyebrow mint grow");
                Label(title,$"{run.Score:0.00} s     {run.peak*3.6f:0} km/h     +{run.Form.points} pts","bold");
                Label(box,$"{run.course.run.name}    ·    Turns {run.Form.turns}    ·    Jumps {run.Form.jumps}    ·    {bankedPoints+run.Form.points} pts total","mini subtle");
                Label(box,$"Falls {run.Falls}   ·   Clean {run.Longest:0} m   ·   Session best {Max(bestClean,run.Longest):0} m","mini mint");
                var select=Row(box);
                if(connections.Count>1) Button(select,"‹",()=>ChooseDestination(-1),"piste-step","previous-destination");
                Label(select,next.lift.name+"   /   "+next.piste.name,"bold grow ski-destination").name="next-piste-name";
                if(connections.Count>1) Button(select,"›",()=>ChooseDestination(1),"piste-step","next-destination");
                Live(box,()=>Paused?"Departure paused":(connections.Count>1?"A / D   Choose piste      ":"")+
                    $"Lift in {CeilToInt(departureTime)} s","mini subtle ski-destination");
            }
            else
            {
                Label(title,next.lift.name.ToUpperInvariant(),"eyebrow mint grow");
                Label(title,next.piste.name,"bold");
                var fill=Box(Box(box,"swatch"),"fill");
                reads.Add(()=>fill.style.width=Length.Percent(100*ride.Progress));
                Live(box,()=>Paused?"Paused":$"Run {completedRuns+2} next    /    {bankedPoints+Race.Form.points} pts","mini gold");
            }
            var options=Row(box);
            if(ride==null)
            {
                Button(options,"Ride lift",BoardLift,"primary grow","next-lift");
                Gap(options);
                Button(options,"Replay",()=>{replay=0; departureTime=Departure; Paused=false; snapView=needsHud=true;},"invert","free-replay");
                Gap(options);
                Button(options,"Retry",StartFree,"invert","free-retry");
            }
            else Button(options,"Skip ride",StartNextRun,"primary grow","skip-ride");
            Gap(options);
            var hold=Button(options,"Pause",Pause,"invert","ride-pause");
            reads.Add(()=>hold.text=Paused?"Resume":"Pause");
            Gap(options);
            Button(options,"Exit",EndRace,"invert","free-exit");
        }
    }
}
