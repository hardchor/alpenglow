using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Bounded, cosmetic history. The packed wear field remains the authority
    // for friction, depth and grooming. Do not copy decorative cuts into saves.
    public sealed partial class Snowpack
    {
        public readonly struct Track
        {
            public readonly Vector2 from,to;
            public readonly bool board;
            readonly Cell owner;
            readonly int cleared,buried;
            public Track(Vector2 a,Vector2 b,bool single,Cell c,int snow)
            {
                from=a; to=b; board=single;
                owner=c; cleared=c.clearance; buried=snow;
            }
            public bool Visible(Snowpack field)=>field.covered-buried<3 && owner.clearance==cleared && owner.bare<.42f && field.At(to)==owner;
        }
        public sealed class Tracks
        {
            public readonly Track[] marks=new Track[96];
            public int Count {get; private set;}
            int next;
            public void Add(Track mark)
            {
                marks[next]=mark;
                next=(next+1)%marks.Length;
                Count=Min(Count+1,marks.Length);
            }
        }
        readonly Dictionary<Vector2Int,Tracks> traces=new();
        int covered;
        public static Vector2Int Block(Vector2 p)=>new(FloorToInt(p.x/16),FloorToInt(p.y/16));
        public Tracks Prints(Vector2Int id)=>traces.GetValueOrDefault(id);
        internal void LeaveTracks(Visitor rider)
        {
            var trail=rider.trail;
            if(trail.Count<2 || trail[0].start) return;
            var point=trail[0].at;
            if(At(point) is not Cell c) return;
            var key=Block(point);
            if(!traces.TryGetValue(key,out var block)) traces[key]=block=new Tracks();
            block.Add(new Track(trail[1].at,point,rider.board,c,covered));
        }
    }
}
