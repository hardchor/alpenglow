using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One world-space field, shared even where curves cross. Pistes hold references to the cells,
    // never private copies of wear. A restoration only updates cells under the moving comb.
    public sealed partial class Snowpack
    {
        public const float Spacing=.75f, Width=6.6f, CombOffset=5.07f, Skin=.036f;
        public sealed class Cell
        {
            public readonly int key;
            public int aged,clearance,plan;
            public Vector2 lane;
            // Visual distance from the edge. Stretch the fade at both ends
            // and keep the most interior sample where pistes overlap.
            public float inset;
            public readonly Vector2 p;
            public float churn, polish, fresh=1, edge, exposure, zone, crest, jumpFace, jumpHeight, soil, depth, rough, icy, bare;
            public float Rise => Max(rough*crest,jumpHeight);
            public float Ridges => fresh*(1-icy)*(1-rough)*(1-bare);
            public Cell(int key, Vector2 p) { this.key=key; this.p=p; }
            public void Update()
            {
                bare=depth>=30?0:SmoothStep(0,1,(soil+2-depth)/4);
                float snow=edge*(1-bare);
                jumpHeight=jumpFace*snow*SmoothStep(0,1,(depth-18)/(Season.ParkDepth-18f));
                icy=SmoothStep(0,1,(polish*exposure-.26f)/.53f)*snow;
                rough=SmoothStep(0,1,(churn*zone-.125f)/.58f)*(1-.85f*icy)*snow*SmoothStep(0,1,(depth-12)/58);
            }
        }
        public readonly struct Portion
        {
            public readonly Cell cell;
            public readonly float metres;
            public Portion(Cell c,float d) { cell=c; metres=d; }
        }
        static int Key(int x,int y) => (y+2048)*4096+x+2048;
        static int Index(float f) => RoundToInt(f/Spacing);
        readonly Dictionary<int,Cell> data=new();
        readonly Dictionary<int,List<Portion>> strips=new();
        readonly Valley map;
        Valley ground;
        public int Count => data.Count;
        public int Version {get; private set;}
        public int Shape {get; private set;}
        public IEnumerable<Cell> Cells => data.Values;
        public List<Portion> Strip(Piste run) => strips[run.id];
        public Cell At(Vector2 p) => data.GetValueOrDefault(Key(Index(p.x),Index(p.y)));
        // Interpolate on the same northwest/southeast diagonal as Surface.cs.
        // Cell wear remains discrete. Height changes continuously across seams.
        public float RiseAt(Vector2 p)
        {
            float x=p.x/Spacing,z=p.y/Spacing;
            int ix=FloorToInt(x),iz=CeilToInt(z);
            float a=x-ix,b=iz-z;
            int key=Key(ix,iz);
            float first=data.GetValueOrDefault(key)?.Rise??0;
            float last=data.GetValueOrDefault(key-4095)?.Rise??0;
            float middle=data.GetValueOrDefault(key+(a>b?1:-4096))?.Rise??0;
            return first*(1-Max(a,b))+middle*Abs(a-b)+last*Min(a,b);
        }
        public float Top(Vector2 p) => ground.Height(p)+Skin+RiseAt(p);

        public Snowpack(Valley v) { ground=map=v; }
        internal void SetGround(Valley value)
        {
            if(ground==value) return;
            ground=value;
            Shape++;
        }

        public void LayOut(List<Piste> runs,bool reshape=false)
        {
            if(!reshape && strips.Count==runs.Count && runs.TrueForAll(r=>strips.ContainsKey(r.id))) return;
            var old=new Dictionary<int,Cell>(data);
            data.Clear();
            strips.Clear();
            foreach(var r in runs)
            {
                var cells=new Dictionary<int,(float sq,float d,float side)>();
                var q=r.path;
                float reach=r.width*.5f+.45f;
                // Project small regions around the centreline. Avoid a full-valley search per cell.
                for(int i=0;i<q.line.Length-1;i+=3)
                {
                    int j=Min(i+3,q.line.Length-1);
                    Vector2 a=q.line[i],b=q.line[j],v=b-a;
                    float inv=1/Max(.0001f,v.sqrMagnitude);
                    int left=Index(Min(a.x,b.x)-reach),right=Index(Max(a.x,b.x)+reach);
                    int bottom=Index(Min(a.y,b.y)-reach),top=Index(Max(a.y,b.y)+reach);
                    for(int z=bottom;z<=top;z++)
                        for(int x=left;x<=right;x++)
                        {
                            var w=new Vector2(x*Spacing,z*Spacing)-a;
                            float u=Clamp01(Vector2.Dot(w,v)*inv);
                            float sq=(w-v*u).sqrMagnitude;
                            if(sq>reach*reach) continue;
                            int key=Key(x,z);
                            if(cells.TryGetValue(key,out var t) && t.sq<=sq) continue;
                            cells[key]=(sq,(i+(j-i)*u)*q.distance/(q.line.Length-1),Sign(w.x*v.y-w.y*v.x)*Sqrt(sq));
                        }
                }
                var list=strips[r.id]=new List<Portion>(cells.Count);
                foreach(var (key,t) in cells)
                {
                    if(!data.TryGetValue(key,out var c))
                    {
                        if(!old.TryGetValue(key,out c)) c=new Cell(key,new Vector2((key%4096-2048)*Spacing,(key/4096-2048)*Spacing));
                        c.edge=-1;
                        c.inset=0;
                        c.jumpFace=0;
                        data.Add(key,c);
                    }
                    float side=r.width/2-Abs(t.side),end=Min(t.d,q.distance-t.d);
                    c.inset=Max(c.inset,Min(side,end*.6f));
                    float edge=SmoothStep(0,1,side/1.15f)*SmoothStep(0,1,end/5);
                    if(edge>c.edge) Profile(c,r,t.d,t.side,edge);
                    if(r.park) c.jumpFace=Max(c.jumpFace,JumpFace(t.d,t.side,q.distance)*edge);
                    list.Add(new Portion(c,t.d));
                }
            }
            Shape++;
            Cover(runs);
        }
        // The centre lane contains the takeoffs. Keep the shoulders open as a bypass.
        static float JumpFace(float metres,float side,float length)
        {
            float centre=64+72*Round((metres-64)/72);
            if(centre<0 || centre>length-30) return 0;
            float face=metres-centre;
            float ramp=face<0?SmoothStep(0,1,1+face/5):1-SmoothStep(0,1,face/3);
            return 1.36f*SmoothStep(0,1,(7-Abs(side))/3)*ramp;
        }
        // Practice snow lives only on the quick-play mountain. Both the contact
        // solver and the rendered triangles sample the same reshaped cells.
        public bool Mixed {get;private set;}
        public bool PracticePowder { get; private set; }
        public void PracticeSnow(int surface)
        {
            Mixed=surface==5; PracticePowder=surface==4;
            foreach(var c in data.Values)
            {
                int kind=surface==5?c.plan switch {1 or 6=>1,2=>2,5=>3,3 or 7=>4,_=>0}:surface;
                float d=c.lane.y;
                c.jumpHeight=0;
                float flat=SmoothStep(0,1,(d-12)/12)*c.edge;
                c.fresh=kind==0 || kind==4?1:0;
                c.icy=kind==2?flat*.97f:0;
                c.rough=kind==1?flat:0;
                if(Mixed && kind==4)
                {
                    // A narrower lip outside the default line, mirrored in the two powder bowls.
                    float side=c.lane.x*(c.plan==3?1:-1);
                    c.jumpHeight=flat*(c.plan==3?1.32f:1)*JumpFace(d,(side-(c.plan==3?7.5f:5f))*1.65f,float.PositiveInfinity);
                }
                if(kind==3)
                {
                    c.jumpHeight=flat*JumpFace(d,c.lane.x,float.PositiveInfinity);
                    c.fresh=.92f;
                }
            }
            Shape++; Version++;
        }
        void Profile(Cell c,Piste r,float d,float side,float edge)
        {
            float x=c.p.x,z=c.p.y;
            float grade=(map.Height(r.path.Centre(d-1.6f))-map.Height(r.path.Centre(d+1.6f)))/3.2f;
            float slope=SmoothStep(0,1,(grade-.085f)/.31f);
            float margin=SmoothStep(0,1,(Min(r.path.distance-d,d)-6)/12);
            float patch=Clamp01(.52f+.33f*Sin(x*.14f+z*.18f)+.26f*Cos(z*.32f-x*.19f)+.15f*Sin(x*.66f+z*.37f));
            float scatter=.5f+.29f*Sin(x*.62f-z*.43f)+.21f*Cos(z*.89f+x*.47f);
            c.edge=edge;
            c.plan=r.plan;
            c.lane=new Vector2(side,d);
            c.exposure=(.32f+patch*.94f+.23f*scatter)*(.58f+slope*.55f);
            c.zone=(.17f+slope*1.2f)*(1.14f-patch*.84f)*margin;
            float along=(d+.69f*Sin(x*.49f+z*.14f)+.41f*Cos(side*1.2f))/4.65f;
            float row=Round(along);
            float across=(side+.5f*Sin(d*.36f)+.29f*Cos(z*.82f-x*.21f))/3.8f+row*.5f;
            float dx=(across-Round(across))*2.12f, dz=(along-row)*(along>row?2.37f:1.98f);
            c.crest=(.46f+scatter*.34f)*SmoothStep(0,1,1-dx*dx-dz*dz);
            c.soil=Clamp(-2.1f+19*PerlinNoise(x*.131f+400,z*.131f+400)+6.6f*PerlinNoise(x*.39f+103,z*.39f)
                +2.7f*(scatter-.5f)+9*side*side/(r.width*r.width),2,25);
        }
        public void Cover(List<Piste> runs)
        {
            foreach(var c in data.Values) c.depth=0;
            foreach(var r in runs)
                foreach(var t in Strip(r)) t.cell.depth=Max(t.cell.depth,r.Depth(t.metres));
            foreach(var c in data.Values) c.Update();
            Version++;
        }
        public void Carve(Vector2 p,float depth,float bank,float brake,bool board,float wear,float degrees)
        {
            float deep=SmoothStep(0,1,(depth-24)/74);
            float effort=wear*(.66f+Clamp01(Abs(bank)*1.5f)*.86f+brake*.63f)*(board?1.13f:1);
            float churn=(.007f+deep*.047f)*effort, polish=(.053f-deep*.035f+Max(0,degrees+3)*.009f)*effort;
            int x=Index(p.x),z=Index(p.y);
            for(int j=z-3;j<=z+3;j++)
                for(int i=x-3;i<=x+3;i++)
                {
                    if(!data.TryGetValue(Key(i,j),out var c) || c.edge<=0) continue;
                    float a=1-(p-c.p).sqrMagnitude/5.29f;
                    if(a<=0) continue;
                    c.churn=Min(1,c.churn+churn*a*a);
                    c.polish=Min(1,c.polish+polish*a*a*a*a);
                    c.fresh=Max(0,c.fresh-(.068f+.252f*wear)*a*a*a);
                    c.Update();
                }
            Version++;
        }
        int cycle;
        public void Age(float fraction,float degrees,List<Piste> runs)
        {
            cycle++;
            foreach(var r in runs)
            {
                if(r.grooming) continue;
                foreach(var t in Strip(r))
                {
                    var c=t.cell;
                    if(c.aged==cycle) continue;
                    c.aged=cycle;
                    float thaw=Max(0,degrees)*.19f+Max(0,(66-c.depth)/64);
                    c.polish=Min(1,c.polish+fraction*(.019f+.077f*c.churn+.19f*thaw));
                    c.fresh=Max(0,c.fresh-.16f*fraction);
                    c.Update();
                }
            }
            Version++;
        }
        public void Fall()
        {
            covered++;
            foreach(var c in data.Values)
            {
                c.polish*=.94f; c.churn*=.982f; c.fresh*=.96f;
                c.Update();
            }
            Version++;
        }
        public void Debris(Piste r,float from,float to)
        {
            foreach(var t in Strip(r))
            {
                if(t.metres<from || t.metres>to) continue;
                var c=t.cell;
                float a=SmoothStep(0,1,(t.metres-from)/(to-from))*SmoothStep(0,1,(to-t.metres)/10);
                c.clearance++;
                c.fresh*=1-a;
                c.churn=Max(c.churn,a*(.78f+.19f*Sin(c.p.x*2+c.p.y)));
                c.polish*=1-.58f*a;
                c.Update();
            }
            Version++;
        }

        public void Till(Vector2 from,Vector2 to,Vector2 forward)
        {
            if((to-from).sqrMagnitude<.0000001f) return;
            int n=Max(1,CeilToInt(Dist(from,to)/.45f));
            for(int k=1;k<=n;k++)
            {
                var at=Vector2.Lerp(from,to,(float)k/n);
                int x=Index(at.x),z=Index(at.y);
                for(int j=z-5;j<=z+5;j++)
                    for(int i=x-5;i<=x+5;i++)
                    {
                        if(!data.TryGetValue(Key(i,j),out var c)) continue;
                        var offset=c.p-at;
                        if(Abs(Vector2.Dot(offset,forward))>.55f || Abs(Vector2.Dot(offset,Valley.Right(forward)))>Width*.5f+.24f)
                            continue;
                        c.clearance++;
                        c.churn=c.polish=0;
                        c.fresh=1;
                        c.Update();
                    }
            }
            Version++;
        }
        static float Dist(Vector2 a,Vector2 b) => Vector2.Distance(a,b);
        // Sort by cell for compact, deterministic binary saves. Store floats so rolling an
        // autosave never changes the small morning wear increments.
        public readonly struct Inspection
        {
            public readonly int moguls,ice,cord,bare;
            public readonly float worst;
            public readonly Vector2 point;
            public Inspection(int bumps,int icy,int combed,float exposed,int count,float metres,Vector2 location)
            {
                float unit=100f/Max(1,count);
                moguls=Valley.RoundCash(bumps*unit);
                ice=Valley.RoundCash(icy*unit);
                cord=Valley.RoundCash(combed*unit);
                bare=Valley.RoundCash(exposed*unit);
                worst=metres;
                point=location;
            }
        }
        public Inspection Inspect(Piste run)
        {
            int count=0,bumps=0,ice=0,combed=0;
            float bare=0,bad=0,where=run.path.distance*.5f;
            var point=run.Point;
            foreach(var entry in Strip(run))
            {
                var c=entry.cell;
                if(c.edge<.4f) continue;
                count++;
                if(c.rough>.23f) bumps++;
                if(c.icy>.22f) ice++;
                if(c.Ridges>.6f) combed++;
                bare+=c.bare;
                float score=c.rough+1.3f*c.icy+1.5f*c.bare+.36f*(1-c.Ridges);
                if(score>bad) { where=entry.metres; point=c.p; bad=score; }
            }
            return new Inspection(bumps,ice,combed,bare,count,where,point);
        }
        public string Pack()
        {
            var keys=new List<int>();
            foreach(var c in data.Values) if(c.churn!=0 || c.polish!=0 || c.fresh!=1) keys.Add(c.key);
            if(keys.Count==0) return "";
            keys.Sort();
            using var output=new MemoryStream();
            using(var zip=new DeflateStream(output,System.IO.Compression.CompressionLevel.Fastest,true))
            using(var w=new BinaryWriter(zip))
            {
                w.Write(keys.Count);
                foreach(int key in keys)
                {
                    var c=data[key];
                    w.Write(key); w.Write(c.churn); w.Write(c.polish); w.Write(c.fresh);
                }
            }
            return Convert.ToBase64String(output.ToArray());
        }
        public void Unpack(string saved)
        {
            if(string.IsNullOrEmpty(saved)) return;
            using var packed=new MemoryStream(Convert.FromBase64String(saved));
            using var zip=new DeflateStream(packed,CompressionMode.Decompress);
            using var input=new BinaryReader(zip);
            int n=input.ReadInt32(),prev=-1;
            if(n<0 || n>Count) throw new InvalidDataException("Snow field size");
            for(int i=0;i<n;i++)
            {
                int key=input.ReadInt32();
                if(key<=prev || !data.TryGetValue(key,out var c)) throw new InvalidDataException("Unknown snow cell");
                prev=key;
                c.churn=input.ReadSingle(); c.polish=input.ReadSingle(); c.fresh=input.ReadSingle();
                if(!(c.churn>=0 && c.churn<=1 && c.polish>=0 && c.polish<=1 && c.fresh>=0 && c.fresh<=1))
                    throw new InvalidDataException("Snow value outside range");
                c.Update();
            }
            Version++;
        }
    }
}
