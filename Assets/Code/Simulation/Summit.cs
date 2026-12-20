using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Dimensions in station space, from the legs, ladder and control booth
    // of the imported models. The four-seat chair needs room on its left.
    public sealed partial class Route
    {
        public const float SummitHut=-7.6f;
        public Vector2 Hut(bool summit) => Local(summit?top:bottom,Uphill,summit?SummitHut:-6.75f,0);

        public Vector2 OnDeck(Vector2 p)
        {
            var d=p-top;
            return new Vector2(Vector2.Dot(d,Right(Uphill)),Vector2.Dot(d,Uphill));
        }

        // Test a whole segment on the two box axes and on its own
        // perpendicular. A fast rider cannot skip a thin leg between ticks.
        readonly struct Pier
        {
            readonly Vector2 centre,extent;
            public Pier(float x,float z,float w,float d)
            {
                centre=new Vector2(x,z);
                extent=new Vector2(w,d);
            }
            public float Gap(Vector2 point) =>
                Max(Abs(point.x-centre.x)-extent.x,Abs(point.y-centre.y)-extent.y);

            public bool Blocks(Vector2 from,Vector2 to,float clearance)
            {
                var size=extent+Vector2.one*clearance;
                var mid=(from+to)*.5f-centre;
                var span=(to-from)*.5f;
                if(Abs(mid.x)>size.x+Abs(span.x) || Abs(mid.y)>size.y+Abs(span.y)) return false;
                return Abs(mid.x*span.y-mid.y*span.x)<=Abs(span.x)*size.y+Abs(span.y)*size.x;
            }
        }

        static readonly Pier left=new(-3.98f,4.18f,.29f,.31f),right=new(3.98f,4.18f,.29f,.31f),
            hut=new(SummitHut,0,2.49f,1.71f),drive=new(0,-3.23f,.58f,.61f),quadDrive=new(0,-3.23f,.25f,.61f);

        Pier CentrePost => seats==4?quadDrive:drive;
        float DeckGap(Vector2 at) => Min(Min(left.Gap(at),right.Gap(at)),Min(hut.Gap(at),CentrePost.Gap(at)));
        bool ClearDeck(Vector2 from,Vector2 to,float room) =>
            !left.Blocks(from,to,room) && !right.Blocks(from,to,room) && !hut.Blocks(from,to,room) &&
            !CentrePost.Blocks(from,to,room);

        // Keep a free turn once the skier takes control. Test the intended
        // heading far enough ahead to start edging before reaching a post.
        internal float PastStation(Vector2 position,float axis,float desired,float speed)
        {
            if(SurfaceLift) return desired;
            var start=OnDeck(position);
            float reach=Max(3.2f,speed*.96f);
            float gap=DeckGap(start);
            if(gap>reach+1) return desired;
            float margin=Min(.98f,gap-.015f);
            float baseAngle=axis-Atan2(Uphill.x,Uphill.y);
            bool Clear(float angle)
            {
                var a=angle+baseAngle;
                return ClearDeck(start,start+new Vector2(Sin(a),Cos(a))*reach,margin);
            }
            desired=Clamp(desired,-1.29f,1.29f);
            if(Clear(desired)) return desired;
            for(int i=1;i<=26;i++)
            {
                float a=i*.107f*Sign(desired);
                if(Abs(desired-a)<=1.29f && Clear(desired-a)) return desired-a;
                if(Abs(desired+a)<=1.29f && Clear(desired+a)) return desired+a;
            }
            return 0;
        }

        // Stay in the seat's lane when possible. A return run may head straight
        // through a support. Search the width of the run before setting off.
        public Vector2 Landing(Visitor p,Piste run,float metres)
        {
            var start=OnDeck(p.platform);
            var centre=run.path.Centre(metres);
            var direction=run.path.Direction(metres);
            if(SurfaceLift)
            {
                float side=seats==2?(p.seat==0?-.95f:.95f):0;
                return centre+Right(direction)*side;
            }
            var outgoing=OnDeck(top+direction*5);
            float preferred=Clamp((p.seat%3-1)*3.3f,-run.width*.23f,run.width*.23f);
            for(int i=0;i<55;i++)
            {
                float side=preferred+((i+1)/2)*(i%2==1?-.45f:.45f);
                if(Abs(side)>run.width*.43f) continue;
                var target=centre+Right(direction)*side;
                var exit=OnDeck(target);
                if(ClearDeck(start,exit,.67f) && ClearDeck(exit,exit+outgoing,.84f)) return target;
            }
            return centre;
        }
    }
}
