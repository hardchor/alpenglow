using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    // Deform copies of the imported meshes. Most of the resort, including all distant
    // vehicles and unmodified pieces of the near assemblies, remains instanced.
    internal sealed partial class ModelBank
    {
        readonly Dictionary<(Batch,Matrix4x4),Batch> fitted=new();
        readonly Dictionary<(Batch,int),Belt> belts=new();
        readonly List<Batch> custom=new();
        readonly Dictionary<(Batch,RaceFrame),Batch> courseMeshes=new();

        public void ClearCourse()
        {
            foreach(var item in courseMeshes.Values)
            {
                batches.Remove(item);
                custom.Remove(item);
                Object.Destroy(item.mesh);
            }
            courseMeshes.Clear();
        }
        Batch OnCourse(Piece piece,RaceFrame frame)
        {
            var key=(piece.batch,frame);
            if(courseMeshes.TryGetValue(key,out var ready)) return ready;
            var batch=Copy(piece.batch);
            var vertices=batch.mesh.vertices;
            var inverse=piece.local.inverse;
            for(int i=0;i<vertices.Length;i++)
                vertices[i]=inverse.MultiplyPoint3x4(frame.Fit(piece.local.MultiplyPoint3x4(vertices[i])));
            batch.mesh.vertices=vertices;
            batch.mesh.RecalculateBounds();
            batch.mesh.UploadMeshData(true);
            courseMeshes.Add(key,batch);
            return batch;
        }
        Valley valley;
        public void SetGround(Valley value) => valley=value;

        public void ClearFittings()
        {
            foreach(var item in custom)
            {
                batches.Remove(item);
                Object.Destroy(item.mesh);
            }
            custom.Clear();
            courseMeshes.Clear();
            belts.Clear();
            fitted.Clear();
        }
        Batch Copy(Batch source)
        {
            var batch=new Batch {mesh=Object.Instantiate(source.mesh),material=source.material,sub=source.sub};
            batches.Add(batch); custom.Add(batch);
            return batch;
        }
        float[] TerraceOffsets(Piece piece,Matrix4x4 pose)
        {
            var o=pose.MultiplyPoint3x4(Vector3.zero);
            var point=new Vector2(o.x,o.z);
            var up=pose.MultiplyVector(Vector3.forward);
            var heading=new Vector2(up.x,up.z).normalized;
            var offsets=new float[7];
            for(int i=1;i<=2;i++)
            {
                var place=Valley.Local(point,heading,i==1?Terraces.HalfRow:-Terraces.HalfRow,piece.front+3);
                float y=Terraces.Floor(valley,place,heading,piece.plaza);
                offsets[i]=y-o.y-(piece.plaza?.12f:0);
            }
            if(piece.plaza)
            {
                float foot=valley.Height(point+heading*(piece.front+3.45f));
                float rise=Max(.12f,o.y-foot+.19f);
                for(int i=0;i<4;i++) offsets[3+i]=(.19f-rise)*i/4;
            }
            piece.groups??=Terraces.Groups(piece.batch.mesh,piece.local,piece.front,piece.plaza);
            return offsets;
        }

        Batch Fit(Piece piece,Matrix4x4 pose,float extra,float grade)
        {
            var key=(piece.batch,pose);
            if(fitted.TryGetValue(key,out var existing)) return existing;
            var batch=Copy(piece.batch);
            var positions=batch.mesh.vertices;
            var toWorld=pose*piece.local;
            var fromWorld=toWorld.inverse;
            var origin=pose.MultiplyPoint3x4(Vector3.zero);
            var shifts=piece.part==Part.Tables?TerraceOffsets(piece,pose):null;
            bool paving=piece.part==Part.Paving;
            if(paving && piece.plaza) Terraces.PrepareSquare(batch.mesh,piece.local,positions);
            for(int i=0;i<positions.Length;i++)
            {
                var point=toWorld.MultiplyPoint3x4(positions[i]);
                if(shifts!=null)
                {
                    if(piece.groups[i]==0) continue;
                    point.y+=shifts[piece.groups[i]];
                }
                else if(paving || piece.part==Part.Pen)
                    point.y+=valley.Height(new Vector2(point.x,point.z))-origin.y;
                else
                {
                    point.y+=extra*Clamp01((point.y-origin.y-2.36f)/4.86f);
                    // Tilt just the bearing blocks and twin rails, leaving the
                    // mast, crosshead, walkway and ladder plumb.
                    var local=piece.local.MultiplyPoint3x4(positions[i]);
                    if(Abs(local.x)>2.2f && Abs(local.x)<3.15f && local.y>9.89f &&
                        local.y<10.35f && Abs(local.z)<1.18f)
                        point.y+=local.z*grade;
                }
                positions[i]=fromWorld.MultiplyPoint3x4(point);
            }
            batch.mesh.vertices=positions;
            batch.mesh.RecalculateBounds();
            batch.mesh.UploadMeshData(true);
            fitted.Add(key,batch);
            return batch;
        }
        Batch Track(Piece piece,WorkOrder job,int lod)
        {
            var key=(piece.batch,job.run);
            if(!belts.TryGetValue(key,out var belt))
            {
                belt=new Belt(Copy(piece.batch),piece.local,piece.pivot,lod);
                belts.Add(key,belt);
            }
            belt.Rotate(job.travel+piece.pivot.x*job.steer);
            return belt.batch;
        }
        // Dimensions and shoe pitch from AG 660. The imported belts include the axle,
        // wheels and track in one piece. Only the full-width ribs encircle the wheel.
        sealed class Belt
        {
            const float Span=1.665f,Axle=.556f;
            readonly float radius,half;
            public readonly Batch batch;
            readonly Vector3[] vertices,normals;
            readonly Matrix4x4 inverse;
            readonly Vector3 pivot;
            readonly List<Shoe> shoes=new();
            float last=float.NaN;
            readonly struct Joint
            {
                public readonly float y,z,c,s;
                public Joint(float d,float radius,float half)
                {
                    d=Repeat(d,2*half);
                    float sign=d<half?1:-1;
                    d%=half;
                    float a=Max(0,d-2*Span)/radius;
                    c=sign*Cos(a); s=sign*Sin(a);
                    y=Axle+radius*c;
                    z=sign*Min(Span,d-Span)+radius*s;
                }
            }
            sealed class Shoe
            {
                public Joint from;
                public float distance;
                public readonly List<(int index,Vector3 position,Vector3 normal)> points=new();
            }
            float Distance(float y,float z,int lod)
            {
                if(lod==1)
                {
                    float centre=Round((z+1.59f)*11/3.18f)*3.18f/11-1.59f;
                    return y>0?Span+centre:half+Span-centre;
                }
                float d=z>Span?2*Span+Atan2(z-Span,y)*radius:z< -Span?2*half+Atan2(z+Span,y)*radius:
                    y>0?Span+z:half+Span-z;
                float pitch=2*half/56;
                return (Floor(d/pitch)+.5f)*pitch;
            }
            public Belt(Batch copy,Matrix4x4 local,Vector3 pivot,int lod)
            {
                batch=copy; this.pivot=pivot; inverse=local.inverse;
                radius=lod==0?.453f:.475f; half=2*Span+PI*radius;
                vertices=batch.mesh.vertices; normals=batch.mesh.normals;
                var lookup=new Dictionary<float,Shoe>();
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=local.MultiplyPoint3x4(vertices[i])-pivot;
                    if(Abs(p.x)<.78f) continue;
                    float d=Distance(p.y-Axle,p.z,lod);
                    if(!lookup.TryGetValue(d,out var shoe))
                    {
                        shoe=new Shoe{distance=d,from=new Joint(d,radius,half)};
                        lookup.Add(d,shoe); shoes.Add(shoe);
                    }
                    var n=local.MultiplyVector(normals[i]).normalized;
                    shoe.points.Add((i,p-new Vector3(0,shoe.from.y,shoe.from.z),n));
                }
                if(shoes.Count<12) throw new System.InvalidOperationException("AG 660 track shoe layout changed");
                batch.mesh.MarkDynamic();
            }
            public void Rotate(float metres)
            {
                if(metres==last) return;
                last=metres;
                foreach(var shoe in shoes)
                {
                    var a=shoe.from;
                    var b=new Joint(shoe.distance+metres,radius,half);
                    float c=b.c*a.c+b.s*a.s,s=b.s*a.c-b.c*a.s;
                    foreach(var (i,p,n) in shoe.points)
                    {
                        vertices[i]=inverse.MultiplyPoint3x4(pivot+new Vector3(p.x,b.y+c*p.y-s*p.z,b.z+s*p.y+c*p.z));
                        normals[i]=inverse.MultiplyVector(new Vector3(n.x,c*n.y-s*n.z,s*n.y+c*n.z)).normalized;
                    }
                }
                batch.mesh.SetVertices(vertices,0,vertices.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                batch.mesh.SetNormals(normals);
            }
        }
    }
}
