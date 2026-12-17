using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Match the Table_L/R and Door sockets in the imported hospitality assemblies.
    // Unity mirrors X, so the first table in the source is on positive local X.
    public static class Terraces
    {
        public const float Bench=.61f, HalfRow=3.2f;
        // Place the same furniture between the rear shop entrances. The
        // imported forward pair lies on the return line from lunch to the piste.
        public static Vector2 PublicBench(Building plaza,int side,out Vector2 normal)
        {
            normal=Valley.Forward(plaza.yaw+142*side);
            return plaza.pos+normal*7.13f;
        }

        // The large, horizontal cap would clip through the individually fitted stones.
        // Leave the vertical rim and fill the joints with the subdivided paving below.
        public static int PrepareSquare(Mesh mesh,Matrix4x4 local,Vector3[] vertices)
        {
            var rim=new bool[vertices.Length];
            var y=new float[vertices.Length];
            var seat=new bool[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                var p=local.MultiplyPoint3x4(vertices[i]);
                rim[i]=Abs(p.x*p.x+p.z*p.z-9.12f*9.12f)<.0365f;
                y[i]=p.y;
                // Two integrated benches at ±1.055 radians, 7.29 m from
                // the compass. Only paving overlaps their footprint.
                float x=Abs(p.x);
                float r=x*Sin(1.055f)+p.z*Cos(1.055f);
                // The close models have joints along the 7.44 m ring.
                // The distant stones are a single surface at 122 mm.
                bool stone=Abs(p.y-.122f)<.0001f ||
                    p.y>=.08f && p.y<=.15f && Abs(Sqrt(x*x+p.z*p.z)-7.44f)<.011f;
                seat[i]=!stone && r>6.85f && r<7.85f && Abs(x*Cos(1.055f)-p.z*Sin(1.055f))<1.71f;
            }
            var indices=mesh.triangles;
            int k=0,removed=0;
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if(seat[a] || seat[b] || seat[c]) { removed++; continue; }
                if(rim[a] && rim[b] && rim[c] && Abs(y[a]-y[b])<.001f && Abs(y[a]-y[c])<.001f) continue;
                indices[k++]=a; indices[k++]=b; indices[k++]=c;
            }
            if(k!=indices.Length) mesh.SetTriangles(indices,0,k,0,false);
            return removed;
        }

        public static bool Dining(string name)
            => name.StartsWith("Cafe_V",StringComparison.Ordinal) || name.StartsWith("ApresBar_V",StringComparison.Ordinal)
            || name.StartsWith("Restaurant_V",StringComparison.Ordinal) || name.StartsWith("PlazaCafe_V",StringComparison.Ordinal)
            || name.StartsWith("PlazaApresBar_V",StringComparison.Ordinal) || name.StartsWith("PlazaRestaurant_V",StringComparison.Ordinal);

        // A rigid deck and all its occupants must share one height, even across a steep bank.
        public static float Floor(Valley map,Vector2 point,Vector2 forward,bool deck)
        {
            float height=map.Height(point);
            if(!deck) return height;
            height+=.12f;
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    height=Max(height,map.Height(Valley.Local(point,forward,i*1.86f,j*1.66f))+.059f);
            return height;
        }

        public static Vector3 Seat(Valley map,Building b,int index)
        {
            var point=b.Seat(index);
            var centre=b.Table(index);
            return new Vector3(point.x,Floor(map,centre,b.Forward,b.plaza!=0)+Bench,point.y);
        }
        public static float Base(Valley map,Building b)
        {
            float baseY=map.Height(b.pos);
            if(b.plaza!=0) baseY=Max(baseY,map.Height(b.Local(0,b.spec.size*.72f+1.3f)));
            if(b.spec.Food)
            {
                // Both rows move with the ground. Raise the adjoining chalet when the
                // uphill table would intersect the eaves or the entrance canopy.
                for(int i=0;i<2;i++)
                    baseY=Max(baseY,Floor(map,b.Table(i),b.Forward,b.plaza!=0)-.30f);
            }
            return baseY;
        }

        // Find the two matching sets as consecutive runs of complete triangles.
        // The distant restaurant appends a round sign after the furniture. Leave
        // it attached to the wall, even when the terrace moves down the slope.
        public static byte[] Groups(Mesh mesh,Matrix4x4 local,float front,bool deck)
        {
            var points=mesh.vertices;
            for(int i=0;i<points.Length;i++) points[i]=local.MultiplyPoint3x4(points[i]);
            var ids=mesh.triangles;
            var group=new byte[points.Length];
            void Mark(int first,int last,byte g)
            {
                for(int i=first;i<last;i++)
                {
                    int vertex=ids[i];
                    if(group[vertex]!=0 && group[vertex]!=g)
                        throw new InvalidOperationException(mesh.name+"  joined terrace vertices");
                    group[vertex]=g;
                }
            }
            bool InSet(int index,float x)
            {
                var p=points[ids[index]];
                return Abs(p.x-x)<=2.16f && Abs(p.z-front-3)<=2.16f && p.y<=4.1f;
            }
            bool Triangle(int end,float x)
                => InSet(end-1,x) && InSet(end-2,x) && InSet(end-3,x);
            int end=ids.Length;
            while(end>=3 && !Triangle(end,-HalfRow)) end-=3;
            int table=0;
            for(int row=2;row>=1;row--)
            {
                float x=row==2?-HalfRow:HalfRow;
                int start=end;
                while(start>=3 && Triangle(start,x)) start-=3;
                if(row==2) table=end-start;
                if(table==0 || end-start!=table)
                    throw new InvalidOperationException(mesh.name+"  table group sizes "+(end-start)+" and "+table);
                Mark(start,end,(byte)row);
                end=start;
            }
            if(deck)
            {
                int begin=0,stop=0,at=0;
                for(int j=0;j<end;j++)
                {
                    var p=points[ids[j]];
                    float z=p.z-front;
                    if(z<.14f || z>3.46f || Abs(p.x)>1.68f || p.y>.27f || p.y< -1.65f) at=j+1;
                    if(j-at+1>stop-begin) {begin=at;stop=j+1;}
                }
                begin=(begin+2)/3*3; stop=stop/3*3;
                if(begin>=stop || (stop-begin)%12!=0) throw new InvalidOperationException(mesh.name+"  steps "+(stop-begin));
                int span=(stop-begin)/4;
                for(int i=0;i<4;i++) Mark(begin+i*span,begin+(i+1)*span,(byte)(3+i));
            }
            return group;
        }
    }
}
