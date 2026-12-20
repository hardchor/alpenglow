using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        enum Watch { None, Crew, Bus, Band, Balloon, Fox, Patrol, Lift, Terminal, Queue, Incident, Photo }
        Watch watch;
        int watchId;
        bool summit;
        Vector2 centre;
        float range=310,yaw,pitch=50,focusHeight=5,followRange=14,followYaw,followPitch=22;
        bool snapView,aboard,atTable,drivingTour,atSummit;
        public void SeeTown(int town)
        {
            Unfollow();
            centre=map.towns[Clamp(town,0,3)].At;
            range=372; yaw=-13; pitch=49; focusHeight=6;
            snapView=true;
        }
        void Frame(Route q,bool cable,bool trail)
        {
            Unfollow();
            var a=cable?q.bottom:q.line[^1]; var b=cable?q.top:q.line[0];
            pitch=53;
            yaw=Yaw(b-a)-14;
            centre=(a+b)*.5f;
            focusHeight=(Game.Terrain.Height(a)+Game.Terrain.Height(b))*.5f-Game.Terrain.Height(centre)+4;
            var target=Game.Terrain.Ground(centre,focusHeight);
            var viewTo=Quaternion.Inverse(Quaternion.Euler(pitch,yaw,0));
            float height=Tan(view.fieldOfView*.5f*Deg2Rad)*.72f;
            float width=height*view.aspect*.71f;
            float distance=78;
            void Include(Vector2 p)
            {
                var point=viewTo*(Game.Terrain.Ground(p)-target);
                distance=Max(distance,Max((Abs(point.x)+17)/width,(Abs(point.y)+13)/height)-point.z);
            }
            Include(a); Include(b);
            if(cable) Include(q.Station(0,20));
            if(trail) for(int i=0;i<q.line.Length;i+=5) Include(q.line[i]);
            range=Clamp(distance,75,1160);
            snapView=true;
        }
        void CentreOn(Vector2 p,float distance,float heading,float elevation)
        {
            Unfollow();
            centre=p; range=distance; yaw=heading; pitch=elevation; focusHeight=3;
            snapView=true;
        }
        public void Inspect(int id,bool far=false)
        {
            var f=Game.Get(id);
            if(f==null) return;
            if(Focused!=id) { pisteTab=0; resetScroll=true; }
            Focused=id;
            if(f is Lift l)
            {
                if(far) Frame(l.cable,true,false); else CentreOn(l.bottom,64,Yaw(l.cable.Uphill)+26,30);
            }
            else if(f is Piste r) Frame(r.path,false,true);
            else if(f is Building b) CentreOn(b.pos,b.type=="plaza"?85:45,b.yaw-154,32);
            Open("Inspect");
        }
        Visitor NextGuest()
        {
            var people=Game.s.people;
            if(Following!=null)
            {
                // Cycling by distance to a moving camera bounces between neighbours.
                int start=people.IndexOf(Following);
                Visitor fallback=null;
                for(int n=1;n<=people.Count;n++)
                {
                    var p=people[(start+n)%people.Count];
                    if(p==Following || p.mode==Activity.Home) continue;
                    if(p.mode==Activity.Ski) return p;
                    if(fallback==null && world.Rendered(Game,p)) fallback=p;
                }
                return fallback??Following;
            }
            Visitor winner=null;
            float best=float.PositiveInfinity;
            foreach(var p in people)
            {
                if(p.mode==Activity.Home) continue;
                float score=Vector2.Distance(p.pos,centre)+(p.mode==Activity.Ski?-3800:p.mode==Activity.Lift?-1600:p.mode==Activity.Queue?-900:0);
                if(score>=best) continue;
                best=score; winner=p;
            }
            return winner;
        }
        // Choose the initial angle once. Passing traffic must never steer the camera.
        float ClearChase()
        {
            if(Following.mode!=Activity.Ski || !Subject(out var target,out float heading)) return 0;
            float blend=Paused?1:(float)pending;
            var rider=world.Position(Game,Following,blend)+Vector3.up;
            float best=0,bestAngle=0;
            foreach(float angle in new[]{0f,16,-16,32,-32,50,-50})
            {
                var eye=target-Quaternion.Euler(followPitch,heading+angle,0)*Vector3.forward*followRange;
                eye.y=Max(eye.y,Game.Terrain.Height(new Vector2(eye.x,eye.z))+1.38f);
                var line=eye-rider;
                var axis=new Vector2(line.x,line.z);
                float gap=1;
                foreach(var p in Game.s.people)
                {
                    if(p==Following || !p.PhysicallyHere || (p.pos-Following.pos).sqrMagnitude>256) continue;
                    var other=world.Position(Game,p,blend);
                    var diff=other-rider;
                    float t=(axis.x*diff.x+axis.y*diff.z)/axis.sqrMagnitude;
                    if(t<=0 || t>=1) continue;
                    var offset=line*t-diff;
                    if(offset.y<-.3f || offset.y>2.1f) continue;
                    gap=Min(gap,(offset.x*offset.x+offset.z*offset.z));
                }
                if(gap==1) return angle;
                if(gap>best) { best=gap; bestAngle=angle; }
            }
            return bestAngle;
        }
        public void Follow(int id=0)
        {
            var winner=Game.Person(id)??NextGuest();
            if(winner==null) { Notify("Guests arrive when the first route opens"); return; }
            watch=Watch.None; Following=winner;
            passenger=Manual=winner.tour?.player==true;
            Rate=1; fastDay=nightRate=0;
            followRange=13; followPitch=18; followYaw=ClearChase();
            snapView=true;
            Open("Follow");
        }
        public bool Driving => Manual && watch==Watch.Crew && Game.AfterHours;
        bool chaseMachine;
        public bool InCab => Driving && !chaseMachine && Game.Job(watchId)?.Visible==true;
        void SwitchMachineCamera()
        {
            chaseMachine=!chaseMachine;
            followYaw=0; followRange=17; followPitch=25;
            snapView=needsHud=true;
        }
        void ControlSkier()
        {
            if(watch==Watch.Crew)
            {
                if(!Game.AfterHours) { Notify("Drive after 17:00"); return; }
                if(Game.Job(watchId)==null) return;
                Manual=!Manual;
                if(Manual)
                {
                    Paused=false; Rate=1; fastDay=nightRate=0;
                    followYaw=0; followRange=17; followPitch=25;
                    chaseMachine=false;
                }
                snapView=needsHud=true;
                return;
            }
            if(Following==null) Follow();
            if(Following==null) return;
            Manual=!Manual;
            if(Manual) { Paused=false; Rate=1; followYaw=0; }
            needsHud=true;
        }
        void Track(Watch mode,int id=0)
        {
            Following=null; Manual=false;
            watch=mode; watchId=id;
            Rate=1; fastDay=nightRate=0;
            followRange=mode==Watch.Band?9:mode==Watch.Balloon?65*CrowdFit.Balloon:mode==Watch.Bus?19:mode==Watch.Fox?9:mode==Watch.Crew?20:16;
            followPitch=mode==Watch.Band?14:mode==Watch.Fox?9:mode==Watch.Crew?19:23;
            followYaw=mode==Watch.Band?180:mode==Watch.Crew?32:mode==Watch.Lift?0:-46;
            snapView=true;
            Open(mode==Watch.Band?"Band":"Follow");
        }
        void WatchIncident(Incident alert)
        {
            if(Game.s.incident!=alert) return;
            Track(Watch.Incident,alert.facility);
            followRange=alert.avalanche?55:36;
            followPitch=alert.avalanche?29:23;
            followYaw=alert.avalanche?-124:34;
        }
        void StationView(int id,bool top=false,bool queue=false)
        {
            if(Game.Chair(id)==null) return;
            Track(queue?Watch.Queue:Watch.Terminal,id);
            summit=top;
            followPitch=queue?42:top?31:25;
            followYaw=queue?-18:top?128:-28;
            followRange=queue?Clamp(36/view.aspect,29,53):Clamp(29/view.aspect,20,36);
        }
        void Unfollow()
        {
            if(Following!=null || watch!=Watch.None)
            {
                range=Max(85,followRange*4);
                pitch=49;
                yaw=view.transform.eulerAngles.y;
                focusHeight=4;
            }
            Following=null; Manual=false; watch=Watch.None;
        }
        // Place the eye inside the wind screens, diagonally across the table.
        // On upgraded terraces an end-on view looks straight into a glazed panel.
        static float TerraceHeading(Building cafe,int seat)
        {
            int side=cafe.SeatSide(seat);
            return cafe.yaw+(side>0?0:180)-(seat<4?18f:-18f)*side;
        }
        bool Subject(out Vector3 target,out float heading)
        {
            target=default; heading=0;
            if(Race!=null || Following!=null)
            {
                float blend=Paused?1:(float)pending;
                Visitor p=Race==null?Following:replay>=0 && Race.GhostAt(replay,true)?Race.ghost:Race.rider;
                if(p.mode==Activity.Home) return false;
                Vector2 dir=AlpineWorld.Direction(p,blend);
                if(p.Skiing && p.Leg.run!=0)
                {
                    var q=Game.Trail(p.Leg.run).path;
                    // Aim down the course. A change of edge or passing a gate
                    // must not rotate the horizon around a controlled skier.
                    var down=(q.Centre(Min(p.Leg.end,p.metres+14))-q.Centre(Max(p.Leg.start,p.metres-6))).normalized;
                    if(down.sqrMagnitude<.01f) down=q.Direction(p.metres);
                    dir=Manual || Race!=null?down:Vector2.Lerp(down,dir,.12f).normalized;
                }
                heading=Yaw(dir);
                float focus=p.mode switch {
                    Activity.Fall=>.61f, Activity.Ski or Activity.Party=>1, Activity.Bus=>1, _=>1.48f
                };
                target=world.Position(Game,p,blend)+Vector3.up*focus;
                if(p.mode==Activity.Waiting || p.mode==Activity.Bus)
                {
                    // Face the front row from the road, clear of the skis carried at the side.
                    heading=Yaw(map.AlongRoad(p.pos.x)*p.trip.dir)+(p.mode==Activity.Waiting?110:145);
                }
                if(Game.Candidate("cafe",p))
                {
                    heading=TerraceHeading(Game.Shop(p.service),p.seat);
                    target=world.Position(Game,p,blend)+Vector3.up*.68f;
                }
                if(p.mode==Activity.Lift && Game.Chair(p.Leg.lift).type is "chair" or "quad") target.y-=.87f;
                if(p.mode==Activity.Ski) target+=Flat(dir)*Lerp(.12f,1.6f,InverseLerp(5,13,followRange));
                return true;
            }
            switch(watch)
            {
                case Watch.Photo: return ResolvePhoto(out target,out heading);
                case Watch.Incident:
                    var e=Game.s.incident;
                    if(e==null || e.facility!=watchId) return false;
                    if(e.avalanche)
                    {
                        var path=Game.Trail(watchId).path;
                        float front=e.Front;
                        target=Game.Terrain.Ground(path.Centre(front),e.phase=="Sliding"?4.6f:2.2f);
                        heading=Yaw(path.Direction(front));
                    }
                    else
                    {
                        var cable=Game.Chair(watchId).cable;
                        target=cable.Terminal(false)+Vector3.up*5.2f;
                        heading=Yaw(cable.Uphill);
                    }
                    return true;
                case Watch.Queue:
                case Watch.Terminal:
                    var station=Game.Chair(watchId);
                    if(station==null) return false;
                    heading=Yaw(station.cable.Uphill);
                    // Face the unloading side so the cutaway also clears the operator's hut.
                    var end=summit?station.top-Right(station.cable.Uphill)*1.62f:station.bottom;
                    target=watch==Watch.Queue?Game.Terrain.Ground(station.cable.Station(station.cable.QueueX,8.35f),1.85f):
                        Game.Terrain.Ground(end,summit?2.16f:2.77f);
                    return true;
                case Watch.Lift:
                    var l=Game.Chair(watchId);
                    if(l==null) return false;
                    if(l.cable.Carpet)
                    {
                        target=l.cable.SurfaceFoot(0,(float)(l.surfaceTravel%l.cable.RideLength))+Vector3.up;
                        heading=Yaw(l.cable.Uphill);
                        return true;
                    }
                    target=l.cable.Carrier((float)l.rope,out var h)-Vector3.up*1.72f;
                    heading=Yaw(h);
                    return true;
                case Watch.Bus:
                    var bus=Game.s.road.Find(b=>b.Bus && b.id==watchId);
                    if(bus==null) return false;
                    float fraction=Paused?1:(float)pending;
                    target=Game.Terrain.Ground(bus.Position(map,fraction),2.02f);
                    heading=Yaw(map.AlongRoad(bus.Pose(fraction))*bus.dir); return true;
                case Watch.Crew:
                    var job=Game.Job(watchId);
                    if(job==null) return false;
                    target=Game.Terrain.Ground(job.pos-job.heading*1.5f,1.55f); heading=Yaw(job.heading); return true;
                case Watch.Patrol:
                    var rescue=Game.s.patrol;
                    if(rescue==null) return false;
                    target=Game.Terrain.Ground(rescue.pos,1.1f); heading=Yaw(rescue.heading); return true;
                case Watch.Balloon:
                    if(Game.Weather.cm>0) return false;
                    target=world.Balloon(Game,watchId,out _)+Vector3.up*(15*CrowdFit.Balloon);
                    return true;
                case Watch.Fox:
                    target=world.Fox(Game,0,out _,out var rotation)+Vector3.up*.83f;
                    heading=rotation.eulerAngles.y;
                    return true;
                case Watch.Band:
                    target=Game.Terrain.Ground(Game.StageCentre,2.1f);
                    heading=Game.StageYaw;
                    return true;
            }
            return false;
        }
        void CameraUpdate(bool snap)
        {
            float dt=Min(Time.unscaledDeltaTime,.1f);
            EaseWheel(dt,snap || snapView);
            world.Subject=null;
            var driver=Driving?Game.Job(watchId):null;
            bool inside=InCab;
            if(world.InsideCab!=(inside?driver:null)) needsHud=snapView=true;
            world.Driver=driver;
            world.InsideCab=inside?driver:null;
            if(inside)
            {
                centre=driver.pos;
                world.Subject=Game.Terrain.Ground(centre,1.55f);
                world.CabCamera(Game,driver,Paused?1:Clamp01((float)pending));
                snapView=false;
                return;
            }
            if(Race?.free==true)
            {
                SkiCamera(snap||snapView);
                snapView=false;
                return;
            }
            bool table=Following!=null && Game.Candidate("cafe",Following);
            if(atTable!=table)
            {
                if(table) { followPitch=18; followYaw=0; followRange=13; }
                snapView=true;
                atTable=table;
            }
            if(drivingTour && Following!=null && Following.tour==null && Following.passPrice==0)
            {
                Manual=passenger=false;
                needsHud=true;
            }
            drivingTour=Following?.tour?.player==true;
            var ride=Passenger?Game.Chair(Following.Leg.lift).cable:null;
            float threshold=ride?.seats==6?ride.DoorRun:4;
            bool cabin=ride!=null && Following.metres>threshold && Following.metres<ride.RideLength-threshold;
            if(aboard!=cabin) { snapView=true; aboard=cabin; }
            var landing=Following?.mode==Activity.Unload?Game.Chair(Following.lastLift):
                Passenger && !cabin && Following.metres>threshold?Game.Chair(Following.Leg.lift):null;
            bool summitView=landing!=null;
            if(atSummit!=summitView) { snapView|=summitView && Passenger; atSummit=summitView; }
            var v=view.transform;
            view.fieldOfView=Title?43:Race!=null?56:Following!=null?51:45;
            if(Title)
            {
                var q=map.routes[7];
                float d=q.span*(.43f+.037f*Sin(menuTime*.08f));
                var spot=q.Rope(d,out _)-Vector3.up*2.15f;
                var dir=Quaternion.Euler(0,24+Sin(menuTime*.078f)*9,0)*Flat(-q.Uphill);
                var cam=spot-dir*30+Vector3.up*6.8f;
                cam.y=Max(cam.y,Game.Terrain.Height(new Vector2(cam.x,cam.z))+7.5f);
                var look=Quaternion.LookRotation(spot-cam)*Quaternion.Euler(2,-11,0);
                v.SetPositionAndRotation(cam,look);
                return;
            }
            snap|=snapView;
            snapView=false;
            if(Race!=null || Following!=null || watch!=Watch.None)
            {
                if(Subject(out var target,out float heading))
                {
                    centre=new Vector2(target.x,target.z);
                    // Keep the roof under the warning light. Other close views
                    // cut away the canopy to show the gates and occupied seats.
                    if(watch!=Watch.Incident || Game.s.incident?.avalanche==true) world.Subject=target;
                    if(cabin)
                    {
                        var lift=Game.Chair(Following.Leg.lift);
                        var cable=lift.cable;
                        var forward=Flat(cable.Uphill);
                        var car=lift.type=="gondola";
                        // Use the interpolated attachment, then move just ahead of the safety bar or cabin glass.
                        var seat=world.Position(Game,Following,Paused?1:(float)pending);
                        // The rear row looks out through the downhill window.
                        float sign=car && Following.seat>=3?-1:1;
                        float nose=car?1.52f*sign-Season.ChairAnchor(6,Following.seat).z:.65f;
                        var eye=seat+forward*nose+Vector3.up*(car?1.33f:1.16f);
                        // Bias the view toward the next span. A short steep
                        // departure and a level arrival need different horizons.
                        float d=Following.metres;
                        float ahead=Clamp(d+sign*26,0,cable.RideLength);
                        float rise=cable.SurfaceLift?(cable.SurfaceFoot(0,ahead).y-cable.SurfaceFoot(0,d).y)/(ahead-d):
                            (cable.Rope(ahead,out _).y-cable.Rope(d,out _).y)/Abs(ahead-d);
                        var gaze=forward*sign+Vector3.up*Clamp(rise*.76f-.14f,-.89f,.89f);
                        view.fieldOfView=67;
                        v.SetPositionAndRotation(eye,Quaternion.LookRotation(gaze));
                        return;
                    }
                    snap|=snapView;
                    snapView=false;
                    float angle=heading+followYaw;
                    float elevation=followPitch;
                    // Ride beside the passenger, below the cable and the station canopy.
                    if(Following?.mode==Activity.Lift || watch==Watch.Lift)
                    {
                        angle+=33;
                        elevation=Clamp(elevation-17,-14,64);
                    }
                    float distance=followRange;
                    if(watch==Watch.Incident && Game.s.incident is Incident alert && alert.avalanche)
                    {
                        // Start by the signs, then pull back as the plume gathers.
                        float spread=alert.phase=="Sliding"?SmoothStep(0,1,(Incident.SlideTicks-alert.ticks)*Season.Dt/2):
                            alert.phase=="Buried"?1:0;
                        distance*=1+.34f*spread;
                    }
                    if(summitView)
                    {
                        // Stand beyond the island facing the arriving guest.
                        // A rear view passes through the central drive column.
                        var c=landing.cable;
                        var exit=Local(c.top,c.Uphill,2.1f,7.85f);
                        angle=Yaw(centre-exit)+followYaw;
                        elevation=Clamp(followPitch-6,-10,62);
                        distance=Max(3.2f,followRange*8.15f/13);
                    }
                    if(Following?.mode==Activity.Waiting) elevation+=6;
                    if(Following?.mode==Activity.Bus) distance*=1.46f;
                    if(Following!=null && Following.plaza!=0 &&
                        (Following.mode==Activity.Visit || Following.mode==Activity.Rejoin))
                    {
                        // Keep the eye between the skier and the terrace blinds.
                        // Before putting skis on, watch from the plaza side.
                        if(!Following.onSnow && Game.Shop(Following.plaza) is Building plaza)
                            angle=Yaw(Following.pos-plaza.pos)+followYaw;
                        distance=Max(3.2f,followRange*(5.6f/13));
                        // Stay below the bunting as the skier crosses the
                        // restaurant arch, then rise to show the way out.
                        float lift=Following.onSnow?14:-7;
                        if(Following.onSnow && Game.Shop(Following.plaza) is Building square)
                        {
                            float end=Vector2.Dot(Following.pos-square.pos,square.Forward);
                            lift=Lerp(-9,14,SmoothStep(0,1,(end+1.5f)/4));
                        }
                        elevation=Clamp(elevation+lift,-10,75);
                    }
                    if(Following!=null && Game.Candidate("cafe",Following))
                    {
                        distance=Clamp(followRange*(1.69f/13),1.27f,2.1f);
                        elevation=Clamp(elevation-8,-15,75);
                    }
                    // On the first turns the long chase arm would run through
                    // the drive wheel. Follow just under the beam and ease back
                    // to the chosen distance as the skier clears the platform.
                    var departure=Following?.mode==Activity.Ski?Game.Chair(Following.lastLift):null;
                    if(departure?.cable.SurfaceLift==true) departure=null;
                    if(departure!=null)
                    {
                        float away=Vector2.Distance(Following.pos,departure.top);
                        float release=SmoothStep(0,1,(away-10)/13);
                        distance=Lerp(Min(distance,8.5f),distance,release);
                    }
                    var aim=Quaternion.Euler(elevation,angle,0);
                    Vector3 dest=target-aim*Vector3.forward*distance;
                    float clearance=watch==Watch.Fox?.64f:1.38f;
                    dest.y=Max(dest.y,Game.Terrain.Height(new Vector2(dest.x,dest.z))+clearance);
                    Vector3 origin=Vector3.Lerp(v.position,dest,snap?1:1-Exp(-dt*(Race!=null?12:7)));
                    if(departure!=null)
                    {
                        var local=origin-departure.cable.Terminal(true);
                        float radius=Sqrt(local.x*local.x+local.z*local.z);
                        if(radius<10)
                        {
                            float ceiling=4.05f+.48f*Max(0,radius-4.8f);
                            origin.y-=Max(0,local.y-ceiling)*SmoothStep(0,1,(10-radius)/3);
                        }
                    }
                    origin.y=Max(origin.y,Game.Terrain.Height(new Vector2(origin.x,origin.z))+clearance);
                    var gazeAt=target-origin;
                    if(Race!=null || Manual && Following?.mode==Activity.Ski)
                    {
                        // Follow the hips with a small lateral delay. Looking
                        // directly from that lagging position reintroduces yaw.
                        var side=aim*Vector3.right;
                        gazeAt-=side*Vector3.Dot(gazeAt,side);
                    }
                    var look=Quaternion.LookRotation(gazeAt);
                    v.SetPositionAndRotation(origin,Quaternion.Slerp(v.rotation,look,snap?1:1-Exp(-dt*13)));
                    return;
                }
                bool incident=watch==Watch.Incident;
                Unfollow();
                Open(null);
                if(!incident) Notify("Back to the valley");
            }
            var rotation=Quaternion.Euler(pitch,yaw,0);
            // Opening a panel never changes the map projection or the point under the cursor.
            var focus=Game.Terrain.Ground(centre,focusHeight);
            Vector3 position=focus-rotation*Vector3.forward*range;
            position.y=Max(position.y,Game.Terrain.Height(new Vector2(position.x,position.z))+3);
            var facing=Quaternion.LookRotation(focus-position);
            if(bank!=0) facing*=Quaternion.AngleAxis(bank,Vector3.forward);
            v.SetPositionAndRotation(position,facing);
        }

        public bool Raycast(Vector2 pixel,out Vector2 point)
        {
            var ray=view.ScreenPointToRay(pixel);
            float previous=0;
            point=default;
            for(float distance=.5f;distance<3750;distance+=Clamp(distance*.012f,1,7))
            {
                var a=ray.GetPoint(distance);
                if(a.y<=Game.Terrain.Height(new Vector2(a.x,a.z)))
                {
                    float lo=previous,hi=distance;
                    for(int i=0;i<13;i++)
                    {
                        float mid=.5f*(lo+hi);
                        var b=ray.GetPoint(mid);
                        if(b.y<Game.Terrain.Height(new Vector2(b.x,b.z))) hi=mid; else lo=mid;
                    }
                    var land=ray.GetPoint(hi);
                    point=new Vector2(land.x,land.z);
                    return Abs(point.x)<=map.halfX && Abs(point.y)<=map.halfZ;
                }
                previous=distance;
            }
            return false;
        }
    }
}
