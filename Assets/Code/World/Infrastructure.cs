using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using static Alpenglow.Geometry;
using static Alpenglow.ModelBank;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        readonly List<(Vector2 point,float range)> lamps=new();
        readonly List<Placement> towers=new();
        readonly List<(Lift lift,Placement piece,float extension,float grade)> drives=new();
        readonly List<Building> cannons=new();
        readonly List<(Lift lift,GameObject green,GameObject red)> readers=new();
        readonly List<Placement> planned=new();
        readonly Dictionary<int,(Model model,ModelDetail[] cabins)> carriers=new();
        int revision=-1;
        Season scene;
        public static string ModelFor(Building b)
        {
            string product=b.type switch {
                "cafe"=>"Cafe","bar"=>"ApresBar","restaurant"=>"Restaurant","rental"=>"Rental",
                "school"=>"SkiSchool","bench"=>"SunTerrace","lodge"=>"Hotel",_=>null
            };
            if(product!=null) return (b.plaza>0?"Plaza":"")+product+"_V"+b.level;
            return b.type switch {
                "gate"=>"TicketHall","plaza"=>"MountainPlaza","cannon"=>"SnowCannon","pine"=>"PlantedSpruce",
                "flag"=>"Banner",_=>throw new System.ArgumentException(b.type)
            };
        }
        void Infrastructure(Season g)
        {
            if(g==scene && g.Revision==revision) return;
            scene=g; revision=g.Revision;
            Clear(works);
            models.ClearFittings();
            SetGround(g.Terrain);
            facilities.Clear(); drives.Clear(); towers.Clear(); lamps.Clear(); cannons.Clear(); carriers.Clear(); readers.Clear();
            ClearTrees(g);
            RebuildSightlines(g);
            ChooseDen(g);
            Surface(g);
            var fixedArt=new Geometry();
            VillageDays(g,fixedArt);
            for(int i=0;i<4;i++)
            {
                var t=map.towns[i];
                if(g.s.bridges[i]!=0) At(facilities,"PedestrianBridge",map.Beside(t.x+43,0),180,1,.08f);
                lamps.Add((map.Shelter(i,1),10));
                lamps.Add((map.Shelter(i,-1),10));
            }
            foreach(var b in g.s.buildings)
            {
                if(b.type=="cannon") { cannons.Add(b); continue; }
                float yaw=b.yaw;
                if(b.type=="plaza")
                {
                    Paving(fixedArt,b.pos);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var place=Terraces.PublicBench(b,side,out var radial);
                        Place(facilities,"PlazaBench",map.Ground(place,.14f),Slope(place,radial));
                    }
                    for(int i=0;i<3;i++)
                    {
                        Vector2 lot=b.Lot(i);
                        var tenant=g.Tenant(b.id,i);
                        if(tenant==null) At(facilities,"PlotMarkers",lot,Yaw(b.pos-lot));
                        var towards=(lot-b.pos).normalized;
                        float stop=tenant!=null?tenant.spec.size*.72f+.96f:4.7f;
                        Sidewalk(fixedArt,b.pos+towards*8.28f,lot-towards*stop,2.62f,false);
                    }
                    var trail=g.Trail(b.run);
                    foreach(float d in new[]{b.along-6,b.along+17})
                    {
                        var goal=trail.path.Point(d,b.side*trail.width*.29f);
                        var toward=(goal-b.pos).normalized;
                        Sidewalk(fixedArt,b.pos+toward*8.28f,Vector2.Lerp(goal,b.pos,.17f),3.7f,true);
                    }
                }
                Place(facilities,ModelFor(b),Flat(b.pos)+Vector3.up*Terraces.Base(map,b),Quaternion.Euler(0,yaw,0));
                if(b.spec.Service || b.type=="gate" || b.type=="plaza") lamps.Add((b.Local(0,b.spec.size),14));
                if(b.closed) At(facilities,"Closure",b.Local(0,b.spec.size),yaw);
            }
            foreach(var l in g.s.lifts)
            {
                var cable=l.cable;
                float yaw=Yaw(cable.Uphill);
                Quaternion rotation=Quaternion.Euler(0,yaw,0);
                if(cable.SurfaceLift)
                {
                    SurfaceStation(l,fixedArt,rotation);
                    continue;
                }
                carriers.Add(l.id,(models.Get(l.Model+"Carrier"),new ModelDetail[cable.count]));
                for(int i=0;i<2;i++)
                {
                    var p=i==0?l.bottom:l.top;
                    string model=l.Model+(i==0?"Base_V":"Summit_V")+l.level;
                    drives.Add((l,new Placement(models.Get(model),cable.Terminal(i==1),rotation,Vector3.one),0,0));
                    for(int side=-1;side<=1;side+=2)
                    {
                        var pin=Local(p,cable.Uphill,side*3.98f,i==0?-4.18f:4.18f);
                        if(map.Height(pin)<map.Height(p)-.15f)
                            fixedArt.Bar(map.Ground(pin,-.18f),Flat(pin)+Vector3.up*map.Height(p),.41f,0x293d54);
                    }
                    var hut=cable.Hut(i==1);
                    At(facilities,"OperatorHut",hut,yaw);
                    lamps.Add((p,16));
                }
                At(facilities,l.Model+"Queue",l.bottom,yaw);
                var green=new Geometry(); var red=new Geometry();
                for(int i=0;i<=cable.Lanes;i++)
                {
                    var r=cable.Station((i-cable.Lanes*.5f)*1.84f,5.18f);
                    var centre=map.Ground(r,1.27f);
                    var size=new Vector3(.20f,.2f,.032f);
                    green.Box(centre,size,0x32ff94,rotation);
                    red.Box(centre,size,0xff5d3b,rotation);
                    red.Box(centre-rotation*Vector3.forward*.02f,new Vector3(.135f,.035f,.012f),0x192737,rotation);
                }
                Add(green,"Boarding",works);
                Add(red,"Please wait",works);
                readers.Add((l,works[^2],works[^1]));
                if(!l.Open) At(facilities,"Closure",cable.Station(0,16.9f),yaw+180);
                for(int i=1;i<cable.masts.Length-1;i++)
                {
                    var basePoint=map.Ground(cable.Mast(i));
                    float grade=cable.SheaveGrade(i);
                    float extra=cable.masts[i]-basePoint.y-10.26f-Route.AxleOffset(grade);
                    drives.Add((l,new Placement(models.Get("Pylon"),basePoint,rotation,Vector3.one),extra,grade));
                }
                Cable(fixedArt,cable);
            }
            edges=new PisteEdges(g);
            foreach(var r in g.s.runs)
            {
                var q=r.path;
                string prefix="Piste"+(r.Grade==0?"Easy":r.Grade==1?"Sport":"Steep");
                for(float d=8;d<q.distance-6;d+=12)
                {
                    var dir=q.Direction(d);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var p=q.Point(d,sign*r.width*.5f);
                        if(!edges.Clear(p,r)) continue;
                        string id=prefix+(((int)d/12)%3==0?"Disc":"Pole");
                        At(facilities,id,p,Yaw(-dir)-sign*12);
                    }
                }
                if(!r.Open && (!r.blocked || g.s.incident?.facility!=r.id))
                    At(facilities,"Closure",q.Centre(8),Yaw(-q.Direction(8)));
                if(r.park)
                {
                    for(float d=64;d<=q.distance-30;d+=72)
                        for(int side=-1;side<=1;side+=2)
                        {
                            var flag=q.Point(d,side*(r.width*.5f+.6f));
                            if(edges.Clear(flag,r)) At(facilities,"Banner",flag,Yaw(-q.Direction(d)));
                        }
                }
                if(r.id==g.s.show.run)
                    foreach(var (pole,target) in edges.Floodlights(r))
                    {
                        At(facilities,"Floodlight",pole,PisteEdges.LampYaw(pole,target));
                        lamps.Add((target,-28));
                    }
            }
            Stage(g,fixedArt);
            Add(fixedArt,"Haul ropes and paths",works,null,true);
        }

        // Clip paving at the same grid lines and diagonals as Valley.Height. This keeps
        // footpaths visible over a crest without lifting the whole walk above the snow.
        void GroundFace(Geometry m,List<Vector2> corners,int color,float up,int axis=0)
        {
            for(;axis<3;axis++)
            {
                float Project(Vector2 p) => axis==0?p.x+map.halfX:axis==1?p.y-map.halfZ:p.x+p.y+map.halfX-map.halfZ;
                float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                foreach(var p in corners) {float v=Project(p);lo=Min(lo,v);hi=Max(hi,v);}
                float cut=(Floor((lo+.001f)/map.cell)+1)*map.cell;
                if(cut>=hi-.001f) continue;
                var left=new List<Vector2>(); var right=new List<Vector2>();
                var last=corners[^1]; float a=Project(last)-cut;
                foreach(var p in corners)
                {
                    float b=Project(p)-cut;
                    if(a*b<0)
                    {
                        var hit=Vector2.Lerp(last,p,a/(a-b));
                        left.Add(hit); right.Add(hit);
                    }
                    if(b<=0) left.Add(p);
                    if(b>=0) right.Add(p);
                    last=p;a=b;
                }
                GroundFace(m,left,color,up,axis+1);
                GroundFace(m,right,color,up,axis);
                return;
            }
            if(corners.Count<3) return;
            int first=m.Add(map.Ground(corners[0],up),color);
            for(int i=1;i<corners.Count;i++)
            {
                m.Add(map.Ground(corners[i],up),color);
                if(i>1) m.Face(first,first+i-1,first+i);
            }
        }
        void Paving(Geometry m,Vector2 centre)
        {
            for(int i=0;i<64;i++)
                GroundFace(m,new List<Vector2>{centre,centre+Forward(i*360f/64)*9.11f,centre+Forward((i+1)*360f/64)*9.11f},
                    0x30475d,.077f);
        }
        void Sidewalk(Geometry m,Vector2 from,Vector2 to,float width,bool snow)
        {
            var side=Right((to-from).normalized);
            int n=CeilToInt(Vector2.Distance(from,to)/1.14f);
            for(int i=0;i<n;i++)
            {
                var a=Vector2.Lerp(from,to,(float)i/n); var b=Vector2.Lerp(from,to,(float)(i+1)/n);
                void Strip(float l,float r,int color)=>GroundFace(m,new List<Vector2>{a+side*l,b+side*l,b+side*r,a+side*r},color,snow?.06f:.095f);
                float edge=width*.5f;
                Strip(-edge,edge,snow?0xf9fcff:i%2==0?0xb8764a:0xa66940);
                Strip(-edge-.17f,-edge,snow?0xb7d2e3:0x30475d);
                Strip(edge,edge+.17f,snow?0xb7d2e3:0x30475d);
            }
        }
        void Cable(Geometry m,Route q)
        {
            // Break the line exactly at the station guides and every sheave.
            // A uniform step could put the visible rope below the grip at a crest.
            for(int side=0;side<2;side++)
            {
                float start=side*q.length*.5f-(q.SurfaceLift?Route.LoadOffset+Route.TowLead:0);
                int previous=-1;
                void Join(float d)
                {
                    var p=q.Rope(start+d,out _);
                    var tangent=(q.Rope(start+d+.04f,out _)-q.Rope(start+d-.04f,out _)).normalized;
                    var right=Vector3.Cross(Vector3.up,tangent).normalized;
                    var up=Vector3.Cross(tangent,right);
                    int ring=m.Count;
                    const int sides=8;
                    for(int j=0;j<sides;j++)
                    {
                        float angle=j*(2*PI/sides);
                        m.Add(p+(q.SurfaceLift?.02f:.037f)*(right*Cos(angle)+up*Sin(angle)),0x394550);
                        if(previous<0) continue;
                        int k=(j+1)%sides;
                        m.Face(previous+j,previous+k,ring+j);
                        m.Face(previous+k,ring+k,ring+j);
                    }
                    previous=ring;
                }
                Join(0);
                if(q.SurfaceLift)
                {
                    for(int i=1;i<q.masts.Length;i++)
                    {
                        Join((i-1)*q.Bay+.72f);
                        Join(i*q.Bay-.72f);
                    }
                    Join(q.span);
                    for(int i=1;i<=32;i++) Join(q.span+q.turn*i/32);
                    continue;
                }
                Join(q.Guide);
                int n=q.masts.Length-1;
                for(int i=0;i<n;i++)
                {
                    float a=i==0?q.Guide:i*q.Bay;
                    float b=i==n-1?q.span-q.Guide:(i+1)*q.Bay;
                    if(i>0) for(int j=1;j<=8;j++) Join(a+j*.425f);
                    float left=i==0?a:a+3.4f,right=i==n-1?b:b-3.4f;
                    int steps=CeilToInt((right-left)/2);
                    for(int j=1;j<=steps;j++) Join(Lerp(left,right,(float)j/steps));
                    if(i<n-1) for(int j=7;j>=0;j--) Join(b-j*.425f);
                }
                Join(q.span);
                for(int i=1;i<=32;i++) Join(q.span+q.turn*i/32);
            }
        }
        // A whole carrier pitch advances a whole number of spokes, including at a loop wrap.
        static float WheelAngle(float distance,float spacing,float radius,int spokes)
            => 360*distance*Round(spacing*spokes/(2*PI*radius))/(spacing*spokes);

        public readonly LiftWind Wind=new();

        void MovingInfrastructure(Season g,float blend,SkiLiftRide ride)
        {
            foreach(var (station,green,red) in readers)
            {
                bool on=g.Boarding(station);
                if(green.activeSelf!=on) green.SetActive(on);
                if(red.activeSelf==on) red.SetActive(!on);
            }
            foreach(var (lift,piece,extension,grade) in drives)
            {
                var moving=Day?.RideFor(lift)??ride;
                float d=lift==moving?.lift?moving.passenger.metres:(float)lift.rope;
                bool pylon=piece.model.id=="Pylon";
                float wheels=WheelAngle(d,lift.cable.spacing,pylon?.143f:lift.cable.radius,pylon?6:10);
                models.Put(piece.model,piece.pose,piece.scale,new ModelBank.Motion(wheels,extension:extension,grade:grade),detail:piece.detail);
            }
            foreach(var l in g.s.lifts)
            {
                var q=l.cable;
                if(Day!=null) ride=Day.RideFor(l);
                if(q.SurfaceLift) { SurfaceMachinery(l,blend,ride); continue; }
                var (model,cabins)=carriers[l.id];
                for(int i=0;i<q.count;i++)
                {
                    float d=LiftWind.Distance(l,i,blend,ride);
                    var pos=q.Rope(d,out var dir);
                    float progress=Repeat(d,q.length*.5f);
                    float lower=Min(d,q.length-d),upper=Abs(d-q.span),near=Min(lower,upper);
                    bool car=l.type=="gondola";
                    float opened=car?(l.spinning?SmoothStep(0,1,(7-near)/4):0):SmoothStep(0,1,(10-near)/6);
                    int platform=car?1:0;
                    float swing=-1.662f*Pow(Sin(PI*Clamp01((progress-q.span)/q.turn)),2);
                    float drop=q.HangerDrop(d);
                    float visible=car?models.CabinVisibility(l.id,i,pos-Vector3.up*drop):1;
                    // Tilt the complete assembly about the rope, including the distant mesh.
                    models.Put(model,Matrix4x4.TRS(pos,Wind.Tilt(l,i)*Face(dir),Vector3.one),1,
                        new ModelBank.Motion(open:opened,rock:swing,platform:platform,extension:drop),
                        detail:cabins[i]??=new ModelDetail(),visibility:visible);
                }
            }
            foreach(var b in cannons)
            {
                bool on=g.Spraying(b);
                var pose=Quaternion.Euler(0,b.yaw+(on?Sin(g.Seconds*.6f)*22:0),0);
                models.Put("SnowCannon",map.Ground(b.pos),pose,1,new ModelBank.Motion(wheels:on?g.Seconds*740:0),owner:b);
                if(on) Fan(b.pos,pose,g.Seconds);
            }
            foreach(var j in g.s.jobs)
            {
                if(!j.Visible) continue;
                var pose=MachinePose(g,j,blend);
                // No LOD crossfade to a one-piece exterior inside the windscreen.
                models.Put("AG660",pose.position,pose.rotation,1,new ModelBank.Motion(clock:g.Seconds,lift:j.Lift,job:j),
                    owner:models.InsideCab==j?null:j);
                if(j==Driver && j.Working) PassMarkers(g,j);
                if(j.Tilling) Wake(j.Comb,j.heading,g.Seconds);
            }
            var emergency=g.s.patrol;
            if(emergency!=null)
                models.Put(emergency.phase==2?"PatrolEvacuation":"PatrolSled",map.Ground(emergency.pos,.07f),
                    Slope(emergency.pos,emergency.heading),CrowdFit.Patrol,new ModelBank.Motion(clock:g.Seconds,rock:0),owner:emergency);
            IncidentArt(g);
        }

    }
}
