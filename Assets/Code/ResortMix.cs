using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        public Vector2? NearestTrees(Vector2 here)
        {
            Vector2? result=null;
            float best=45*45;
            foreach(var tree in trees)
            {
                float distance=(tree.XZ-here).sqrMagnitude;
                if(distance>=best) continue;
                result=tree.XZ;
                best=distance;
            }
            return result;
        }
    }

    public sealed partial class OpeningDay
    {
        // Only one voice per group, even when a whole queue is in earshot.
        struct Nearby<T> where T:class
        {
            public T subject;
            public float gain;
            public Vector3? point;
            public void Centre(T item)
            {
                subject=item; gain=1; point=null;
            }
            public void Offer(T item,Vector2 position,float radius,Vector3 eye,Valley terrain)
            {
                if(gain>=1 || Abs(position.x-eye.x)>radius || Abs(position.y-eye.z)>radius) return;
                Vector3 at=terrain.Ground(position,1);
                float level=DistanceGain(eye,at,radius);
                if(level<=.012f || level<=gain) return;
                gain=level; point=at; subject=item;
            }
        }
        static float DistanceGain(Vector3 eye,Vector3 point,float radius)
            => SmoothStep(0,1,1-Vector3.Distance(point,eye)/radius);

        float nextBell,nextReverse,nextFirework,nextForest,nextCowbells,terminalPhase;
        int previousHour,previousSpan;
        Lift terminal,ridden;
        bool topStation;
        Vector2? forest;
        void ResetResortMix()
        {
            recordings.Silence(true);
            terminal=ridden=null;
            previousHour=-1;
            nextBell=nextFirework=nextReverse=nextForest=0;
            nextCowbells=Time.unscaledTime+12;
            forest=null;
        }
        void MixResort(Vector3 eye,Visitor p,bool carving)
        {
            if(Race?.free==true)
            {
                if(!Paused)
                {
                    bool pair=Race.partner!=null;
                    SkiSound(Race,"rider",pair?-.65f:0);
                    if(pair) SkiSound(Race.partner,"partner",.65f);
                }
            }
            else MixVisitors(eye,p,carving);
            if(Race==null)
            {
                MixCable(eye,p);
                MixMachines(eye,p);
                MixBuildings(eye);
            }
            else if(Race.ride!=null && !Paused) MixCable(eye,Race.ride.passenger);
            else terminal=ridden=null;
            MixValley(eye);
        }

        void SkiSound(Slalom run,string channel,float pan)
        {
            var p=replay>=0?run.ghost:run.rider;
            bool moving=replay>=0?replay<run.Elapsed:run.count==0 && (!run.finished || run.runOut>0 && run.ride==null && p.speed>.5f);
            if(recordings.Enter(channel+"-clip",run.count>0?run:null)) recordings.Shot("gear",.19f);
            if(!moving || p.jump.flying) return;
            float speed=Clamp01(p.speed/16);
            float edge=Clamp01(Abs(p.bank)*1.3f+p.braking*.71f);
            var cell=Game.snow.At(p.pos);
            bool deep=Game.snow.PracticePowder || cell==null;
            string surface=deep?p.board?"board-powder":"ski-powder":
                ResortRecordings.Surface(p.board,cell,Game.Weather.cm>0 && Game.TemperatureAt(p.pos)<=0);
            float gain=(pan==0?.46f:.31f)*speed*(.64f+.9f*edge);
            recordings.Loop(channel,surface,gain,null,.74f+.39f*speed+.09f*edge,pan);
            if(recordings.Enter(channel+"-touch",p.jump.landing>.4f?p:null))
                recordings.Shot(p.board?"board-brake":"ski-brake",.12f+.16f*speed);
            if(recordings.Enter(channel+"-brake",p.braking>.45f && speed>.26f?p:null))
                recordings.Shot(p.board?"board-brake":"ski-brake",.32f);
        }

        static bool Walking(Visitor p)=>!p.onSnow && p.speed>.15f &&
            p.mode is Activity.Approach or Activity.Crossing or Activity.Visit or Activity.Rejoin or Activity.ToParty or Activity.Leave;

        void MixVisitors(Vector3 eye,Visitor p,bool carving)
        {
            Nearby<Visitor> rider=default,feet=default,fallen=default,terrace=default;
            if(carving && !p.jump.flying) rider.Centre(p);
            if(p!=null && Walking(p)) feet.Centre(p);
            if(p?.mode==Activity.Fall) fallen.Centre(p);
            if(Race==null)
                foreach(var v in Game.s.people)
                {
                    if(Abs(v.pos.x-eye.x)>52 || Abs(v.pos.y-eye.z)>52) continue;
                    if(v.mode==Activity.Ski && !v.jump.flying && v.speed>2) rider.Offer(v,v.pos,46,eye,map);
                    if(Walking(v)) feet.Offer(v,v.pos,29,eye,map);
                    if(v.mode==Activity.Fall || v.mode==Activity.Stranded && v.injured) fallen.Offer(v,v.pos,36,eye,map);
                    if(v.mode==Activity.Party) terrace.Offer(v,v.pos,52,eye,map);
                }
            if(recordings.Enter("binding",Race?.count>0?Race:p?.mode==Activity.Unload?p:null)) recordings.Shot("gear",.29f);
            var skier=rider.subject;
            float speed=skier!=null?Clamp01(skier.speed/13):0;
            if(skier!=null)
            {
                float edge=Clamp01(Abs(skier.bank)*1.3f+skier.braking*.71f);
                float level=(carving?.46f:.23f)*speed*(.64f+.9f*edge);
                bool snowfall=Game.Weather.cm>0 && Game.TemperatureAt(skier.pos)<=0;
                var surface=ResortRecordings.Surface(skier.board,Game.snow.At(skier.pos),snowfall);
                recordings.Loop("rider",surface,level*rider.gain,rider.point,.74f+.39f*speed+.09f*edge);
            }
            if(recordings.Enter("braking",skier?.braking>.45f && speed>.26f?skier:null))
                recordings.Shot(skier.board?"board-brake":"ski-brake",.48f*rider.gain,rider.point);
            if(recordings.Enter("fall",fallen.subject)) recordings.Shot("fall",.48f*fallen.gain,fallen.point);
            if(feet.subject is Visitor walker)
            {
                float d=map.Offset(walker.pos);
                string id=walker.mode==Activity.Crossing && d>5 && d<25?"boots-wood":Abs(d)<14?"boots-street":"boots-snow";
                recordings.Loop("feet",id,.19f*feet.gain,feet.point,Clamp(.65f+walker.speed*.18f,.75f,1.3f));
            }
            recordings.Loop("terrace","terrace",.2f*terrace.gain,terrace.point);
        }

        void MixCable(Vector3 eye,Visitor p)
        {
            Nearby<Lift> station=default,queue=default;
            foreach(var l in Game.s.lifts)
            {
                if(l.spinning)
                {
                    station.Offer(l,l.bottom,94,eye,map);
                    station.Offer(l,l.top,94,eye,map);
                }
                if(l.waiting>0) queue.Offer(l,l.bottom,51,eye,map);
            }
            if(station.subject is Lift lift)
            {
                recordings.Loop("station","lift-drive",.27f*station.gain,station.point);
                bool top=station.point.Value==map.Ground(lift.top,1);
                float spacing=lift.cable.spacing;
                float phase=Repeat((float)(lift.rope%spacing)-(top?lift.cable.span%spacing:0),spacing);
                if(!lift.cable.SurfaceLift && terminal==lift && top==topStation && phase<terminalPhase)
                    recordings.Shot(lift.type=="gondola"?"gondola-door":"chair",.28f*station.gain,station.point);
                terminalPhase=phase;
                topStation=top;
            }
            terminal=station.subject;
            if(queue.subject!=null)
                recordings.Loop("queue","lift-queue",queue.gain*(.09f+.025f*Min(6,queue.subject.waiting)),queue.point);
            var ride=watch==Watch.Lift?Game.Chair(watchId):p?.mode==Activity.Lift?Game.Chair(p.Leg.lift):null;
            if(ride!=null)
            {
                var cable=ride.cable;
                float metres=watch==Watch.Lift?(float)ride.rope:p.metres;
                // The watch camera rides around both terminals. No towers on the turns.
                float travel=Clamp(metres,0,cable.span)+Clamp(metres-cable.span-cable.turn,0,cable.span);
                int span=FloorToInt(travel/cable.Bay);
                if(!ride.cable.Carpet && ride==ridden && span>previousSpan && (ride.spinning || Race?.ride?.lift==ride)) recordings.Shot("sheaves",.29f);
                previousSpan=span;
                if(ride.type=="gondola") recordings.Loop("cabin","cabin",.23f);
            }
            ridden=ride;
        }

        void MixMachines(Vector3 eye,Visitor p)
        {
            Nearby<WorkOrder> groom=default;
            var target=watch==Watch.Crew?Game.Job(watchId):Assignment=="groomer"?Game.Job(subjectId):null;
            foreach(var job in Game.s.jobs)
            {
                if(!job.Visible) continue;
                if(job==target) groom.Centre(job);
                else groom.Offer(job,job.pos,97,eye,map);
            }
            if(groom.subject is WorkOrder cat)
            {
                bool driving=cat.phase is WorkPhase.Grooming or WorkPhase.Turning or WorkPhase.Backing or WorkPhase.Resume;
                float speed=cat.controlled?Clamp01(Abs(cat.driveSpeed)/7.2f):driving?.72f:0;
                bool moving=speed>.02f;
                recordings.Loop("engine",moving?"groom-drive":"groom-idle",.4f*groom.gain,groom.point,.85f+speed*.28f);
                if(moving && cat.Tilling) recordings.Loop("tiller","groom-tiller",.25f*groom.gain,groom.point,.9f+speed*.14f);
                if(cat.phase==WorkPhase.Backing && Time.unscaledTime>=nextReverse)
                {
                    recordings.Shot("reverse",.19f*groom.gain,groom.point);
                    nextReverse=Time.unscaledTime+2.6f;
                }
            }

            Nearby<Coach> bus=default,car=default;
            int id=watch==Watch.Bus?watchId:Assignment=="bus"?subjectId:p?.mode==Activity.Bus?p.bus:-1;
            foreach(var o in Game.s.road)
            {
                if(!o.Bus) car.Offer(o,o.Position(map),31,eye,map);
                else if(o.id==id) bus.Centre(o);
                else bus.Offer(o,o.Position(map),76,eye,map);
            }
            var b=bus.subject;
            if(b!=null)
                recordings.Loop("bus",b.speed>1?"bus-drive":"bus-idle",.32f*bus.gain,bus.point,.88f+.46f*Clamp01(b.speed/13));
            if(recordings.Enter("stop",b?.hold>0?b:null))
            {
                recordings.Enter("doors",null);
                recordings.Shot("bus-brake",.32f*bus.gain,bus.point);
            }
            if(b?.hold>0 && b.door<=0 && recordings.Enter("doors",b)) recordings.Shot("bus-door",.25f*bus.gain,bus.point);
            if(recordings.Enter("car",car.gain>.25f && car.subject.speed>1?car.subject:null)) recordings.Shot("car",.21f*car.gain,car.point);
        }

        void MixBuildings(Vector3 eye)
        {
            Nearby<Building> lesson=default,dining=default,cannon=default;
            foreach(var b in Game.s.buildings)
            {
                if(Abs(b.pos.x-eye.x)>81 || Abs(b.pos.y-eye.z)>81) continue;
                if(b.type=="school" && Game.Booked(b.id)>0) lesson.Offer(b,b.pos,58,eye,map);
                if(b.type is "cafe" or "bar" or "restaurant" && Game.Booked(b.id)>0) dining.Offer(b,b.pos,46,eye,map);
                if(Game.Spraying(b)) cannon.Offer(b,b.pos,81,eye,map);
            }
            recordings.Loop("lesson","lesson",.2f*lesson.gain,lesson.point);
            recordings.Loop("dining","dining",.2f*dining.gain,dining.point);
            recordings.Loop("cannon","cannon",.29f*cannon.gain,cannon.point);
        }

        void MixValley(Vector3 eye)
        {
            var s=Game.s;
            var here=new Vector2(eye.x,eye.z);
            float now=Time.unscaledTime;
            float height=Abs(eye.y-map.Height(here));
            float offset=Abs(map.Offset(here));
            if(now>=nextForest)
            {
                forest=height<55?world.NearestTrees(here):null;
                nextForest=now+1;
            }
            if(forest.HasValue)
            {
                var tree=map.Ground(forest.Value,4);
                float gain=DistanceGain(eye,tree,55);
                recordings.Loop("woods","forest",.095f*gain,tree);
                if(Race==null && s.tick<Season.LastLift && offset>125 && gain>.38f && now>=nextCowbells)
                {
                    recordings.Shot("cowbells",.095f*gain,tree);
                    nextCowbells=now+53;
                }
            }
            if(recordings.Enter("slide",s.incident?.phase=="Sliding"?s.incident:null))
            {
                recordings.Shot("slide-crack",.45f);
                recordings.Shot("avalanche",.54f);
            }
            if(Game.Fireworks && now>=nextFirework)
            {
                var at=map.Ground(Game.MarketSite,40);
                float gain=DistanceGain(eye,at,390);
                if(gain>0) { recordings.Shot("firework",.42f*gain,at); nextFirework=now+3.8f; }
            }
            int hour=s.day*24+s.tick/Season.Hour;
            if(hour==previousHour || now<nextBell || offset>=94 || height>=140 || watch!=Watch.None) return;
            Vector2 a=map.towns[1].At,b=map.towns[2].At;
            var church=map.Ground((here-a).sqrMagnitude<(here-b).sqrMagnitude?a:b,8);
            float bells=DistanceGain(eye,church,167);
            if(bells<.05f) return;
            recordings.Shot("bells",.36f*bells,church);
            previousHour=hour;
            nextBell=now+15;
        }
    }
}
