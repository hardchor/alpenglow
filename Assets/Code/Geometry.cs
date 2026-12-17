using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Snow, deep pine and signal orange. Small shapes share one vertex-colour material.
    internal class Geometry
    {
        public const int Ink = 0x213753, Snow = 0xf5fbff, Orange = 0xff532e, Glass = 0x427391;
        // Snowlight is opaque. Use the spare alpha channel to give the
        // retaining walls stone joints without splitting each town into batches.
        public const int Masonry = 1 << 24;
        readonly List<Vector3> vertices = new();
        readonly List<int> indices = new();
        readonly List<Color32> colors = new();
        readonly Dictionary<int, Color32> palette = new();
        public int Count => vertices.Count;

        private Color32 Paint(int hex)
        {
            if (palette.TryGetValue(hex, out var c)) return c;
            Color srgb = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
            if ((hex & Masonry) != 0) srgb.a = 0;
            palette.Add(hex, srgb.linear);
            return palette[hex];
        }

        public int Add(Vector3 p, int color)
        {
            vertices.Add(p);
            colors.Add(Paint(color));
            return vertices.Count - 1;
        }

        public void Face(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
        {
            int n = Add(a, color);
            Add(b, color); Add(c, color); Add(d, color);
            Face(n,n+1,n+2);
            Face(n,n+2,n+3);
        }

        public void Box(Vector3 p, Vector3 size, int color, Quaternion q = default)
        {
            if (q.w == 0 && q.x == 0 && q.y == 0 && q.z == 0) q = Quaternion.identity;
            var x = q * Vector3.right * (size.x*.5f);
            var y = q * Vector3.up * (size.y*.5f);
            var z = q * Vector3.forward * (size.z*.5f);
            Quad(p-y-x-z,p-y-x+z,p+y-x+z,p+y-x-z,color);
            Quad(p-y+x+z,p-y+x-z,p+y+x-z,p+y+x+z,color);
            Quad(p-y+x-z,p-y-x-z,p+y-x-z,p+y+x-z,color);
            Quad(p-y-x+z,p-y+x+z,p+y+x+z,p+y-x+z,color);
            Quad(p+y-x-z,p+y-x+z,p+y+x+z,p+y+x-z,color);
            Quad(p-y-x-z,p-y+x-z,p-y+x+z,p-y-x+z,color);
        }

        public void Bar(Vector3 a, Vector3 b, float w, int color)
        {
            var dir = b - a;
            if (dir.sqrMagnitude < .000001f) return;
            Box((a+b)*.5f, new(w,w,dir.magnitude), color, Quaternion.FromToRotation(Vector3.forward,dir.normalized));
        }

        public void Cone(Vector3 p, float radius, float height, int color, int sides = 6)
        {
            int tip = Add(p + Vector3.up * height, color);
            for (int j = 0; j < sides; j++)
            {
                float a = 2*PI*j/sides;
                Add(p + new Vector3(Sin(a),0,Cos(a)) * radius,color);
                Face(tip,tip+1+j,tip+1+(j+1)%sides);
            }
        }

        public void Ellipsoid(Vector3 p, Vector3 radius, int color, Quaternion q)
        {
            // Share rings at 45 degrees and the equator for smooth snow normals.
            const int sides=8;
            var x=q*Vector3.right*radius.x;
            var y=q*Vector3.up*radius.y;
            var z=q*Vector3.forward*radius.z;
            int top=Add(p+y,color), bottom=Add(p-y,color);
            for(int j=0;j<sides;j++)
            {
                float a=j*(2*PI/sides);
                var edge=Sin(a)*x+Cos(a)*z;
                int u=Add(p+.7071f*(edge+y),color);
                Add(p+edge,color);
                Add(p+.7071f*(edge-y),color);
                int v=bottom+1+3*((j+1)%sides);
                Face(top,u,v);
                Face(bottom,v+2,u+2);
                for(int k=0;k<2;k++)
                {
                    Face(u+k,u+k+1,v+k);
                    Face(v+k,u+k+1,v+k+1);
                }
            }
        }

        public void Clear()
        {
            vertices.Clear();
            indices.Clear();
            colors.Clear();
        }

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            Apply(mesh);
            return mesh;
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
