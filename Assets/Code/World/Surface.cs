using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        static Vector2Int Block(Snowpack.Cell cell)
        {
            const int edge=64;
            return new Vector2Int((cell.key%4096)/edge,(cell.key/4096)/edge);
        }

        sealed class SnowTile
        {
            public Mesh mesh;
            public GameObject obj;
            public Snowpack.Cell[] cells;
            public Vector3[] basePositions,positions;
            public Color32[] colors;
            public Vector2[] lanes;
            public Bounds bounds;
            public Vector2Int block;
            public readonly List<(int index,uint hash)> clumps=new();
            public int version=-1;
            public void Update(int current)
            {
                if(version==current) return;
                bool shape=version<0, surface=shape;
                version=current;
                clumps.Clear();
                for(int i=0;i<cells.Length;i++)
                {
                    var c=cells[i];
                    var p=basePositions[i];
                    p.y+=c.Rise;
                    if(Abs(positions[i].y-p.y)>.002f) shape=true;
                    positions[i]=p;
                    var color=new Color32((byte)(255*c.Ridges),(byte)(255*c.icy),(byte)(255*c.rough),(byte)(255*c.bare));
                    if(!surface && !colors[i].Equals(color)) surface=true;
                    colors[i]=color;
                    // Triangles share vertices across a tile boundary. Only
                    // the owning tile plants this cell, even at a junction.
                    if(c.bare>.55f && c.edge>0 && Block(c)==block)
                    {
                        uint key=(uint)c.key;
                        uint hash=unchecked((key^(key>>11))*0x51ed270bu);
                        if(hash%13==0 || hash%7<=2) clumps.Add((i,hash));
                    }
                }
                if(shape) { mesh.vertices=positions; mesh.RecalculateNormals(); }
                if(surface) mesh.colors32=colors;
            }
        }

        Snowpack pack;
        int tileShape=-1;
        readonly List<SnowTile> tiles=new();
        float lastSnowUpdate;
        void DisposeSurface()
        {
            foreach(var tile in tiles)
            {
                if(tile.mesh) Object.Destroy(tile.mesh);
                if(tile.obj) Object.Destroy(tile.obj);
            }
            tiles.Clear();
        }
        void Surface(Season g)
        {
            if(pack==g.snow && tileShape==g.snow.Shape) return;
            DisposeSurface();
            pack=g.snow;
            tileShape=pack.Shape;
            var chunks=new Dictionary<Vector2Int,List<Snowpack.Cell>>();
            foreach(var cell in pack.Cells)
            {
                var coord=Block(cell);
                if(!chunks.TryGetValue(coord,out var list)) chunks.Add(coord,list=new List<Snowpack.Cell>());
                list.Add(cell);
            }
            var verts=new List<Snowpack.Cell>();
            var triangles=new List<int>();
            var indexes=new Dictionary<int,int>();
            int AddCell(Snowpack.Cell c)
            {
                if(indexes.TryGetValue(c.key,out int i)) return i;
                int next=verts.Count;
                indexes.Add(c.key,next);
                verts.Add(c);
                return next;
            }
            foreach(var (coord,block) in chunks)
            {
                verts.Clear(); triangles.Clear(); indexes.Clear();
                foreach(var c in block)
                {
                    var b=pack.At(c.p+Vector2.right*Snowpack.Spacing);
                    var d=pack.At(c.p+Vector2.down*Snowpack.Spacing);
                    var e=pack.At(c.p+new Vector2(1,-1)*Snowpack.Spacing);
                    if(e==null) continue;
                    if(b!=null) { triangles.Add(AddCell(c)); triangles.Add(AddCell(b)); triangles.Add(AddCell(e)); }
                    if(d!=null) { triangles.Add(AddCell(c)); triangles.Add(AddCell(e)); triangles.Add(AddCell(d)); }
                }
                if(triangles.Count==0) continue;
                int n=verts.Count;
                var tile=new SnowTile{
                    block=coord,
                    mesh=new Mesh{name="Piste snow"},cells=verts.ToArray(),colors=new Color32[n],lanes=new Vector2[n],
                    basePositions=new Vector3[n],positions=new Vector3[n]
                };
                for(int i=0;i<n;i++)
                {
                    var c=tile.cells[i];
                    tile.lanes[i]=new Vector2(c.lane.x,c.inset);
                    tile.basePositions[i]=map.Ground(c.p,Snowpack.Skin);
                }
                var mesh=tile.mesh;
                mesh.MarkDynamic();
                mesh.vertices=tile.basePositions;
                mesh.SetTriangles(triangles,0);
                mesh.uv=tile.lanes;
                tile.Update(pack.Version);
                tile.bounds=mesh.bounds;
                tile.bounds.Expand(1.9f);
                mesh.bounds=tile.bounds;
                tile.obj=MeshObject(mesh,snow,false);
                tiles.Add(tile);
            }
        }
        void RefreshSnow()
        {
            bool refresh=Time.unscaledTime>=lastSnowUpdate;
            if(refresh) lastSnowUpdate=Time.unscaledTime+.086f;
            float limit=Clamp(camera.pixelHeight*.076f,21,75);
            var from=camera.transform.position;
            foreach(var tile in tiles)
            {
                bool update=refresh && tile.version!=pack.Version;
                if(!update && tile.clumps.Count==0) continue;
                if(!models.Visible(tile.bounds.center,tile.bounds.extents.magnitude)) continue;
                if(update) tile.Update(pack.Version);
                if(tile.clumps.Count==0 || tile.bounds.SqrDistance(from)>limit*limit) continue;
                foreach(var (index,hash) in tile.clumps)
                {
                    var at=tile.positions[index];
                    float distance=Vector3.Distance(at,from);
                    if(distance>=limit || !models.Visible(at,.6f)) continue;
                    var cell=tile.cells[index];
                    float scale=SmoothStep(0,1,(cell.bare-.45f)*2)*SmoothStep(0,1,(limit-distance)/(.63f*limit));
                    if(scale<.01f) continue;
                    string kind=hash%13==0?"SlateChip":(hash&32)!=0?"DryGrass":"Grass";
                    float yaw=hash%71*.14f*Rad2Deg;
                    var pose=kind=="SlateChip"?Slope(cell.p,Valley.Forward(yaw)):Quaternion.Euler(0,yaw,0);
                    models.Put(kind,at,pose,scale,owner:cell);
                }
            }
        }
    }
}
