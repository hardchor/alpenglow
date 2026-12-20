using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Valley
    {
        // Earthworks belong to one resort. Share the immutable survey and its route
        // definitions, and copy just the elevation grid when a cable changes.
        internal Valley Grade(IReadOnlyList<Lift> lifts)
        {
            if(lifts.Count==0) return this;
            var ground=(Valley)MemberwiseClone();
            ground.terrain=(float[])terrain.Clone();
            int nx=2*halfX/cell,nz=2*halfZ/cell;
            var closest=new Dictionary<int,float>();
            void Platform(Route q,bool summit)
            {
                var centre=summit?q.top:q.bottom;
                var side=Right(q.Uphill);
                float y=q.Foundation(summit);
                int col=RoundToInt((centre.x+halfX)/cell),row=RoundToInt((halfZ-centre.y)/cell);
                const float taper=10;
                // Include every vertex belonging to a triangle that crosses the deck.
                // Keep the outside edge of the road and the river on their survey.
                float guard=cell*Sqrt(2);
                int reach=CeilToInt((7+guard+taper)/cell)+1;
                for(int j=Max(0,row-reach);j<=Min(nz,row+reach);j++)
                    for(int i=Max(0,col-reach);i<=Min(nx,col+reach);i++)
                    {
                        var point=new Vector2(i*cell-halfX,halfZ-j*cell);
                        float offset=Offset(point);
                        if(offset>-10 && offset<21) continue;
                        var r=point-centre;
                        float x=Abs(Vector2.Dot(r,side));
                        float z=Vector2.Dot(r,q.Uphill);
                        float dx=Max(0,x-4.19f);
                        float dz=Max(0,Abs(z)-(summit?5.42f:4.22f));
                        float d=Sqrt(dx*dx+dz*dz);
                        if(d>=taper+guard) continue;
                        int k=j*(nx+1)+i;
                        if(closest.TryGetValue(k,out float prior) && prior<=d) continue;
                        closest[k]=d;
                        ground.terrain[k]=Lerp(y,terrain[k],SmoothStep(0,1,(d-guard)/taper));
                    }
            }
            foreach(var l in lifts)
            {
                var q=l.cable;
                if(q.SurfaceLift)
                {
                    // Align the terrain triangles under both skis and across the belt.
                    // Feather the cut into untouched snow outside the right of way.
                    var lo=Vector2.Min(q.bottom,q.top)-Vector2.one*15;
                    var hi=Vector2.Max(q.bottom,q.top)+Vector2.one*15;
                    for(int j=Max(0,FloorToInt((halfZ-hi.y)/cell));j<=Min(nz,CeilToInt((halfZ-lo.y)/cell));j++)
                    for(int i=Max(0,FloorToInt((halfX+lo.x)/cell));i<=Min(nx,CeilToInt((halfX+hi.x)/cell));i++)
                    {
                        var point=new Vector2(i*cell-halfX,halfZ-j*cell);
                        float d=q.CableDistance(point);
                        if(d>=14 || Reserved(point,0)) continue;
                        int k=j*(nx+1)+i;
                        if(closest.TryGetValue(k,out float prior) && prior<=d) continue;
                        closest[k]=d;
                        ground.terrain[k]=Lerp(q.BedHeight(-q.Pen(point).y),terrain[k],SmoothStep(0,1,(d-6.6f)/7.4f));
                    }
                    continue;
                }
                Platform(l.cable,false);
                Platform(l.cable,true);
            }
            return ground;
        }

        internal bool DifferentHeights(Valley other,int col,int row,int width,int height)
        {
            int stride=2*halfX/cell+1;
            for(int j=row;j<=row+height;j++)
                for(int i=j*stride+col,end=i+width;i<=end;i++)
                    if(terrain[i]!=other.terrain[i]) return true;
            return false;
        }
    }

    public sealed partial class Season
    {
        readonly List<Lift> sites=new();
        public Valley Terrain {get; private set;}
        void FitStations()
        {
            bool changed=Terrain==null || s.lifts.Count!=sites.Count;
            for(int i=0;!changed && i<sites.Count;i++) changed=sites[i]!=s.lifts[i];
            if(!changed) return;
            Terrain=map.Grade(s.lifts);
            foreach(var l in s.lifts) l.cable=l.cable.FitCable(Terrain);
            snow.SetGround(Terrain);
            sites.Clear();
            sites.AddRange(s.lifts);
        }
    }
}
