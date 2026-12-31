using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Model coordinates from the hand grips of the three platform poses.
    public static class PlatformHand
    {
        public static readonly Vector3 Goggles=new(.48f,1,.145f);
        public static readonly Vector3 Wave=new(.2f,1.49f,.145f);
    }

    internal sealed partial class AlpineWorld
    {
        readonly int[] jackets={0xff731c,0xf33321,0x214bc5,0xf8b90d,0x00a782,0x008bc7,0xed2263,0x772ab6,0x0dcfa5,0x1d3255,0xcf224b,0x64b223};
        readonly string[] paints={"E33D2B","356AA3","F6E3BA","303F52","53AC9D","F29936","FCFAFF","64798B"};
        readonly Vector2[] glades={new(-632,-490),new(-42,-327),new(819,260),new(-130,-449),new(35,-450),new(45,-389),new(2,-365)};
        Vector2 den;
        public static Vector2 Pos(Visitor p,float alpha)
            => p.previous && p.lastMode==p.mode?Vector2.Lerp(p.lastPos,p.pos,alpha):p.pos;
        public static float WalkMetres(Visitor p,float blend)
            => p.walked-(p.previous && p.lastMode==p.mode?(1-blend)*Vector2.Distance(p.lastPos,p.pos):0);
        public static float PushPhase(Visitor p,float blend)
            => Repeat(WalkMetres(p,blend)/(p.board?2.45f:3.1f)+p.id*.137f,1);
        public static Vector2 Direction(Visitor p,float alpha)
        {
            var dir=p.previous && p.lastMode==p.mode?Vector2.Lerp(p.lastHeading,p.heading,alpha):p.heading;
            return dir.sqrMagnitude>.0001f?dir.normalized:Vector2.up;
        }

        public Vector3 Position(Season g,Visitor p,float blend=1)
        {
            if(p.mode==Activity.Lift)
            {
                var l=g.Chair(p.Leg.lift);
                if(l.type=="gondola") return CabinSeat(p,l,blend,out _,out _);
                float d=Travel(p,l,blend);
                if(l.cable.SurfaceLift)
                {
                    var foot=l.cable.SurfaceFoot(p.seat,d);
                    return l.cable.Carpet?foot:g.Terrain.Ground(new Vector2(foot.x,foot.z),Snowpack.Skin);
                }
                var seat=l.cable.PassengerAt(p.seat,d,out _)+Vector3.up*.87f;
                var grip=l.cable.Carrier(d,out _);
                return grip+Wind.Tilt(l,p.seatCode)*(seat-grip);
            }
            if(p.mode==Activity.Break)
            {
                var b=g.Shop(p.service);
                if(b.spec.Food && p.seat<8 || b.type=="bench" && p.seat<4)
                    // A fixed seated pose cannot travel through the chalet wall from the till.
                    return Terraces.Seat(map,b,p.seat);
                return map.Ground(b.Local(0,b.spec.size+1));
            }
            if(p.mode==Activity.Bus)
                foreach(var bus in g.s.road) if(bus.id==p.bus)
                {
                    var stop=bus.Position(map,blend);
                    return map.Ground(stop,.137f)+Slope(stop,map.AlongRoad(stop.x)*bus.dir)*Season.BusAnchor(p.coachSeat);
                }
            var point=Pos(p,blend);
            if(p.mode==Activity.Ski && Jump.Pose(p,blend) is {flying:true} air)
                return new Vector3(point.x,Max(air.height,g.snow.Top(point)),point.y);
            float offset=0;
            if(p.mode==Activity.Crossing)
            {
                if(!p.onSnow && p.trip?.ski!=true) return new Vector3(point.x,FootCrossing(map,point),point.y);
                offset=g.CrossingHeight(p);
            }
            else if(!p.onSnow && p.plaza>0 && (p.mode is Activity.Visit or Activity.Rejoin) && g.Shop(p.plaza) is Building plaza)
                offset=SkiContact.PavingHeight(point,plaza,.095f);
            else if(p.mode==Activity.Ski || p.mode==Activity.Fall || p.mode==Activity.Stranded)
                offset=Snowpack.Skin+g.snow.RiseAt(point);
            else if(Abs(map.Offset(point))<8.5f) offset=RiderAnimator.OnFoot(g,p) ? .142f : .16f;
            return map.Ground(point,offset);
        }
        public bool Rendered(Season g,Visitor p)
        {
            if(p.mode==Activity.Lift) return true;
            if(!p.PhysicallyHere) return false;
            if(p.mode!=Activity.Break) return true;
            var b=g.Shop(p.service);
            return b!=null && (b.spec.Food && p.seat<8 || b.type=="bench" && p.seat<4);
        }
        // A step has two ground contacts. Transfer the weight while the other
        // foot clears the snow. The imported walking pose starts at full stride.
        static Vector4 Walk(float phase,float pace,float rest,float glance)
        {
            float lift=Sin(phase);
            // The rigid crowd meshes have a single hip hinge. Keep the
            // supporting leg close to constant speed, ease through reversal.
            float swing=Asin(.985f*Cos(phase))/1.3974f;
            return new Vector4(swing*pace-rest,Max(0,-lift)*pace*.72f,Max(0,lift)*pace*.72f,glance);
        }

        // The goggles pose was fitted to the right mitten of both sports in
        // CharacterGroups.json. Use the same offset as its imported joint.
        void Handset(Vector3 at,Quaternion rotation,float scale,float adjust,bool cameraMode)
        {
            float range=Vector3.Distance(eye,at);
            if(range>40) return;
            var hand=new Vector3(-.18f,2.4f,.676f)+PlatformHand.Goggles*(adjust-1);
            // The screen looks back at its owner. The camera lens faces out.
            Prop(cameraMode?"SmartphoneCamera":"SmartphoneMap",at+rotation*(hand*scale),
                rotation*Quaternion.Euler(0,180,0),range/7,"Grip");
        }

        void Person(Season g,Visitor p,float blend,bool ghost=false,bool distant=false)
        {
            if(!Rendered(g,p)) return;
            float ageScale=GuestScale(p);
            float size=CrowdFit.Rider*ageScale;
            if(p.mode==Activity.Lift && g.Chair(p.Leg.lift) is Lift lift && lift.type=="gondola")
            {
                var point=CabinSeat(p,lift,blend,out var orientation,out float sit);
                if((point-eye).sqrMagnitude>66*66) return;
                bool seated=sit>.68f;
                var kind=seated?"GondolaPassenger":p.board?"SnowboarderCarry":"SkierCarry";
                var move=seated?default:Walk(Travel(p,lift,blend)*1.81f,.64f*(1-sit),1,0);
                // The cabin marker is below and ahead of its seat cushion.
                // Smaller passengers still sit on the same cushion.
                if(seated) point+=orientation*new Vector3(0,.365f,-.192f)*(1-ageScale);
                else point.y+=CrowdFit.Boot*(CrowdFit.Rider-size);
                models.Put(kind,point,orientation,seated?ageScale:size,new ModelBank.Motion(pose:move),Jacket(p),p);
                return;
            }
            var at=Position(g,p,blend);
            if(!models.Visible(at,4))
            {
                if(p.Parked) ParkGear(g,p);
                return;
            }
            if(!ghost && !distant && Collect(g,p,at)) return;
            var dir=Direction(p,blend);
            string pose=p.board?"Snowboarder":"Skier";
            bool customLunch=false;
            float time=g.Seconds-(1-blend)*Season.Dt;
            float step=p.Skiing?0:WalkMetres(p,blend)*(2*PI/(1.14f*ageScale))+p.id;
            float look=Sin(time*1.36f+1.3f*p.id)*.61f+Sin(time*2.03f+p.id)*.39f;
            Vector4 gesture=default,edges=default;
            var rot=Face(dir);
            if(p.mode==Activity.Lift)
            {
                var chair=g.Chair(p.Leg.lift);
                if(chair.cable.SurfaceLift)
                {
                    rot=chair.cable.Carpet?Quaternion.LookRotation(chair.cable.Terminal(true)-chair.cable.Terminal(false)):
                        Slope(p.pos,chair.cable.Uphill);
                    at-=rot*Vector3.up*((p.board?SkiContact.Board:SkiContact.Ski)*size);
                    models.Put(pose,at,rot,size,default,Jacket(p),p);
                    return;
                }
                var sole=chair.cable.PassengerAt(p.seat,Travel(p,chair,blend),out float sit);
                at+=Vector3.up*(.87f*(size-1)*(1-sit));
                pose+="Seated";
                rot=Wind.Tilt(chair,p.seatCode)*Face(chair.cable.Uphill);
                float swing=SmoothStep(0,1,(sole.y-map.Height(p.pos)-.16f)/1.1f)*sit;
                float kick=time*2.56f+p.id;
                gesture=new Vector4(Sin(kick)*swing,Sin(kick-.96f)*swing,1-sit,look*sit);
            }
            else if(p.mode==Activity.Break)
            {
                var b=g.Shop(p.service);
                size=ageScale;
                var friend=Day?.RiderFor(p);
                customLunch=friend!=null;
                pose=(friend?.Name??pose)+"Lunch";
                rot=Face(-b.Forward*b.SeatSide(p.seat));
                gesture=new Vector4(Season.Sip(g.Seconds,p.id),Max(0,look),CrowdFit.LunchDrop(size),0);
            }
            else if(p.Parked)
            {
                ParkGear(g,p);
                var rhythm=new DanceStep(p,floorBeat);
                int style=rhythm.slot%3;
                pose="Dancer"+(style+1);
                float swing=Sin(rhythm.beat*PI);
                float punch=rhythm.accent*(2*rhythm.pulse-1);
                rot=Slope(p.pos,dir);
                gesture=new Vector4(.84f*swing+.45f*punch,-.9f*swing+.56f*punch,
                    .7f*rhythm.sway+.38f*swing,punch+.25f*swing)*rhythm.energy;
                if(!p.Dancing)
                {
                    // This guest is between the rack and the dance floor.
                    // Keep the parked gear in its slot and move with the feet.
                    float pace=Clamp01(p.speed/1.4f);
                    gesture=new Vector4(-Sin(step),Sin(step),.38f*Cos(step),.22f*look)*pace;
                }
                models.Put(pose,at,rot,CrowdFit.Dancer*ageScale,new ModelBank.Motion(pose:gesture),Jacket(p),p);
                return;
            }
            else if(p.mode==Activity.Fall || p.mode==Activity.Stranded)
            {
                float age=Max(0,p.time-(1-blend)*Season.Dt);
                float rise=p.mode==Activity.Fall?SmoothStep(0,1,(age-p.recovery+.67f)/.67f):0;
                float down=SmoothStep(0,1,age/.37f)*(1-rise);
                if(down<.73f && (p.mode==Activity.Fall || p.injured))
                {
                    pose+="Traverse";
                    gesture=new Vector4(-down*.76f,down*.81f,down,0);
                    at=SkiContact.Place(g.snow,p.pos,dir,p.board,out rot,scale:size);
                    rot*=Quaternion.Euler(-down*56,0,(p.id%2==0?1:-1)*down*39);
                }
                else
                {
                    pose+="Fallen";
                    gesture.w=SmoothStep(0,1,age*.91f)*(.66f+.33f*look);
                    rot=Slope(p.pos,dir)*Quaternion.Euler((1-down)*49,0,0);
                }
            }
            else if(p.mode==Activity.Ski)
            {
                if(ghost) pose+="Ghost";
                else if(p.tuck>.38f) pose+="Tuck";
                else if(!p.board && p.skill==0) pose+="Beginner";
                else if(!p.board && p.skill==2) pose+="Expert";
                float edge=p.previous && p.lastMode==Activity.Ski?Lerp(p.lastBank,p.bank,blend):p.bank;
                float stroke=Sin(p.phase)*p.push;
                float reach=.4f*p.braking+.076f*look+stroke;
                gesture=new Vector4(reach-.81f*edge,reach+.81f*edge,edge,.88f*edge+look*.22f);
                if(p.assistUntil>g.s.elapsed)
                {
                    float help=SmoothStep(0,1,(p.assistUntil-g.s.elapsed)/(.42f*Season.Hz));
                    gesture.x+=.66f*help;
                    gesture.w-=.72f*help;
                }
                bool beginner=pose=="SkierBeginner";
                var gear=p.board?SkiContact.Gear.Snowboard:beginner?SkiContact.Gear.Beginner:SkiContact.Gear.Parallel;
                float wedge=beginner?p.Wedge:0;
                if(beginner) gesture.w=wedge;
                var jump=Jump.Pose(p,blend);
                if(jump.flying)
                {
                    rot=FlightPitch(dir,p.speed,jump);
                    at-=rot*Vector3.up*((p.board?SkiContact.Board:SkiContact.Ski)*size);
                    gesture.z=0;
                }
                else
                {
                    at=SkiContact.Carve(g.snow,Pos(p,blend),dir,edge,p.skill,gear,wedge,out var tilt,out edges,size);
                    rot=tilt*Quaternion.Euler(0,0,-edge*SkiContact.Lean);
                    if(!ghost && p.speed>3) Spray(p,at,jump.landing);
                }
                if(jump.flying || jump.landing>0)
                {
                    var reaction=new JumpReaction(p,jump);
                    // The crowd meshes have just one hinge per arm.
                    gesture.x+=reaction.Swing(-1);
                    gesture.y+=reaction.Swing(1);
                }
            }
            else if(p.mode==Activity.Queue && g.Chair(p.Leg.lift)?.type=="gondola" ||
                    p.mode==Activity.Unload && g.Chair(p.lastLift)?.type=="gondola")
            {
                // Carry the skis through the doors, including the turns on
                // the island. Put them on again at the head of the run.
                gesture=Walk(step,1.47f*Clamp01(p.speed/1.26f),1,look*.37f);
                at.y+=Snowpack.Skin-CrowdFit.Boot*size;
                pose+="Carry";
            }
            else if(p.onSnow)
            {
                pose+="Traverse";
                float pace=Clamp01(p.speed*.66f);
                float push=PushPhase(p,blend)*2*PI;
                float stroke=Sin(push)*pace;
                float check=Season.CheckBindings(p,time);
                gesture=new Vector4(stroke,p.board?Max(0,Cos(push))*pace:stroke,check,look*.62f*(1-check));
                if(p.mode!=Activity.Crossing && Abs(map.Offset(p.pos))>8.5f)
                    at=SkiContact.Place(g.snow,Pos(p,blend),dir,p.board,out rot,p.plaza>0?g.Shop(p.plaza):null,size);
                else
                {
                    rot=Slope(p.pos,dir);
                    at.y+=.005f-size*(p.board?SkiContact.Board:SkiContact.Ski);
                }
                if(p.trip?.ski==true && p.trip.next>0)
                {
                    float d=map.Offset(p.pos);
                    float slope=(Season.Deck(d+1)-Season.Deck(d-1))*.5f;
                    rot*=Quaternion.Euler(Atan(slope)*Rad2Deg*Sign(dir.y),0,0);
                }
            }
            else
            {
                var action=g.Platform(p,blend);
                bool idle=p.mode==Activity.Waiting && p.speed<=.05f || p.mode==Activity.Rest && p.stay>0;
                float stride=1.47f*Clamp01(p.speed/1.26f);
                if(idle)
                {
                    bool hail=action.wave>.59f,reach=action.adjust>.6f;
                    pose+=hail?"Wave":reach?"Goggles":"Queue";
                    rot*=Quaternion.Euler(0,action.wave*21,0);
                    at+=rot*Vector3.right*action.sway*(.52f*size);
                    float arm=reach?action.adjust-1:hail?action.wave-1:Max(action.wave,action.adjust);
                    gesture=new Vector4(arm,action.wrist,0,p.mode==Activity.Waiting?action.look:look);
                }
                else
                {
                    pose+="Carry";
                    gesture=Walk(step,stride,1,look*.58f);
                }
                at.y+=(-CrowdFit.Boot+stride*Sin(step)*Sin(step)*.017f)*size;
                rot*=Quaternion.Euler(0,Sin(step)*stride*3,0);
                if(idle && action.adjust>.67f && action.wave<=.59f) Handset(at,rot,size,action.adjust,action.photo);
            }
            models.Put(pose,at,rot,size,new ModelBank.Motion(pose:gesture,edges:edges),ghost || customLunch?0:Jacket(p),p);
        }
        void Traffic(Season g,float blend)
        {
            for(int i=0;i<4;i++)
            {
                Promenade(g,i,blend);
                string signal=g.Signal(i)<11.2f?"CrossingStop":"CrossingGo";
                for(int side=-1;side<=1;side+=2)
                {
                    var p=map.Crossing(i,side);
                    models.Put(signal,map.Ground(p,.17f),Face(Right(map.AlongRoad(p.x))));
                }
            }
            int visible=0;
            foreach(var o in g.s.road)
            {
                float x=o.Pose(blend);
                var p=map.Beside(x,o.dir*2.12f);
                var at=map.Ground(p,.137f);
                if(!models.Visible(at,9)) continue;
                string id=o.Bus?"SkiBus":(o.id%3==0?"SkiCar_":"Car_")+paints[o.paint];
                float door=SmoothStep(0,1,Min(4.2f-o.hold,o.hold)/.36f);
                var heading=Slope(p,map.AlongRoad(x)*o.dir);
                models.Put(id,at,heading,1,new ModelBank.Motion(o.rotation,door),owner:o);
                if(o.Bus && o.id<8 && (eye-at).sqrMagnitude<110*110)
                {
                    BusRiders(g,o,at,heading,door);
                    visible|=1<<o.id;
                }
            }
            CloseInteriors(visible);
        }
        public Vector3 Balloon(Season g,int id,out float flame)
        {
            float t=g.Seconds;
            float a=t*.0061f+.358f+id*2*PI/3;
            var p=map.Beside(939*Sin(a),58*Sin(t*.015f-.34f+2.8f*id));
            float beat=Repeat(t+id*3.8f+1.4f,10);
            flame=Clamp01(Min(beat,3.8f-beat)*4);
            return map.Ground(p,51+id*39+5.2f*Sin(beat*PI*.2f-1.76f));
        }

        void ChooseDen(Season g)
        {
            den=glades[0];
            foreach(var glade in glades)
            {
                bool open=true;
                foreach(var f in g.Facilities)
                    if(Vector2.Distance(glade,f.Point)<21 || f is Piste r && r.path.Closest(glade).gap<16+r.width/2 ||
                        f is Lift lift && lift.cable.CableDistance(glade)<16) { open=false; break; }
                if(!open) continue;
                foreach(var fir in trees) if((glade-fir.XZ).sqrMagnitude<196) { open=false; break; }
                if(!open) continue;
                den=glade; break;
            }
        }
        public Vector3 Fox(Season g,int id,out float jump,out Quaternion rotation)
        {
            float t=g.Seconds-id*1.35f+40,u=Repeat(t,8);
            float a=(Floor(t/8)+SmoothStep(0,1,(u-1.6f)/5.7f))*PI*.5f;
            float r=id==0?8.6f:6.6f;
            float pulse=Clamp01((u-1.88f)/1.08f);
            jump=4*pulse*(1-pulse);
            var pos=den+new Vector2(r*Cos(a),-r*.76f*Sin(a));
            var dir=new Vector2(-Sin(a),-.76f*Cos(a)).normalized;
            float sniff=1-SmoothStep(0,1,Abs(u-1.35f)/.78f);
            float stride=Clamp01(Sin(Clamp01((u-1.61f)/5.7f)*PI)*1.6f);
            rotation=Slope(pos,dir)*Quaternion.Euler(jump*(pulse-.5f)*112+sniff*8,0,stride*Sin(a*r*3)*3);
            return map.Ground(pos,.035f+jump*.68f+stride*.062f*Abs(Sin(a*r*6)));
        }
        void Wildlife(Season g)
        {
            if(g.Weather.cm==0)
            {
                for(int i=0;i<3;i++)
                {
                    var p=Balloon(g,i,out float flame);
                    var rot=Quaternion.Euler(0,180+9*Sin(g.Seconds*.012f+i),0);
                    models.Put("Balloon"+(i+1),p,rot,CrowdFit.Balloon);
                    if(flame>0) models.Put("BalloonFlame",p+Vector3.up*(3.6f*CrowdFit.Balloon),rot,
                        CrowdFit.Balloon*flame*(1+.15f*Sin(17*g.Seconds)));
                }
            }
            for(int i=0;i<2;i++)
            {
                var at=Fox(g,i,out float leap,out var rot);
                float t=g.Seconds-i*1.35f+40,u=Repeat(t,8);
                float phase=SmoothStep(0,1,(u-1.6f)/5.7f)*PI*(i==0?13:11);
                float reach=Sin(phase)*(.88f-.6f*leap);
                var gesture=new Vector4(reach-leap*.7f,-reach-leap*.7f,Sin(t*2.45f),Cos(u*2.3f)*Clamp01(3-u));
                models.Put(i==0?"Fox":"FoxCub",at,rot,1,new ModelBank.Motion(pose:gesture));
            }
        }
    }
}
