using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One instance per placement, never per submesh. Keep both halves of a mechanical
    // assembly and the matching shadow on the same pair of detail levels.
    public sealed class ModelDetail
    {
        float[] bands;
        float last;
        public int Current { get; private set; }=-1;
        public int Previous { get; private set; }=-1;
        public float Mix { get; private set; }=1;
        public static float Project(float diameter,float scale,Vector3 centre,Vector3 eye,Vector3 forward)
            => diameter*scale/Max(.25f,Vector3.Dot(centre-eye,forward));

        public static int Select(float[] heights,float fraction,int current=-1)
        {
            for(int i=0;i<heights.Length-1;i++)
            {
                float bias=current<0?1:current<=i?.88f:1.12f;
                if(fraction>=heights[i]*bias) return i;
            }
            return heights.Length-1;
        }
        public void Update(float[] heights,float fraction,float now,int limit=int.MaxValue)
        {
            float delta=now-last;
            last=now;
            if(heights!=bands || delta>.6f || delta<0 || Current>limit || Previous>limit)
            {
                bands=heights;
                Current=Min(limit,Select(heights,fraction));
                Previous=-1;
                Mix=1;
                return;
            }
            int target=Min(limit,Select(heights,fraction,Current));
            if(target==Previous)
            {
                (Current,Previous)=(Previous,Current);
                Mix=1-Mix;
            }
            else if(target!=Current && Previous<0)
            {
                Previous=Current;
                Current=target;
                Mix=0;
            }
            if(Previous<0) return;
            Mix=Min(1,Mix+Min(.055f,delta)/.205f);
            if(Mix>=1) Previous=-1;
        }
    }
}
