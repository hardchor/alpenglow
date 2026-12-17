using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One survey and one clearing rule for both the standing trees and the
    // free-ski collision check. Only index the survey when leaving the piste.
    public sealed partial class Valley
    {
        float[] forest;
        Dictionary<Vector2Int,List<Vector2>> forestGrid;
        internal float[] ForestSurvey()
        {
            if(forest!=null) return forest;
            var bytes=Resources.Load<TextAsset>("Firs").bytes;
            forest=new float[bytes.Length/4];
            System.Buffer.BlockCopy(bytes,0,forest,0,bytes.Length);
            return forest;
        }
        internal bool Trunk(Season game,Vector2 point)
        {
            static Vector2Int Key(Vector2 p)=>new(FloorToInt(p.x/6),FloorToInt(p.y/6));
            if(forestGrid==null)
            {
                forestGrid=new();
                var f=ForestSurvey();
                for(int i=0;i<f.Length;i+=4)
                {
                    var p=new Vector2(f[i],f[i+1]);
                    if(!forestGrid.TryGetValue(Key(p),out var group)) forestGrid[Key(p)]=group=new();
                    group.Add(p);
                }
            }
            var bin=Key(point);
            for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                    if(forestGrid.TryGetValue(bin+new Vector2Int(x,y),out var group))
                        foreach(var p in group)
                            if((point-p).sqrMagnitude<1.1f && game.TreeStanding(p)) return true;
            return false;
        }
    }

    public sealed partial class Season
    {
        internal bool TreeStanding(Vector2 pos)
        {
            foreach(var r in s.runs)
            {
                float limit=r.width*.5f+3;
                if(r.path.Near(pos,limit) && r.path.Closest(pos).gap<limit) return false;
            }
            foreach(var l in s.lifts)
                if(l.cable.CableDistance(pos)<7 || l.cable.Footprint(pos)<5 || Vector2.Distance(pos,l.top)<12)
                    return false;
            foreach(var b in s.buildings)
                if((pos-b.pos).sqrMagnitude<(b.spec.size+3)*(b.spec.size+3)) return false;
            return true;
        }

        public bool GladeBlocked(Vector2 point)
        {
            if(!map.Inside(point) || !GateSpace(point,1) || map.Trunk(this,point)) return true;
            foreach(var h in map.village)
                if((point-h.at).sqrMagnitude<(h.radius+1)*(h.radius+1)) return true;
            return Abs(map.Offset(point))<10;
        }
    }
}
