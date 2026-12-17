using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using static Alpenglow.Geometry;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        public Vector3? Subject {get;set;}
        public int Blending => models.Blending;
        public int VisibleModels => models.Count;
#if UNITY_EDITOR
        public void ReportModels(System.Action<string,int> report) => models.Report=report;
#endif
        public int DrawCalls => models.Draws;
        public float Beat {get;set;}
        Slalom match;
        int markedGate;
        readonly List<(ModelBank.Model model,RaceFrame frame,ModelDetail detail)> courseFrames=new();

        readonly ModelDetail[,] gearLevels=new ModelDetail[3,10];

        void ParkGear(Season g,Visitor p)
        {
            if(p.party<0 || p.party>=g.clubs.Length || p.seat<0 || p.seat>=10) return;
            var model=models.Get(p.board?"ParkedSnowboard":"ParkedSkis");
            var rotation=Quaternion.Euler(0,g.clubs[p.party].yaw,0);
            float scale=GuestScale(p);
            models.Put(model,Matrix4x4.TRS(g.Rack(p.party,p.seat),rotation,Vector3.one*scale),scale,
                detail:gearLevels[p.party,p.seat]??=new ModelDetail());
        }

        void Stage(Season g,Geometry art)
        {
            var centre=map.Ground(g.StageCentre);
            var rot=Quaternion.Euler(0,g.StageYaw,0);
            void Item(string id,float x,float y,float z,float scale=1)
                => Place(facilities,id,centre+rot*new Vector3(x,y,z),rot,scale);
            Item("BandStage",0,0,0);
            Item("StageLights",0,4.14f,-1.1f);
            Item("NorwegianFlag",1.24f,4.16f,-1.09f);
            Item("SwedishFlag",-1.19f,4.16f,-1.09f);
            for(int i=0;i<g.clubs.Length;i++)
            {
                var house=g.clubs[i];
                var door=Local(house.at,Forward(house.yaw),0,house.scale*7.8f);
                At(facilities,"PartyGarland",door,house.yaw,house.scale,3.8f);
                // The high-detail deck boards end 0.3405 m above the chalet
                // origin. Keep the centre steps open. FBX reverses local X.
                var facing=Quaternion.Euler(0,house.yaw,0);
                var deck=Matrix4x4.TRS(map.Ground(house.at),facing,Vector3.one*house.scale);
                for(int row=0;row<2;row++)
                {
                    float x=row==0?3.96f:-3.96f;
                    Vector3 OnDeck(float dx,float y) => deck.MultiplyPoint3x4(new Vector3(x+dx,.3405f+y,8.194f));
                    for(int side=-1;side<=1;side+=2)
                        art.Box(OnDeck(side*1.04f,.47f),new Vector3(.14f,.94f,.18f)*house.scale,0x522f22,facing);
                    art.Box(OnDeck(0,.99f),new Vector3(2.28f,.16f,.148f)*house.scale,0x975731,facing);
                    art.Box(OnDeck(0,1.083f),new Vector3(2.32f,.048f,.17f)*house.scale,0xf5fbff,facing);
                }
            }
        }
        void Band(Season g)
        {
            var centre=map.Ground(g.StageCentre);
            if(g.s.tick>=Season.LastDance) return;
            var rot=Quaternion.Euler(0,g.StageYaw,0);
            int bar=0;
            foreach(var house in g.clubs)
            {
                bar++;
                float toast=Season.Toast(g.Seconds);
                var stance=new ModelBank.Motion(pose:new Vector4(1-toast,toast,0,0));
                models.Put(models.Get("Regulars"+bar),CrowdFit.Regulars(map,house),CrowdFit.Regular,stance);
            }
            if(!models.Visible(centre,7)) return;
            float beat=Beat*PI*2;
            float pulse=Sin(beat),sway=Sin(beat*.25f);
            void Member(string id,float x,float y,float z,float twist,Vector4 pose)
                => models.Put(id,centre+rot*new Vector3(x,y,z),rot*Quaternion.Euler(0,twist,0),CrowdFit.Musician,
                    new ModelBank.Motion(pose:pose));
            Member("Singer",1.54f,.80f,.83f,6*sway,new Vector4(.48f+.51f*sway,pulse,0,Sin(beat-.8f)));
            Member("Drummer",0,.81f,-.64f,1.8f*sway,new Vector4(.29f+.59f*Cos(beat),.29f-.64f*Cos(beat),0,pulse));
            Member("Guitarist",-1.48f,.80f,.65f,7*Sin(beat*.5f),new Vector4(Sin(beat*2),sway,0,Sin(beat-.45f)));
        }

        public void Preview(Route q,bool cable,bool piste,bool valid,IList<Vector2> pins=null,Building site=null)
        {
            Clear(preview);
            planned.Clear();
            if(q==null && pins==null && site==null) return;
            const int red=0xff412a;
            int color=valid?0xf5911b:red;
            var mesh=new Geometry();
            void Stick(Vector2 p,float m,int tint)
            {
                var floor=map.Ground(p,.08f);
                mesh.Bar(floor,floor+Vector3.up*m,.42f,tint);
                mesh.Box(floor+Vector3.up*m,new Vector3(1.7f,.46f,1.7f),tint);
            }
            if(site!=null)
            {
                At(planned,"PlotSelected",site.pos,site.yaw,1,.25f);
                At(planned,ModelFor(site),site.pos,site.yaw);
                if(site.type=="plaza")
                    for(int i=0;i<3;i++) At(planned,"PlotMarkers",site.Lot(i),Yaw(site.pos-site.Lot(i)));
                float radius=site.type=="cannon"?Season.GunRange:site.type=="plaza"?10:site.spec?.size??7;
                for(int i=0;i<96;i++)
                {
                    Vector2 A(int j)=>site.pos+Forward(j*360/96f)*radius;
                    if(i%3!=2) mesh.Bar(map.Ground(A(i),.28f),map.Ground(A(i+1),.28f),.44f,color);
                }
            }
            if(cable && q!=null)
            {
                Stick(q.bottom,9,color); Stick(q.top,9,color);
                for(float d=0;d<q.span;d+=6)
                    mesh.Bar(q.Rope(d,out _),q.Rope(Min(q.span,d+4.4f),out _),.6f,color);
                for(int i=1;i<q.masts.Length-1;i++)
                    Stick(q.Mast(i),q.masts[i]-map.Height(q.Mast(i)),color);
                float width=q.PenWidth;
                for(int j=-1;j<2;j+=2)
                    mesh.Bar(map.Ground(q.Station(j*width,0),.3f),map.Ground(q.Station(j*width,16.75f),.3f),.55f,color);
            }
            if(piste && q!=null)
            {
                int paint=q.grade=="easy"?0x14ac98:q.grade=="sport"?0x007ad4:0x364059;
                for(float d=0;d<q.distance;d+=1.2f)
                {
                    float end=Min(q.distance,d+1.24f);
                    int tint=valid?paint:red;
                    if((int)(d/5)%2==0)
                        mesh.Bar(map.Ground(q.Centre(d),.32f),map.Ground(q.Centre(end),.32f),.85f,tint);
                    for(int sign=-1;sign<=1;sign+=2)
                        mesh.Bar(map.Ground(q.Point(d,sign*q.width*.5f),.25f),map.Ground(q.Point(end,sign*q.width*.5f),.25f),.48f,tint);
                }
                Stick(q.line[0],5,valid?paint:red); Stick(q.line[^1],5,valid?paint:red);
            }
            if(pins!=null) foreach(var pos in pins) Stick(pos,4,color);
            Add(mesh,"Survey stakes",preview);
        }

        void SlalomArt(Slalom race)
        {
            if(race==match) return;
            Clear(eventArt);
            markedGate=-2;
            raceProps.Clear();
            courseFrames.Clear();
            models.ClearCourse();
            match=race;
            if(match==null) return;
            var c=race.course;
            void Frame(Gate gate,string name)
                => courseFrames.Add((models.Get(name),new RaceFrame(scene,gate,name),new ModelDetail()));
            if(!race.free) Frame(c.start,"StartLine");
            Frame(c.finish,"FinishArch");
            for(int i=0;i<c.gates.Count;i++)
                Frame(c.gates[i],(race.night?"NightGate":"Slalom")+(i%2==0?"Red":"Blue"));
            for(int side=-1;side<=1;side+=2)
                for(int j=0;j<7;j++)
                {
                    var p=c.finish.pos+Right(c.finish.dir)*(c.finish.half+2.1f)*side+c.finish.dir*(j*RaceFrame.NetLength-10);
                    raceProps.Add(new Placement(models.Get("RaceBarrier"),RaceFrame.SafetyNet(scene.snow,p,c.finish.dir)));
                    int style=j%6;
                    var (scale,sole)=CrowdFit.Spectator(style);
                    var spot=p+Right(c.finish.dir)*side*1.3f;
                    At(raceProps,"RaceSpectator"+(style==0?"":style.ToString()),spot,Yaw(-Right(c.finish.dir)*side),
                        scale,scene.snow.Top(spot)-map.Height(spot)-scale*sole);
                }
        }
        void MarkCourse(int next)
        {
            if(next==markedGate) return;
            markedGate=next;
            Clear(eventArt);
            var mesh=new Geometry();
            void Band(Gate gate,float z,float width,int color)
            {
                Vector3 At(float x,float along)
                {
                    var p=Local(gate.pos,gate.dir,x,along);
                    return new Vector3(p.x,scene.snow.Top(p)+.027f,p.y);
                }
                const int strips=24;
                for(int j=0;j<strips;j++)
                {
                    float a=gate.half*(2f*j/strips-1),b=gate.half*(2f*(j+1)/strips-1);
                    mesh.Quad(At(a,z),At(a,z+width),At(b,z+width),At(b,z),color);
                }
            }
            for(int i=Max(0,next);i<match.Gates;i++)
            {
                var gate=match.course.gates[i];
                Band(gate,0,.42f,i==next?0xffa717:i%2==0?0xf5303c:0x1467df);
                if(i==next) Band(gate,-.16f,.16f,0xfefeff);
            }
            Add(mesh,"Slalom markings",eventArt);
        }

        public Camera PartnerCamera { get=>models.Partner; set=>models.Partner=value; }
        public bool Helmet {get; set;}
        public void Draw(Season g,float blend=1,Slalom race=null,float replay=-1,Visitor watched=null,TourFork fork=default)
        {
            Infrastructure(g);
            SlalomArt(race);
            Market(g);
            Lights(g,race?.night==true);
            // The skiing camera aims down the run. Protect the actual
            // rider rather than that point in front of their skis.
            var tracked=race==null && watched!=null && (watched.PhysicallyHere || watched.mode==Activity.Lift)
                && watched.mode!=Activity.Break?watched:null;
            float chest=tracked?.mode==Activity.Lift && g.Chair(tracked.Leg.lift).type!="gondola"?.65f:1.52f;
            models.Begin(Subject,tracked,tracked==null?default:Position(g,tracked,blend)+Vector3.up*chest);
            hero=tracked;
            subjectCentre=tracked==null?default:Position(g,tracked,blend)+Vector3.up*chest;
            projection=.5f/Tan(camera.fieldOfView*Deg2Rad*.5f);
            RefreshSnow();
            BeginWeather(g,race);
            Fingerpost(g,watched,fork);
            Submit(town);
            Submit(gardens);
            Submit(facilities);
            Submit(trees);
            Submit(planned);
            Traffic(g,blend);
            MovingInfrastructure(g,blend);
            Band(g);
            Wildlife(g);
            Chimneys(g);
            Festivities(g);
            if(race==null)
            {
                SnowHistory();
                foreach(var person in g.s.people) Person(g,person,blend);
            }
            else
            {
                MarkCourse(replay<0?race.next:-1);
                Submit(raceProps);
                float elapsed=replay>=0?replay:race.Elapsed-race.count*Season.Dt;
                foreach(var (model,frame,detail) in courseFrames)
                    models.Put(model,frame.pose,frame.scale,new ModelBank.Motion(clock:elapsed,frame:frame),detail:detail);
                if(race.free)
                {
                    void Show(Slalom skier)
                    {
                        var subject=replay>=0 && skier.GhostAt(replay,true)?skier.ghost:skier.rider;
                        if(replay<0) Tracks(subject);
                        if(Helmet) return;
                        Person(g,subject,skier.finished || replay>=0?1:blend);
                    }
                    Show(race);
                    if(race.partner!=null) Show(race.partner);
                }
                else if(replay>=0 && race.GhostAt(replay,true)) Person(g,race.ghost,1);
                else
                {
                    Tracks(race.rider);
                    Person(g,race.rider,blend);
                    if(race.GhostAt(race.Elapsed)) Person(g,race.ghost,1,true);
                }
            }
            DrawRiders(g,blend,race==null?g.Seconds-(1-blend)*Season.Dt:replay>=0?replay:Max(race.Elapsed,race.partner?.Elapsed??0));
            StowProps();
            models.End();
            EndWeather();
        }
    }
}
