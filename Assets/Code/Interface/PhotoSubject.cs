using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        public string Assignment {get; private set;}
        public bool Ready {get; private set;}
        bool found,capturing;
        int subjectId;
        float photoDistance,photoPitch;
        string photoOrigin;
        float initialPitch;
        bool initialPause;
        static string Caption(string key)=>key switch {
            "balloon"=>"Sky lantern", "fox"=>"The pounce", "ski"=>"On edge", "bridge"=>"High crossing",
            "cafe"=>"Cocoa break", "tumble"=>"Snow angel", "apres"=>"Three neighbours",
            "groomer"=>"First stripes", "bus"=>"All aboard", _=>"Free view"
        };
        static string Hint(string key)=>key switch {
            "balloon"=>"Catch the burner glowing", "fox"=>"Catch the fox in the air",
            "ski"=>"Catch a rider leaning into a turn", "bridge"=>"Catch a rider at the top of the bridge",
            "cafe"=>"Wait for a guest to take a sip", "tumble"=>"Photograph a fall before the skier gets up",
            "apres"=>"Watch the neighbours raise a toast", "groomer"=>"Catch the tiller at work",
            "bus"=>"Wait for the bus to stop", _=>"Pan, orbit or zoom to frame the scene"
        };
        static float DistanceFor(string key)=>key switch {
            "balloon"=>81*CrowdFit.Balloon,"fox"=>8.5f,"bus"=>24,"bridge"=>15,"groomer"=>19,"tumble"=>9.5f,"cafe"=>1.73f,"apres"=>37,_=>13
        };
        static float ElevationFor(string key)=>key switch {
            "balloon"=>21,"fox"=>10,"bus"=>21,"groomer"=>32,"tumble"=>26,"cafe"=>10,"apres"=>17,_=>18
        };
        public void Finder(string key)
        {
            if(Race!=null || Title || capturing) return;
            var blocker=Game.Blocker(key);
            if(!string.IsNullOrEmpty(blocker)) { Notify(blocker); return; }
            photoOrigin=Page;
            initialPause=Paused;
            initialPitch=followPitch;
            Assignment=key;
            Ready=found=key=="view";
            subjectId=-1;
            if(key!="view")
            {
                Unfollow();
                watch=Watch.Photo;
                watchId=0;
                followYaw=0; followRange=photoDistance=DistanceFor(key);
                followPitch=photoPitch=ElevationFor(key);
                Paused=false;
                snapView=true; Rate=1; fastDay=0;
            }
            Open("Photo");
        }
        void LeaveFinder()
        {
            if(capturing) return;
            if(Assignment!="view") Unfollow();
            Assignment=null;
            Paused=initialPause;
            followPitch=initialPitch;
            Open(photoOrigin=="Photo"?null:photoOrigin);
        }
        void ZoomFinder(float zoom)
        {
            float floor=Assignment switch {"balloon"=>55,"bus"=>16,"groomer"=>12,"apres"=>16,"cafe"=>1.3f,_=>4.8f};
            float ceiling=Assignment switch {"balloon"=>156,"apres"=>140,"bus"=>55,"groomer"=>45,"fox"=>22,"cafe"=>2.1f,_=>36};
            if(found)
            {
                followRange=photoDistance=Clamp(followRange*zoom,floor,ceiling);
                photoPitch=followPitch;
            }
        }
        bool ResolvePhoto(out Vector3 target,out float heading)
        {
            bool had=found;
            int id=subjectId;
            found=FocusPhoto(out target,out heading);
            if(!found)
            {
                Ready=false;
                if(had) snapView=true;
                var town=map.towns[2];
                var piste=Game.s.runs.Find(r=>r.Open);
                Vector2 anchor=Assignment=="bridge"?town.At:piste?.Point??town.At;
                if(Assignment=="cafe") anchor=Game.s.buildings.Find(b=>b.spec.Food && b.Open)?.pos??anchor;
                target=Game.Terrain.Ground(anchor,4);
                followPitch=39; followRange=Assignment=="cafe"?59:184; heading=-22;
            }
            else if(!had || id!=subjectId)
            {
                snapView=true;
                followPitch=photoPitch; followRange=photoDistance;
            }
            return true;
        }
        bool FocusPhoto(out Vector3 target,out float heading)
        {
            var g=Game; var s=g.s;
            heading=0; target=default; Ready=false;
            switch(Assignment)
            {
                case "apres":
                    if(s.tick>=Season.LastDance) return false;
                    target=Game.Terrain.Ground(g.StageCentre,2.2f);
                    heading=g.StageYaw+180;
                    Ready=Season.Toast(g.Seconds)>.88f;
                    return true;
                case "balloon":
                    if(g.Weather.cm>0) return false;
                    target=world.Balloon(g,0,out float flame)+Vector3.up*(15.3f*CrowdFit.Balloon);
                    heading=72; Ready=flame>.35f; return true;
                case "fox":
                    target=world.Fox(g,0,out float jump,out var rot)+Vector3.up*(.81f+.21f*jump);
                    heading=rot.eulerAngles.y+114; Ready=jump>.2f; return true;
                case "bus":
                    Coach bus=null;
                    float best=float.MaxValue;
                    foreach(var b in s.road)
                    {
                        if(!b.Bus) continue;
                        float dist=9999;
                        foreach(var town in map.towns)
                        {
                            float dx=(town.x+b.dir*14-b.x)*b.dir;
                            if(dx>=0) dist=Min(dist,dx);
                        }
                        if(b.hold>0) dist=0;
                        if(subjectId==b.id) dist-=b.hold>0?5:Min(14,dist*.36f);
                        if(dist<best) { best=dist;bus=b; }
                    }
                    if(bus==null) return false;
                    subjectId=bus.id; Ready=bus.hold>0;
                    target=Game.Terrain.Ground(bus.Position(map),2.26f); heading=Yaw(map.AlongRoad(bus.x)*bus.dir)-127;
                    return true;
                case "groomer":
                    var j=g.Job(subjectId);
                    if(j==null || !j.Visible) j=s.jobs.Find(job=>job.Visible);
                    if(j==null) return false;
                    subjectId=j.run; Ready=j.Working && j.metres>0 && j.stopped==0;
                    target=Game.Terrain.Ground(j.pos,1.66f); heading=Yaw(j.heading)+145; return true;
                default:
                    var p=g.Person(subjectId);
                    if(p==null || !g.Candidate(Assignment,p))
                    {
                        p=null;
                        foreach(var guest in s.people)
                        {
                            if(!g.Candidate(Assignment,guest)) continue;
                            p=guest;
                            if(g.Decisive(Assignment,p)) break;
                        }
                    }
                    if(p==null) return false;
                    Ready=g.Decisive(Assignment,p);
                    subjectId=p.id;
                    target=world.Position(g,p,Paused?1:(float)pending)+Vector3.up*(Assignment=="cafe"?.64f:Assignment=="tumble"?.6f:1.15f);
                    heading=Yaw(p.heading)+125;
                    if(Assignment=="cafe") heading=TerraceHeading(g.Shop(p.service),p.seat);
                    if(Assignment=="ski") heading=Yaw(g.Trail(p.Leg.run).path.Direction(p.metres))+139;
                    return true;
            }
        }
    }
}
