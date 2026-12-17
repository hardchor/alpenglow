using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        Valley map;
        readonly List<(Mesh mesh,int col,int row,int width,int height)> relief=new();
        readonly Camera camera;
        readonly Light sun;
        readonly Transform root;
        readonly ModelBank models;
        readonly Material ordinary, land, river, snow, sky;
        readonly List<Mesh> owned=new();
        readonly List<GameObject> fixedWorld=new(),works=new(),preview=new(),eventArt=new();
        readonly List<Placement> town=new(), facilities=new(), woods=new(), trees=new(), raceProps=new();
        readonly struct Placement
        {
            public readonly ModelBank.Model model;
            public readonly ModelDetail detail;
            public readonly Matrix4x4 pose;
            public readonly float scale;
            public Placement(ModelBank.Model model,Vector3 position,Quaternion orientation,Vector3 size)
                :this(model,Matrix4x4.TRS(position,orientation,size),Max(Max(size.x,size.y),size.z)) {}
            public Placement(ModelBank.Model model,Matrix4x4 pose,float scale=1)
            {
                this.model=model;
                detail=new ModelDetail();
                this.pose=pose;
                this.scale=scale;
            }
            Placement(Placement source,float delta)
            {
                model=source.model;
                detail=source.detail;
                scale=source.scale;
                var shifted=source.pose;
                shifted.m13+=delta;
                pose=shifted;
            }
            public Placement OnGround(Valley from,Valley to)
            {
                float dy=to.Height(XZ)-from.Height(XZ);
                return dy==0?this:new Placement(this,dy);
            }
            public Vector2 XZ => new(pose.m03,pose.m23);
        }

        public AlpineWorld(Valley map,Camera camera,Transform parent)
        {
            this.map=map; this.camera=camera;
            sun=Object.FindAnyObjectByType<Light>();
            root=new GameObject("Saalbach · Hinterglemm").transform;
            root.SetParent(parent,false);
            models=new ModelBank(camera,map);
            Material Mat(string key) => new(Resources.Load<Shader>(key)){name=key};
            ordinary=Mat("Snowlight"); land=Mat("Snowlight"); land.SetFloat("_Land",1);
            river=Mat("River"); snow=Mat("Piste"); sky=Mat("Sky");
            camera.clearFlags=CameraClearFlags.Skybox;
            camera.farClipPlane=4700;
            RenderSettings.skybox=sky;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            Landscape();
            Roads();
            StreetLamps();
            Villages();
            Gardens();
            Forest();
        }
        public void Dispose()
        {
            foreach(var actor in actors) actor.Dispose();
            models.Dispose();
            foreach(var mesh in owned) if(mesh) Object.Destroy(mesh);
            foreach(var material in new[]{ordinary,land,river,snow,sky}) if(material) Object.Destroy(material);
            Object.Destroy(root.gameObject);
            DisposeSurface();
            DisposeWeather();
        }
        void Place(List<Placement> group,string id,Vector3 pos,Quaternion rotation,float scale=1)
            => group.Add(new Placement(models.Get(id),pos,rotation,Vector3.one*scale));
        void At(List<Placement> group,string id,Vector2 pos,float yaw=0,float scale=1,float up=0)
            => Place(group,id,map.Ground(pos,up),Quaternion.Euler(0,yaw,0),scale);
        void Submit(List<Placement> group)
        {
            foreach(var item in group)
            {
                ModelBank.Motion motion=default;
                if(item.model.id=="Church") motion=new(clock:scene.Hours);
                else if(item.model.id=="StageLights" || item.model.id=="BandStage")
                    motion=new(clock:scene.s.tick<Season.LastDance?Beat:0);
                else if(group==raceProps && item.model.id.StartsWith("RaceSpectator",StringComparison.Ordinal))
                {
                    float t=(match.Elapsed-match.count*Season.Dt)*6.7f+item.pose.m03;
                    motion=new(pose:new Vector4(Sin(t),Sin(t*1.285f),Sin(t*.23f),0));
                }
                models.Put(item.model,item.pose,item.scale,motion,preview:group==planned,detail:item.detail);
            }
        }
        GameObject MeshObject(Mesh mesh,Material mat,bool cast)
        {
            var obj=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(root,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;
            return obj;
        }
        void Add(Geometry geo,string name,List<GameObject> objects,Material material=null,bool cast=false)
        {
            if(geo.Count==0) return;
            var mesh=geo.Mesh(name);
            owned.Add(mesh);
            objects.Add(MeshObject(mesh,material??ordinary,cast));
        }
        void Clear(List<GameObject> objects)
        {
            foreach(var obj in objects)
            {
                var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
                owned.Remove(mesh);
                Object.Destroy(mesh);
                Object.Destroy(obj);
            }
            objects.Clear();
        }
        public Quaternion Slope(Vector2 pos,Vector2 heading,float amount=1)
        {
            if(heading.sqrMagnitude<.01f) heading=Vector2.up;
            var side=Right(heading);
            Vector3 fore=map.Ground(pos+heading)-map.Ground(pos-heading);
            Vector3 cross=map.Ground(pos+side)-map.Ground(pos-side);
            fore.y*=amount; cross.y*=amount;
            return Quaternion.LookRotation(fore,Vector3.Cross(fore,cross));
        }
        static Quaternion Face(Vector2 dir) => Quaternion.LookRotation(Flat(dir));

        void Landscape()
        {
            // Use the survey triangulation exactly, including the diagonal on each 3 m cell.
            int nx=2*map.halfX/map.cell,nz=2*map.halfZ/map.cell;
            for(int j=0;j<nz;j+=128)
                for(int i=0;i<nx;i+=128)
                {
                    var tile=new Geometry();
                    int w=Min(128,nx-i),h=Min(128,nz-j);
                    for(int z=0;z<=h;z++)
                        for(int x=0;x<=w;x++)
                        {
                            var p=new Vector2((i+x)*map.cell-map.halfX,map.halfZ-(j+z)*map.cell);
                            float altitude=map.Height(p);
                            int idx=tile.Add(map.Ground(p),altitude>175?0xeaf4fa:0xd9e9f4);
                            if(x==0 || z==0) continue;
                            tile.Face(idx-w-2,idx-w-1,idx);
                            tile.Face(idx-w-2,idx,idx-1);
                        }
                    Add(tile,"Tauern relief",fixedWorld,land);
                    relief.Add((owned[^1],i,j,w,h));
                }
            // Continue the four boundaries into distant glaciated ridges. The playable DEM
            // and snow field end before this horizon geometry begins.
            var ring=new Geometry();
            const int around=480;
            for(int depth=0;depth<=64;depth++)
                for(int i=0;i<=around;i++)
                {
                    float theta=2*PI*i/around;
                    Vector2 dir=new Vector2(Cos(theta),Sin(theta));
                    float radius=Min(map.halfX/Max(.001f,Abs(dir.x)),map.halfZ/Max(.001f,Abs(dir.y)));
                    var edge=dir*radius;
                    var point=edge+dir*(depth*33);
                    float valley=map.Height(edge);
                    float rough=PerlinNoise(point.x*.0031f+200,point.y*.0031f+200);
                    float ridge=1-Abs(PerlinNoise(point.x*.0012f+355,point.y*.0012f+355)*2-1);
                    float height=Lerp(valley-6,29+Pow(ridge,2.1f)*395+rough*183,SmoothStep(0,1,depth/19f));
                    int k=ring.Add(Flat(point)+Vector3.up*height,rough>.33f?0xe9f3ff:0x9dabbe);
                    if(depth==0 || i==0) continue;
                    ring.Face(k-around-2,k-around-1,k);
                    ring.Face(k-around-2,k,k-1);
                }
            Add(ring,"Horizon",fixedWorld,land);
        }
        void SetGround(Valley next)
        {
            if(next==map) return;
            foreach(var (mesh,x,z,w,h) in relief)
            {
                if(!map.DifferentHeights(next,x,z,w,h)) continue;
                var points=mesh.vertices;
                for(int i=0;i<points.Length;i++) points[i].y=next.Height(new Vector2(points[i].x,points[i].z));
                mesh.vertices=points;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }
            for(int i=0;i<town.Count;i++) town[i]=town[i].OnGround(map,next);
            for(int i=0;i<woods.Count;i++) woods[i]=woods[i].OnGround(map,next);
            map=next;
            models.SetGround(map);
            Gardens();
            Sight=new Sightlines(map);
        }
        void Forest()
        {
            var rows=map.ForestSurvey();
            for(int i=0;i<rows.Length;i+=4)
            {
                var p=new Vector2(rows[i],rows[i+1]);
                float h=rows[i+2], seed=rows[i+3];
                At(woods,"ForestSpruce"+Clamp((int)(seed*10),0,9),p,seed*3682,h/12,-.36f);
            }
        }
        void ClearTrees(Season game)
        {
            trees.Clear();
            foreach(var tree in woods)
                if(game.TreeStanding(tree.XZ)) trees.Add(tree);
        }

        void Roads()
        {
            var road=new Geometry();
            var stream=new Geometry();
            for(float x=-map.halfX;x<map.halfX;x+=1.5f)
            {
                Vector3 A(float z,float up=.11f) => map.Ground(map.Beside(x,z),up);
                Vector3 B(float z,float up=.11f) => map.Ground(map.Beside(x+1.5f,z),up);
                void Strip(float a,float b,float up,int color,Geometry target=null)
                    => (target??road).Quad(A(a,up),B(a,up),B(b,up),A(b,up),color);
                Strip(-7.75f,-4.5f,.14f,0xb5c4d2);
                Strip(4.5f,7.75f,.14f,0xb5c4d2);
                Strip(-4.5f,4.5f,.115f,0x596a76);
                if((x+1200)%6<3) Strip(-.082f,.082f,.135f,0xe3e9e9);
                Strip(-4.26f,-4.15f,.135f,0xe3e9e9); Strip(4.15f,4.26f,.135f,0xe3e9e9);
                float ripple=Sin(x*.5f)*.3f;
                Strip(9.1f,20.2f,.115f,0x80969b);
                Strip(9.42f,19.87f,.137f,0x238897,stream);
                Strip(9.45f,9.98f+ripple,.15f,0x81b9ce,stream);
                Strip(19.28f+ripple,19.86f,.15f,0xa2d6e0,stream);
                if((x+1200)%9==0) At(town,"RiverRock",map.Beside(x,10+ripple),x*73,.7f+.35f*Sin(x*17),.025f);
                if((x+1200)%15==0) At(town,"RiverRock",map.Beside(x,19+ripple),x*62,1,.05f);
            }
            Add(road,"Valley road",fixedWorld);
            Add(stream,"Saalach",fixedWorld,river);
        }
        void Villages()
        {
            foreach(var c in map.village)
            {
                At(town,c.Model,c.at,c.yaw,c.scale);
                if(!string.IsNullOrEmpty(c.apres)) continue;
                if((c.style+c.floors)%3==0)
                    At(town,"GardenSpruce",Local(c.at,Forward(c.yaw),c.radius+1,-1.7f),c.yaw,1);
            }
            var paving=new Geometry();
            for(int index=0;index<map.towns.Length;index++)
            {
                var t=map.towns[index];
                Stop(paving,index);
                At(town,"ChristmasSpruce",map.Beside(t.x+10,-21),43);
            }
            Add(paving,"Shelter landings and crossings",fixedWorld);
        }

    }
}
