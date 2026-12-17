using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Dimensions come from the chalet base and vestibule in Tools/High/village.py.
    // X is mirrored in the Unity exports. Distances below are local to the chalet.
    public sealed class ChaletEntry
    {
        public const float Sill=5.63f, End=11, Half=1.28f, Landing=.118f;
        readonly Valley map;
        readonly Quaternion rotation;
        readonly float scale;
        public readonly Vector3 origin;
        public readonly Matrix4x4 garden;
        public readonly float footing, rise, tread;
        public readonly int steps;
        public readonly string prop;
        public readonly Matrix4x4 propPose;

        public ChaletEntry(Valley map,Chalet house)
        {
            this.map=map;
            rotation=Quaternion.Euler(0,house.yaw,0);
            scale=house.scale;
            origin=map.Ground(house.at);
            float length=house.church?14:End;
            float left=Ground(-1.55f,length),right=Ground(1.55f,length);
            var slope=Matrix4x4.TRS(origin,rotation,Vector3.one*scale);
            slope.m10=(Ground(4,6)-Ground(-4,6))/8;
            slope.m12=Ground(0,length)/length;
            garden=slope;
            if(house.church || Min(left,right)>-.24f*scale) return;

            // Below the last original door step, build down to the high side
            // of the snow. The final stone tapers into the snow on both sides.
            float drop=Landing*scale-Max(Ground(-Half,End),Ground(Half,End))-.05f;
            steps=Max(1,CeilToInt(drop/.19f));
            rise=drop/steps;
            tread=(End-Sill)/steps;
            footing=Min(Ground(-5.48f,4.26f),Ground(5.48f,4.26f))-.24f;

            // Reuse the standalone pieces of the same garden. The snowman
            // and tree stay vertical, the fence follows the grade across its posts.
            if(house.style==0)
            {
                prop="Snowman";
                propPose=At(-4,6,.035f);
            }
            else if(house.style==1 || house.style==3)
            {
                prop="TimberFence";
                const float centre=-4.18f,span=2.08f;
                float a=Ground(centre-span,6),b=Ground(centre+span,6);
                var fence=Matrix4x4.TRS(Point(centre,(a+b)*.5f-.09f,6),rotation,
                    new Vector3(span/4.5f,1.22f/1.42f,1)*scale);
                fence.m10=(b-a)/9;
                propPose=fence;
            }
            else if(house.style==2 || house.style==5)
            {
                prop="GardenSpruce";
                propPose=At(4,6.25f,-.15f);
            }
        }

        // Vertical offsets are in metres relative to the chalet origin.
        public Vector3 Point(float x,float y,float z) => origin+rotation*new Vector3(x*scale,y,z*scale);
        public float Ground(float x,float z)
        {
            var p=Point(x,0,z);
            return map.Height(new Vector2(p.x,p.z))-origin.y;
        }
        Matrix4x4 At(float x,float z,float lift) =>
            Matrix4x4.TRS(Point(x,Ground(x,z)+lift,z),rotation,Vector3.one*scale);

        public float Level(int i) => Landing*scale-i*rise;
        public float Base(float z) => Min(Ground(-Half,z),Ground(Half,z))-.24f;

        internal void Masonry(Geometry m)
        {
            const int stone=Geometry.Masonry | 0x83808a, wood=0x82452e;
            void Block(float x,float z,float wide,float depth,float bottom,float top,int color)
            {
                m.Box(Point(x,(bottom+top)*.5f,z),new Vector3(wide*scale,top-bottom,depth*scale),color,rotation);
            }
            if(footing < -1.67f*scale)
                Block(0,0,10.88f,8.48f,footing,-1.59f*scale,stone);
            Block(0,4.93f,2*Half,1.41f,Base(Sill),.045f*scale,stone);
            for(int i=1;i<=steps;i++)
            {
                float front=Sill+tread*i, back=front-tread;
                float top=Level(i);
                float low=Min(Base(front),Base(back));
                Block(0,(front+back)*.5f,2*Half,tread,low,top-.054f,stone);
                Block(0,(front+back)*.5f+.009f,2*Half+.07f,tread+.018f,top-.054f,top,i%3==0?0xb1baba:0xbbc5c6);
            }
            for(int side=-1;side<=1;side+=2)
            {
                float left=side==-1?-Half:0,right=left+Half;
                Vector3 Toe(float u) => Point(u,Ground(u,End+.6f)+.04f,End+.6f);
                m.Quad(Point(left,Level(steps),End),Toe(left),Toe(right),Point(right,Level(steps),End),0xb7bdbe);
                if(steps<4) continue;
                float rail=side*(Half-.086f);
                int span=Max(1,FloorToInt(1.18f/(tread*scale)));
                Vector3 last=default;
                for(int i=0;;i=Min(i+span,steps-1))
                {
                    var p=Point(rail,Level(i+1),Sill+(i+.5f)*tread);
                    var high=p+Vector3.up*.90f;
                    m.Bar(p,high,.098f,wood);
                    if(i!=0)
                    {
                        m.Bar(last,high,.105f,wood);
                        m.Bar(last-Vector3.up*.42f,high-Vector3.up*.42f,.059f,wood);
                    }
                    last=high;
                    if(i==steps-1) break;
                }
            }
        }
    }

    internal sealed partial class AlpineWorld
    {
        readonly List<GameObject> stairs=new();
        readonly List<Placement> gardens=new();

        void Gardens()
        {
            Clear(stairs);
            gardens.Clear();
            var masonry=new Geometry[map.towns.Length];
            foreach(var house in map.village)
            {
                if(!string.IsNullOrEmpty(house.apres)) continue;
                var entry=new ChaletEntry(map,house);
                if(entry.steps==0)
                {
                    var id=house.church?"GardenChurch":"Garden"+(house.style+1);
                    gardens.Add(new Placement(models.Get(id),entry.garden,house.scale));
                    continue;
                }
                entry.Masonry(masonry[house.town]??=new Geometry());
                if(entry.prop!=null)
                    gardens.Add(new Placement(models.Get(entry.prop),entry.propPose,house.scale));
            }
            for(int i=0;i<masonry.Length;i++)
                if(masonry[i]!=null) Add(masonry[i],"Chalet steps "+i,stairs,cast:true);
        }
    }
}
