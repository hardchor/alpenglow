using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    // Use the imported assembly's own LOD groups, local transforms and materials. Submit
    // repeated pieces together without instantiating a hierarchy for every tree or skier.
    internal sealed partial class ModelBank
    {
#if UNITY_EDITOR
        public Action<string,int> Report;
#endif
        public WorkOrder InsideCab {get;set;}
        public readonly struct Motion
        {
            public readonly float wheels,open,clock,rock,lift,extension,grade;
            public readonly int platform;
            public readonly WorkOrder job;
            public readonly RaceFrame frame;
            public readonly AlpenglowStage drums;
            public readonly Vector4 pose,edges;
            public Motion(float wheels=0,float open=0,float clock=0,float rock=0,float lift=0,
                float extension=0,int platform=0,WorkOrder job=null,Vector4 pose=default,RaceFrame frame=null,Vector4 edges=default,AlpenglowStage drums=null,float grade=0)
            {
                this.grade=grade; this.wheels=wheels; this.open=open; this.clock=clock; this.rock=rock;
                this.lift=lift; this.extension=extension; this.platform=platform; this.job=job; this.pose=pose; this.frame=frame; this.edges=edges; this.drums=drums;
            }
        }
        sealed class Batch
        {
            public Mesh mesh;
            public int sub;
            public Material material;
            public bool glazing;
            public readonly List<Matrix4x4> transforms=new();
            public List<Vector4> gestures,coats,edges;
            List<float> covers;
            static readonly int CoverId=Shader.PropertyToID("_Cover");
            static readonly float[] coverage=new float[500];
            public void Add(Matrix4x4 matrix,float cover)
            {
                if(cover!=0 || covers?.Count>0)
                {
                    covers??=new List<float>();
                    while(covers.Count<transforms.Count) covers.Add(0);
                    covers.Add(cover);
                }
                transforms.Add(matrix);
            }
            static readonly int EdgeId=Shader.PropertyToID("_SkiEdges");
            static readonly int PoseId=Shader.PropertyToID("_Gesture"), CoatId=Shader.PropertyToID("_Coat");
            // Unity copies the block on submission. Always use the same array
            // capacity so a small first crowd cannot truncate a later one.
            static readonly Vector4[] weights=new Vector4[500],colors=new Vector4[500];
            public void Submit(Camera view,MaterialPropertyBlock instances,Camera second)
            {
                if(transforms.Count==0) return;
                var render=new RenderParams(material) {camera=view,shadowCastingMode=glazing?ShadowCastingMode.Off:ShadowCastingMode.On,
                    receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
                    motionVectorMode=MotionVectorGenerationMode.Camera};
                for(int i=0;i<transforms.Count;i+=500)
                {
                    int count=Min(500,transforms.Count-i);
                    if(coats!=null || covers?.Count>0)
                    {
                        instances.Clear();
                        render.matProps=instances;
                    }
                    if(covers?.Count>0)
                    {
                        covers.CopyTo(i,coverage,0,count);
                        instances.SetFloatArray(CoverId,coverage);
                    }
                    if(gestures!=null)
                    {
                        gestures.CopyTo(i,weights,0,count);
                        instances.SetVectorArray(PoseId,weights);
                    }
                    if(edges!=null)
                    {
                        edges.CopyTo(i,weights,0,count);
                        instances.SetVectorArray(EdgeId,weights);
                    }
                    if(coats!=null)
                    {
                        coats.CopyTo(i,colors,0,count);
                        instances.SetVectorArray(CoatId,colors);
                    }
                    Graphics.RenderMeshInstanced(render,mesh,sub,transforms,count,i);
                    if(second!=null)
                    {
                        render.camera=second;
                        Graphics.RenderMeshInstanced(render,mesh,sub,transforms,count,i);
                        render.camera=view;
                    }
                }
                transforms.Clear();
                gestures?.Clear();
                edges?.Clear();
                coats?.Clear();
                covers?.Clear();
            }
        }
        enum Part
        {
            Fixed, Wheel, Sheave, Bull, Cabin, DoorA, DoorB, Rotor, Beacon, Tiller, Restraint, Yoke, Ski, Trailer,
            Suspension, Hour, Minute, Pen, Tower, Canopy, Track, Paving, Tables, Rig, GatePole, Blade, TowBar, Cord, Reel, Treads, Roller, TowUp, TowDown
        }
        sealed class Piece
        {
            public Matrix4x4 local;
            public Vector3 pivot;
            public Part part;
            public string pivotName;
            public float front;
            public bool plaza,transparent;
            public byte[] groups;
            public Batch batch,glass;
            static Matrix4x4 Around(Vector3 origin,Vector3 axis,float angle)
            {
                var rot=Quaternion.AngleAxis(angle%360,axis);
                return Matrix4x4.TRS(origin-rot*origin,rot,Vector3.one);
            }
            public Matrix4x4 Animate(Motion m)
            {
                var result=local;
                switch(part)
                {
                    case Part.Treads: return Matrix4x4.Translate(Vector3.forward*m.clock)*local;
                    case Part.Roller: return Around(pivot,Vector3.right,m.wheels)*local;
                    case Part.TowUp: case Part.TowDown:
                        return Around(pivot,Vector3.right,part==Part.TowUp?m.wheels:-m.wheels)*local;
                    case Part.TowBar: case Part.Cord: case Part.Reel:
                    {
                        if(m.pose.w<=0) return local;
                        Vector3 eye=m.pose;
                        if(part==Part.TowBar)
                            return Matrix4x4.Translate(eye-pivot)*Around(pivot,Vector3.right,m.pose.w)*local;
                        var cord=eye+Vector3.up*1.05f;
                        if(part==Part.Reel)
                            return Around(pivot,Vector3.right,(cord.magnitude-.28f)*Rad2Deg/.14f)*local;
                        return Matrix4x4.TRS(pivot,Quaternion.FromToRotation(Vector3.down,cord),
                            new Vector3(1,cord.magnitude/.28f,1))*Matrix4x4.Translate(-pivot)*local;
                    }
                    case Part.Rig:
                        return Around(pivot,pivotName=="MirrorBall"?Vector3.up:Vector3.right,
                            m.drums?.RigDegrees(pivotName,m.clock)??0)*local;
                    case Part.GatePole: return m.frame.Pole(local,m.clock);
                    case Part.Wheel:
                        return Around(pivot,Vector3.right,m.wheels)*local;
                    case Part.Sheave:
                        return Matrix4x4.Translate(Vector3.up*(m.extension+pivot.z*m.grade))*Around(pivot,Vector3.right,
                            m.wheels*(pivot.x<0?1:-1))*local;
                    case Part.Bull: return Around(pivot,Vector3.up,m.wheels)*local;
                    case Part.Restraint:
                        result=Around(pivot,Vector3.right,-147.25f*m.open)*local;
                        break;
                    case Part.DoorA: case Part.DoorB:
                        bool gondola=m.platform!=0;
                        if(!gondola || Sign(pivot.x)==m.platform)
                        {
                            float seal=Sign(pivot.x)*(gondola?.095f:.075f)*SmoothStep(0,1,m.open*4);
                            float travel=(part==Part.DoorA?-1:1)*(gondola?.646f:.70f)*SmoothStep(0,1,(m.open-.1f)/.9f);
                            result=Matrix4x4.Translate(new Vector3(seal,0,travel))*local;
                        }
                        if(!gondola) return result;
                        break;
                    case Part.Cabin: case Part.Suspension: break;
                    case Part.Hour: case Part.Minute:
                        bool minutes=part==Part.Minute;
                        float rest=minutes?Atan2(.1f,1.02f):Atan2(-.74f,.62f);
                        float motion=360*(m.clock+8)/(minutes?1:12)-rest*Rad2Deg;
                        return Around(pivot,Vector3.forward,pivot.z<7?-motion:motion)*local;
                    case Part.Rotor: return Around(pivot,new Vector3(0,.37f,.93f),m.wheels)*local;
                    case Part.Beacon: return Around(pivot,Vector3.up,m.clock*230)*local;
                    case Part.Blade: return Matrix4x4.Translate(Vector3.up*(m.lift*.5f))*local;
                    case Part.Tiller: return Matrix4x4.Translate(Vector3.up*m.lift)*local;
                    case Part.Yoke: case Part.Trailer: case Part.Ski: return Around(pivot,Vector3.up,m.rock)*local;
                    default: return local;
                }
                // The top saddle stays on the rope. Extend the hanger between
                // the grip and its lower crossbar, moving doors and bar with it.
                if(m.extension>0)
                {
                    if(part==Part.Suspension)
                    {
                        float scale=1+m.extension/1.135f;
                        result=Matrix4x4.TRS(Vector3.up*(.15f*(scale-1)),Quaternion.identity,new Vector3(1,scale,1))*result;
                    }
                    else result=Matrix4x4.Translate(Vector3.down*m.extension)*result;
                }
                // Rotate both the hanger and every child around the cable grip, in model space.
                if(Abs(m.rock)>.001f) result=Around(new Vector3(0,-.15f,0),Vector3.forward,m.rock)*result;
                return result;
            }
        }
        internal sealed class Model
        {
            public string id;
            public float size,radius;
            public Vector3 centre;
            public float[] fades;
            public bool animated;
            public int levels;
        }
        sealed class Assembly
        {
            public Model model;
            public Piece[][] levels;
        }
        readonly Dictionary<string,Assembly> library=new();
        readonly List<Batch> batches=new();
        readonly List<Material> variants=new();
        readonly Plane[] planes=new Plane[6],partnerPlanes=new Plane[6];
        public Camera Partner {get; set;}
        Vector3 partnerEye,partnerForward;
        readonly Camera camera;
        readonly Material skier,resort;
        readonly Dictionary<(Material,int),Material> palettes=new();
        readonly MaterialPropertyBlock instances=new();
        readonly Dictionary<int,Vector4> colours=new() { [0]=Vector4.zero };
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,ModelDetail> moving=new();
        float projection,renderTime;
        Vector3 eye,forward;
        public int Count {get; private set;}
        public int Blending {get; private set;}
        public int Draws {get; private set;}

        public ModelBank(Camera camera,Valley valley)
        {
            this.camera=camera; this.valley=valley;
            skier=Resources.Load<Material>("SkiKit");
            resort=Resources.Load<Material>("VillageKit");
        }
        // The window cutouts are in vehicle space, before door travel and body roll.
        // Each moving panel needs its own local matrix. Ordinary parts share a palette.
        static int Surface(string id,int lod)
        {
            if(id.Contains("Base_V") || id.Contains("Summit_V")) return 7;
            if(id=="SkiBus" && lod<3) return 2;
            if(id=="GondolaCarrier" && lod<3) return 3;
            if(id=="BusPassenger") return 4;
            if(id=="GondolaPassenger") return 5;
            if(id.StartsWith("Car_",StringComparison.Ordinal) || id.StartsWith("SkiCar_",StringComparison.Ordinal)) return 6;
            // Only trees bend. Mode 1 also collects snow, but has rigid walls and roofs.
            if(id.StartsWith("ForestSpruce",StringComparison.Ordinal) ||
                id is "GardenSpruce" or "ChristmasSpruce" or "PlantedSpruce") return 9;
            if(id.StartsWith("Village",StringComparison.Ordinal) ||
                id.Contains("_V") || id is "Church" or "TicketHall" or "Burgis" or "Pauls" or "Joshs") return 1;
            return 0;
        }
        Material Lit(Material source,int mode,Matrix4x4 local)
        {
            bool vehicle=mode==2 || mode==3;
            if(!vehicle && palettes.TryGetValue((source,mode),out var ready)) return ready;
            var kit=new Material(resort){name=source.name+" · snow",enableInstancing=true};
            foreach(string k in new[]{"_BaseMap","_MetallicGlossMap","_EmissionMap","_BumpMap","_OcclusionMap"})
            {
                var texture=source.GetTexture(k);
                if(texture) kit.SetTexture(k,texture);
            }
            kit.SetFloat("_Cull",source.GetFloat("_Cull"));
            kit.SetFloat("_KitMode",mode);
            if(mode==4 || mode==5)
            {
                string key=mode==4?"Outfits/BusPassenger_":"Outfits/GondolaPassenger_";
                kit.SetTexture("_Style1",Resources.Load<Texture2D>(key+(mode==4?"Cobalt":"Lake")));
                kit.SetTexture("_Style2",Resources.Load<Texture2D>(key+(mode==4?"Marigold":"Pine")));
                kit.SetTexture("_Style3",Resources.Load<Texture2D>(key+(mode==4?"Berry":"Plum")));
            }
            if(vehicle) kit.SetMatrix("_KitToVehicle",local);
            variants.Add(kit);
            if(!vehicle) palettes.Add((source,mode),kit);
            return kit;
        }
        static Part Kind(string id,string name)
        {
            if(name.StartsWith(id+"_")) name=name.Substring(id.Length+1);
            if(id is "TBarCarrier" or "PlatterCarrier")
                return name switch {"Yoke"=>Part.TowBar,"TowLine"=>Part.Cord,"Reel"=>Part.Reel,_=>Part.Fixed};
            if(id=="DragTower") return name.StartsWith("Up")?Part.TowUp:name.StartsWith("Down")?Part.TowDown:Part.Fixed;
            if(id=="MagicCarpet" && name=="Treads") return Part.Treads;
            if((id=="CarpetEntry" || id=="CarpetExit") && name=="Roller") return Part.Roller;
            if(name=="Body")
            {
                if(id=="DoubleQueue" || id=="QuadQueue" || id=="GondolaQueue") return Part.Pen;
                if(id=="Pylon") return Part.Tower;
                if(id=="MountainPlaza" || id=="PlotMarkers" || id=="PlotSelected" || id=="PlazaLanterns") return Part.Paving;
                if(Terraces.Dining(id)) return Part.Tables;
            }
            if(name.StartsWith("Pole_") && RaceFrame.Fits(id)) return Part.GatePole;
            if(id=="Church" && name.StartsWith("Hour_")) return Part.Hour;
            if(id=="Church" && name.StartsWith("Minute_")) return Part.Minute;
            if(id=="AG660" && name.StartsWith("Blade")) return Part.Blade;
            if(id=="AG660" && name.StartsWith("Track_")) return Part.Track;
            if(id=="BandStage" && name is "Cymbal_L" or "Cymbal_R" or "MirrorBall") return Part.Rig;
            if(id=="StageLights" && name.StartsWith("Spot_")) return Part.Rig;
            if(name=="Canopy") return Part.Canopy;
            if(name=="Suspension") return Part.Suspension;
            if(name.StartsWith("Wheel_")) return Part.Wheel;
            if(name.StartsWith("Sheave_")) return Part.Sheave;
            if(name.StartsWith("Door_")) return name.EndsWith("A")?Part.DoorA:Part.DoorB;
            if(name.StartsWith("Runner_")) return Part.Ski;
            if(name.Contains("Tiller") || name.Contains("Comb") || name.Contains("Drum") && id=="AG660") return Part.Tiller;
            if(name.Contains("Restraint") || name.Contains("SafetyBar")) return Part.Restraint;
            if(name.Contains("Beacon")) return Part.Beacon;
            return name switch {
                "Bullwheel"=>Part.Bull, "Cabin"=>Part.Cabin,"Rotor"=>Part.Rotor,"Trailer"=>Part.Trailer,
                "Yoke"=>Part.Yoke,_=>Part.Fixed
            };
        }
        public Model Get(string id)
        {
            if(library.TryGetValue(id,out var cached)) return cached.model;
            var prefab=Resources.Load<GameObject>("Models/"+id);
            if(!prefab) throw new InvalidOperationException("Unknown model "+id);
            var group=prefab.GetComponent<LODGroup>();
            var lods=group.GetLODs();
            var model=new Model{id=id,size=group.size,centre=group.localReferencePoint,radius=group.size*.87f,
                fades=new float[lods.Length],levels=lods.Length};
            var assembly=new Assembly{model=model,levels=new Piece[lods.Length][]};
            var basis=prefab.transform.worldToLocalMatrix;
            for(int i=0;i<lods.Length;i++)
            {
                model.fades[i]=lods[i].screenRelativeTransitionHeight;
                var list=new List<Piece>();
                foreach(var renderer in lods[i].renderers)
                {
                    Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                    var materials=renderer.sharedMaterials;
                    var local=basis*renderer.transform.localToWorldMatrix;
                    var part=Kind(id,renderer.name);
                    model.animated|=part!=Part.Fixed;
                    for(int j=0;j<mesh.subMeshCount;j++)
                    {
                        var batch=new Batch{mesh=mesh,sub=j,material=materials[Min(j,materials.Length-1)]};
                        bool moving=mesh.HasVertexAttribute(VertexAttribute.TexCoord4);
                        if(moving || id.StartsWith("Skier",StringComparison.Ordinal) || id.StartsWith("Snowboarder",StringComparison.Ordinal))
                        {
                            var uniform=new Material(skier){name=id+" · kit",enableInstancing=true};
                            uniform.SetTexture("_BaseMap",batch.material.GetTexture("_BaseMap"));
                            uniform.SetFloat("_Board",id=="Villager"?2:id.StartsWith("Snowboarder",StringComparison.Ordinal)?1:0);
                            bool flex=mesh.HasVertexAttribute(VertexAttribute.TexCoord5);
                            uniform.SetFloat("_Rig",moving?(flex?2:1):0);
                            if(moving && mesh.HasVertexAttribute(VertexAttribute.TexCoord6))
                            {
                                var up=local.inverse.MultiplyVector(Vector3.up);
                                bool beginner=id=="SkierBeginner";
                                uniform.SetVector("_SkiUp",new Vector4(up.x,up.y,up.z,1));
                                uniform.SetVector("_SkiShape",beginner?new Vector4(SkiContact.ToeIn*Deg2Rad,
                                    SkiContact.WedgeYaw*Deg2Rad,SkiContact.Splay,0):Vector4.zero);
                                batch.edges=new();
                            }
                            variants.Add(uniform);
                            batch.material=uniform;
                            batch.gestures=new();
                            batch.coats=new();
                        }
                        else if(batch.material.renderQueue<2500)
                        {
                            int mode=Surface(id,i);
                            batch.material=Lit(batch.material,mode,local);
                            if(mode>=4 && mode<=6) batch.coats=new();
                        }
                        else if(!batch.material.enableInstancing)
                        {
                            batch.material=new Material(batch.material) {enableInstancing=true};
                            variants.Add(batch.material);
                        }
                        batches.Add(batch);
                        var piece=new Piece{batch=batch,local=local,pivot=local.MultiplyPoint3x4(Vector3.zero),part=part,
                            transparent=batch.material.renderQueue>2500};
                        if(id=="GondolaCarrier" && i<3 && part is Part.DoorA or Part.DoorB or Part.Cabin)
                        {
                            var glass=new Material(batch.material){name="Cabin glazing",renderQueue=3000};
                            glass.SetFloat("_KitMode",8);
                            glass.SetFloat("_WriteDepth",0);
                            glass.SetFloat("_Src",(float)BlendMode.SrcAlpha);
                            glass.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
                            glass.SetMatrix("_KitToVehicle",local);
                            variants.Add(glass);
                            piece.glass=new Batch{mesh=mesh,sub=j,material=glass,glazing=true};
                            batches.Add(piece.glass);
                        }
                        if(part==Part.Rig) piece.pivotName=renderer.name.Substring(id.Length+1);
                        if(part==Part.Tables)
                        {
                            var nodes=renderer.transform.parent.GetComponentsInChildren<Transform>();
                            var door=Array.Find(nodes,n=>n.name==id+"_Door");
                            piece.front=basis.MultiplyPoint3x4(door.position).z;
                            piece.plaza=id.StartsWith("Plaza",StringComparison.Ordinal);
                        }
                        if(part==Part.Paving) piece.plaza=id=="MountainPlaza";
                        list.Add(piece);
                    }
                }
                assembly.levels[i]=list.ToArray();
            }
            // The alpine forest is visible by the thousand. Reserve the finest branches
            // for close views and keep the final silhouette all the way to the horizon.
            if(id.StartsWith("ForestSpruce",StringComparison.Ordinal) && model.levels==4)
                model.fades=new[]{.38f,.17f,.076f,0f};
            library.Add(id,assembly);
            return model;
        }
        Vector3 subject,rider;
        Visitor followed;
        bool closeView;
        public bool Blocks(Vector3 origin,float radius,float height)
        {
            if(!closeView) return false;
            var line=subject-eye;
            float dx=origin.x-eye.x,dz=origin.z-eye.z;
            float k=Clamp01((dx*line.x+dz*line.z)/Max(.001f,line.x*line.x+line.z*line.z));
            var here=eye+line*k;
            if(here.y>origin.y+height || here.y<origin.y-2 || (origin-subject).sqrMagnitude<1) return false;
            return (here.x-origin.x)*(here.x-origin.x)+(here.z-origin.z)*(here.z-origin.z)<radius*radius;
        }
        public void Begin(Vector3? focus,Visitor person,Vector3 centre)
        {
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            if(Partner!=null)
            {
                GeometryUtility.CalculateFrustumPlanes(Partner,partnerPlanes);
                partnerEye=Partner.transform.position;
                partnerForward=Partner.transform.forward;
            }
            projection=.5f/Tan(camera.fieldOfView*.5f*Deg2Rad);
            eye=camera.transform.position;
            forward=camera.transform.forward;
            renderTime=Time.unscaledTime;
            closeView=focus.HasValue && (focus.Value-eye).sqrMagnitude<80*80;
            subject=focus??Vector3.zero;
            followed=closeView?person:null;
            rider=centre;
            Shader.SetGlobalVector("_AlpRider",followed!=null?new Vector4(rider.x,rider.y,rider.z,1):Vector4.zero);
            Count=Draws=Blending=0;
        }
        public bool Visible(Vector3 at,float size)
        {
            for(int i=0;i<6;i++)
            {
                if(planes[i].GetDistanceToPoint(at)>=-size) continue;
                if(Partner==null) return false;
                for(int j=0;j<6;j++) if(partnerPlanes[j].GetDistanceToPoint(at)<-size) return false;
                break;
            }
            return true;
        }
        public void Put(string id,Vector3 pos,Quaternion rotation,float scale=1,Motion motion=default,int color=0,object owner=null)
        {
            // Alpha selects the rider's hat and trim. The 24 low bits keep the jacket.
            if(owner is Visitor p && (id=="BusPassenger" || id=="GondolaPassenger")) color|=(p.id&3)<<24;
            float visible=followed!=null && owner is Visitor other && other!=followed?
                Sightlines.Foreground(eye,rider,pos):1;
            Put(Get(id),Matrix4x4.TRS(pos,rotation,Vector3.one*scale),scale,motion,color,
                detail:owner!=null?moving.GetOrCreateValue(owner):null,visibility:visible);
        }

        // The returning cabin can cross the lens at either end of the line.
        // Keep the cabin we are riding, even with a seat next to the window.
        public float CabinVisibility(int lift,int carrier,Vector3 grip)
        {
            if(followed==null || followed.mode==Activity.Lift && followed.Leg.lift==lift && followed.seatCode==carrier) return 1;
            return Sightlines.Foreground(eye,rider,grip-Vector3.up*4,1.6f,2.6f);
        }

        public void Put(Model model,Matrix4x4 pose,float scale=1,Motion motion=default,int color=0,
            bool preview=false,ModelDetail detail=null,float visibility=1)
        {
            if(visibility<=0) return;
            var centre=pose.MultiplyPoint3x4(model.centre);
            if(!Visible(centre,model.radius*scale+1+Abs(motion.extension))) return;
            Vector3 at=pose.MultiplyPoint3x4(Vector3.zero);
            if(closeView)
            {
                if(model.id.Contains("Spruce") && Blocks(at,model.size*.16f*scale,model.size*scale)) return;
                if(model.id=="OperatorHut" && Blocks(at,4.4f,7)) return;
                if(followed?.mode==Activity.Lift && (model.id=="TicketHall" || model.id.Contains("_V") &&
                    !model.id.Contains("Base_V") && !model.id.Contains("Summit_V")) &&
                    Blocks(at,model.size*scale*.58f,model.size*scale)) return;
                if(followed?.mode==Activity.Party && (model.id=="Pauls" || model.id=="Burgis" || model.id=="Joshs") &&
                    Blocks(at,9.5f*scale,model.size*scale)) return;
                // Villager and VillageChild share the village building prefix.
                // Include their knitted hats, even while the subject is aboard a bus.
                if(model.id=="Villager" || model.id=="VillageChild")
                {
                    visibility=Sightlines.Foreground(eye,subject,at,.56f*scale,model.size*scale);
                    if(visibility<=0) return;
                }
                else if((model.id.StartsWith("Village",StringComparison.Ordinal) && model.id!="VillageSquare" ||
                    model.id.StartsWith("Garden",System.StringComparison.Ordinal)) &&
                    Blocks(at,model.size*.36f*scale,model.size*scale)) return;
            }
            float height=ModelDetail.Project(model.size*scale,projection,centre,eye,forward);
            if(Partner!=null) height=Max(height,ModelDetail.Project(model.size*scale,projection,centre,partnerEye,partnerForward));
            if(height<.0017f) return;
            bool cut=closeView && (model.id.Contains("Base_V") || model.id.Contains("Summit_V")) && Blocks(at,7.24f,10.5f);
            int limit=cut || (model.id is "TBarCarrier" or "PlatterCarrier")?2:model.levels-1;
            Count++;
            detail?.Update(model.fades,height,renderTime,limit);
            int level=detail?.Current??Min(limit,ModelDetail.Select(model.fades,height));
            var parts=library[model.id].levels;
#if UNITY_EDITOR
            // Record the selected level after culling. Exclude placement previews
            // and the outgoing half of a level transition.
            if(!preview) Report?.Invoke(model.id,level);
#endif
            // The outgoing LOD shares the same screen-door mask. Avoid
            // filling the opening with the previous mesh during a transition.
            if(visibility<1) Draw(parts[level],level,pose,motion,color,preview,cut,visibility);
            else if(detail!=null && detail.Previous>=0)
            {
                Blending++;
                float mix=Max(.001f,detail.Mix);
                Draw(parts[detail.Previous],detail.Previous,pose,motion,color,preview,cut,-mix);
                Draw(parts[level],level,pose,motion,color,preview,cut,mix);
            }
            else Draw(parts[level],level,pose,motion,color,preview,cut,0);
        }
        void Draw(Piece[] parts,int lod,Matrix4x4 pose,Motion motion,int color,bool preview,bool cut,float cover)
        {
            foreach(var piece in parts)
            {
                if(InsideCab!=null && motion.job==InsideCab && piece.part!=Part.Blade) continue;
                if(piece.transparent && cover<0) continue;
                if(cut && piece.part==Part.Canopy) continue;
                var batch=piece.batch;
                bool building=piece.part==Part.Paving || piece.part==Part.Tables;
                if(motion.frame!=null && piece.part!=Part.GatePole) batch=OnCourse(piece,motion.frame);
                else if(!preview && (building || piece.part==Part.Pen || piece.part==Part.Tower))
                    batch=Fit(piece,pose,motion.extension,motion.grade);
                else if(piece.part==Part.Track && lod<2 && motion.job!=null)
                    batch=Track(piece,motion.job,lod);
                var matrix=piece.part==Part.Fixed?piece.local:piece.Animate(motion);
                var transform=pose*matrix;
                batch.Add(transform,piece.transparent?0:cover);
                if(piece.glass!=null && ((eye-(Vector3)pose.GetColumn(3)).sqrMagnitude<66*66 ||
                    Partner!=null && (partnerEye-(Vector3)pose.GetColumn(3)).sqrMagnitude<66*66))
                    piece.glass.Add(transform,cover);
                if(batch.coats!=null)
                {
                    if(!colours.TryGetValue(color,out var coat))
                    {
                        Color rgb=new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255);
                        coat=color==0?Vector4.zero:(Vector4)rgb.linear;
                        coat.w+=color>>24;
                        colours.Add(color,coat);
                    }
                    batch.gestures?.Add(motion.pose);
                    batch.edges?.Add(motion.edges);
                    batch.coats.Add(coat);
                }
            }
        }
        public void End()
        {
            foreach(var batch in batches)
            {
                if(batch.transforms.Count==0) continue;
                Draws+=CeilToInt(batch.transforms.Count/500f);
                batch.Submit(camera,instances,Partner);
            }
        }
        public void Dispose()
        {
            ClearFittings();
            foreach(var mat in variants) Object.Destroy(mat);
            variants.Clear(); palettes.Clear();
            library.Clear(); batches.Clear();
        }
    }
}
