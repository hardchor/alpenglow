using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Match the older fixed poses to the 1.77 m adult and 1.26 m junior.
    // Factors apply after the importer fits headwear, before age variation.
    public static class CrowdFit
    {
        public const float Rider=.76f, Dancer=.86f, Boot=.148f, Regular=.94f, Musician=.96f;
        // These passengers are part of the vehicle mesh. Keep their hands
        // on the basket rim and the patrol rider on the saddle.
        public const float Patrol=.70f, Balloon=.82f;
        public static float Walker(bool child) => child?.685f:.735f;
        // The seated mesh pivots at the hip. The parked kit extends 60 cm
        // below it, but the distance to the deck is independent of age.
        public static float LunchDrop(float size) => Terraces.Bench/size-.60f;

        public static Matrix4x4 Regulars(Valley map,Chalet house)
        {
            // Move with the barrel and deck without inheriting building size.
            var facing=Quaternion.Euler(0,house.yaw,0);
            var stand=map.Ground(house.at)+facing*new Vector3(2.2f,.3405f,7.91f)*house.scale;
            return Matrix4x4.TRS(stand,facing,Vector3.one);
        }

        // Spectators carry flags of different heights. Use the boot and
        // hat measurements, never the top of the flag or the raised hands.
        public static (float scale,float sole) Spectator(int style) => style switch
        {
            1 or 4 => (.915f,.132f),
            2 => (.73f,.270f),
            3 => (.915f,.201f),
            5 => (.73f,.208f),
            _ => (.915f,.129f)
        };
    }

    internal sealed partial class AlpineWorld
    {
        readonly MotionLibrary motion=Resources.Load<MotionLibrary>("MotionLibrary");
        readonly List<RiderAnimator> actors=new();
        readonly List<(float distance,Visitor person,Vector3 position)> riders=new();
        readonly Dictionary<Visitor,RiderAnimator> active=new();
        readonly HashSet<Visitor> selected=new();
        const int ActorLimit=24;
        float projection;
        Visitor hero;
        Vector3 subjectCentre;
        public int Animated => active.Count;
        public RiderAnimator Rider(Visitor p)=>active.GetValueOrDefault(p);
#if UNITY_EDITOR
        public bool RigsEnabled=true;
#endif

        // The reservation profile survives check-out, a change of skill and a save/load.
        static int Fit(Visitor p)
        {
            if(p.Instructor) return 0;
            int roll=(int)((uint)(p.profile>0?p.profile:p.id)*2654435761u >> 28);
            return roll switch { <2=>1, <5=>2, <7=>3, _=>0 };
        }
        static readonly string[] riderIds={"AlpineSkier","AlpineSkierJunior","AlpineSkierTeen","AlpineSkierSenior",
            "AlpineSnowboarder","AlpineSnowboarderJunior","AlpineSnowboarderTeen","AlpineSnowboarderSenior"};
        static readonly int[] riderColours={0xed4126,0xffaf21,0x315cc8,0x8f2340,0x008b84,0xc84170,0x8355bb,0x225881};
        static int Outfit(Visitor p)=>Fit(p)+(p.board?4:0);
        MotionLibrary dayRiders;
        string RiderName(Visitor p)=>Day?.RiderFor(p)?.Name??riderIds[Outfit(p)];
        int Jacket(Visitor p)=>Day?.RiderFor(p)?.slot switch
        {
            0=>0x1C2431, 1=>0x79824A, 2=>0xE82726, _=>riderColours[Outfit(p)]
        };
        internal static float GuestScale(Visitor p)=>Fit(p) switch {1=>.72f,2=>.925f,3=>.96f,_=>1};

        bool Collect(Season g,Visitor p,Vector3 at)
        {
#if UNITY_EDITOR
            if(!RigsEnabled) return false;
#endif
            if(p.mode==Activity.Break || !(p.onSnow || RiderAnimator.OnFoot(g,p) || p.mode is Activity.Ski or Activity.Lift or
                Activity.Fall or Activity.Party or Activity.Stranded or Activity.Unload)) return false;
            float sq=(at-eye).sqrMagnitude;
            if(PartnerCamera!=null) sq=Min(sq,(at-PartnerCamera.transform.position).sqrMagnitude);
            float reach=Min(66,projection*51)*(active.ContainsKey(p)?1.1f:1);
            if(sq>reach*reach) return false;
            if(hero!=null && p!=hero && Sightlines.Foreground(eye,subjectCentre,at)<.4f)
            {
                if(p.Parked) ParkGear(g,p);
                return true;
            }
            riders.Add((p==hero?-1:sq,p,at));
            return true;
        }

        void DrawRiders(Season g,float blend,float clock)
        {
            if(riders.Count>ActorLimit)
                riders.Sort((a,b)=>a.distance.CompareTo(b.distance));
            selected.Clear();
            for(int i=0;i<Min(riders.Count,ActorLimit);i++) selected.Add(riders[i].person);
            foreach(var actor in actors)
                if(actor.Owner!=null && (!selected.Contains(actor.Owner) || actor.Id!=RiderName(actor.Owner)))
                {
                    active.Remove(actor.Owner);
                    actor.Release();
                }
            for(int i=0;i<riders.Count;i++)
            {
                var (_,p,point)=riders[i];
                if(i>=ActorLimit)
                {
                    Person(g,p,blend,distant:true);
                    continue;
                }
                if(!active.TryGetValue(p,out var actor))
                {
                    var id=RiderName(p);
                    foreach(var spare in actors)
                        if(spare.Owner==null && spare.Id==id) { actor=spare; break; }
                    if(actor==null)
                    {
                        var kits=Day?.RiderFor(p)==null?motion:(dayRiders??=Resources.Load<MotionLibrary>("DayRiders"));
                        actor=new RiderAnimator(kits.Find(id),root,p.board);
                        actors.Add(actor);
                    }
                    active.Add(p,actor);
                }
                var jump=Jump.Pose(p,blend);
                if(p.mode==Activity.Ski && (p.speed>3 || p.plume>.01f) && !jump.flying) Spray(p,point,jump.landing);
                var pos=Pos(p,blend);
                var dir=Direction(p,blend);
                var chair=p.mode==Activity.Lift?g.Chair(p.Leg.lift):null;
                bool walking=RiderAnimator.OnFoot(g,p);
                if(walking && p.onSnow && Abs(map.Offset(pos))>8.5f)
                    point.y+=Snowpack.Skin+g.snow.RiseAt(pos);
                bool surface=chair?.cable.SurfaceLift==true;
                bool snow=(chair==null || surface && !chair.cable.Carpet) && !walking && p.mode!=Activity.Crossing &&
                    (p.Skiing || Abs(map.Offset(pos))>8.5f);
                var plaza=p.plaza>0?g.Shop(p.plaza):null;
                var rotation=snow?SkiContact.Plane(g.snow,pos,dir,p.board?.25f:.31f,plaza):Slope(pos,dir);
                if(walking && p.mode==Activity.Crossing) rotation=Face(dir);
                if(p.mode==Activity.Ski)
                    rotation=jump.flying?FlightPitch(dir,p.speed,jump):SkiContact.Balance(rotation,p.bank,p.Wedge);
                float distance=chair==null?0:Travel(p,chair,blend);
                if(surface && chair.cable.Carpet)
                    rotation=Quaternion.LookRotation(chair.cable.Terminal(true)-chair.cable.Terminal(false));
                else if(chair!=null && !surface) rotation=Wind.Tilt(chair,p.seatCode)*Face(chair.cable.Uphill);
                // Keep the soles on the tread until clear of the terminal.
                if(chair==null && (p.mode==Activity.Unload || p.mode==Activity.Queue && p.loading))
                {
                    bool unloading=p.mode==Activity.Unload;
                    var cable=g.Chair(unloading?p.lastLift:p.Leg.lift)?.cable;
                    if(cable!=null && !cable.SurfaceLift)
                    {
                        float gap=Vector2.Distance(pos,unloading?p.platform:cable.Pickup(Max(0,p.lane)));
                        float platform=SmoothStep(0,1,(3.8f-gap)/2.8f);
                        if(platform>0)
                        {
                            if(unloading && !walking) point+=Valley.Flat(cable.Uphill)*(.68f*SmoothStep(0,1,1-gap/3));
                            point.y=Lerp(point.y,cable.Terminal(unloading).y+(unloading?.2665f:.223f),platform);
                            rotation=Quaternion.Slerp(rotation,Face(dir),platform);
                            snow=false;
                        }
                    }
                }
                float height=ModelDetail.Project(1.86f,projection,point,eye,camera.transform.forward);
                if(p.technique!=null)
                {
                    height=Max(height,.32f);
                    if(jump.flying)
                    {
                        float spin=LerpAngle(p.technique.lastSpin,p.technique.spin,blend);
                        rotation=Quaternion.AngleAxis(spin,Vector3.up)*rotation;
                    }
                }
                actor.Helmet(Helmet && (Day==null?p.technique!=null:p==helmetSubject),p.Dancing);
                actor.Show(g,p,blend,clock,floorBeat,point,rotation,height,chair,distance,plaza,snow,jump,Dance(p),
                    surface && !chair.cable.Carpet?Wind.TowSize(chair,p.seatCode):0);
                if(walking && height>.055f)
                {
                    float ageScale=GuestScale(p);
                    bool crossing=p.mode==Activity.Crossing;
                    BootShadow(actor.LeftSole,actor.Root,ageScale,crossing);
                    BootShadow(actor.RightSole,actor.Root,ageScale,crossing);
                }
#if UNITY_EDITOR
                models.Report?.Invoke(actor.Id,actor.Level);
#endif
            }
            riders.Clear();
        }
        static Quaternion FlightPitch(Vector2 dir,float speed,Jump jump)
            => Quaternion.LookRotation(Valley.Flat(dir)*Max(1,speed)+Vector3.up*jump.vertical,Vector3.up);
    }
}
