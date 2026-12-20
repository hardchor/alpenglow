using UnityEngine;
using static Alpenglow.Valley;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Lowest edge across all moving LOD0 and LOD1 meshes in CharacterGroups.json.
    public static class SkiContact
    {
        public const float Ski=.04923f, Board=-.06121f;
        // In the FBX, +X is the skier's right, regardless of the kit's L/R labels.
        // Flex through the knee, but keep the boot, binding and blade rigid.
        public enum Gear { Parallel, Beginner, Snowboard }
        // Side 0 is a single board, shared by both feet.
        public static Vector3 Pivot(int side,bool beginner) => side==0?new(0,Board,0):new(side*(beginner?.273f:.238f),Ski,.085f);
        public const float Splay=.121f, WedgeYaw=10.6f, ToeIn=3.2f;
        public const float Lean=30;
        static float Roll(int side,float edge,int skill,float wedge)
        {
            // Turn load comes from the descent. Skill sets the edge angle at
            // that load, including when a player steers a less experienced guest.
            float angle=skill==0?27:skill==1?40:51;
            if(side==0) return -edge*angle*Deg2Rad;
            float parallel=-edge*(angle-side*edge*4);
            // In a full wedge both inside edges bite, the outside ski harder.
            float plough=side*14-edge*10;
            return Lerp(parallel,plough,wedge)*Deg2Rad;
        }

        // Two rolls in radians and two independent vertical corrections in metres.
        public static Vector3 Carve(Snowpack snow,Vector2 p,Vector2 heading,float edge,int skill,
            Gear gear,float wedge,out Quaternion tilt,out Vector4 edges,float scale=1)
        {
            bool deck=gear==Gear.Snowboard, beginner=gear==Gear.Beginner;
            var slope=Balance(Plane(snow,p,heading,deck?.246f:.32f,null,scale),edge,beginner?wedge:0);
            tilt=slope;
            if(deck)
            {
                float roll=Roll(0,edge,skill,0);
                edges=new Vector4(roll,roll,0,0);
                return new Vector3(p.x,Support(0,roll),p.y);
            }
            if(!beginner) wedge=0;
            float a=Roll(-1,edge,skill,wedge), b=Roll(1,edge,skill,wedge);
            float left=Support(-1,a),right=Support(1,b);
            float y=(left+right)*.5f;
            edges=new Vector4(a,b,left-y,right-y);
            return new Vector3(p.x,y,p.y);

            float Support(int side,float roll)
            {
                var pivot=Pivot(side,beginner);
                var centre=slope*(pivot+Vector3.right*(side*wedge*Splay));
                var yaw=beginner?Quaternion.Euler(0,-side*(ToeIn+wedge*WedgeYaw),0):Quaternion.identity;
                var blade=slope*yaw*Quaternion.AngleAxis(roll*Rad2Deg,Vector3.forward);
                float support=float.NegativeInfinity;
                // Running surface, waist and sidecut in the two animated meshes.
                // Section coordinates are relative to the binding or board pivot.
                if(deck)
                {
                    Section(-.940f,.002f,.248f);
                    Section(-.795f,0,.242f);
                    Section(0,.014f,.210f);
                    Section(.795f,0,.242f);
                    Section(.940f,.002f,.248f);
                }
                else
                {
                    Section(-1.152f,.007f,.085f);
                    Section(-.939f,.003f,.078f);
                    Section(0,.01f,.066f);
                    Section(.84f,0,.080f);
                    Section(.988f,.001f,.087f);
                }
                return support+.001f;
                void Section(float z,float height,float half)
                {
                    for(int i=-1;i<=1;i+=2)
                    {
                        // The shader scales the entire pose, then applies each
                        // edge's height correction in world metres.
                        var point=(centre+blade*new Vector3(i*half,height,z))*scale;
                        var at=p+new Vector2(point.x,point.z);
                        support=Max(support,snow.Top(at)-point.y);
                    }
                }
            }
        }

        const float Length=.87f;
        internal static float PavingHeight(Vector2 pt,Building plaza,float path)
            => SmoothStep(path,.145f,(9.55f-Vector2.Distance(pt,plaza.pos))/.45f);

        internal static float Surface(Snowpack snow,Vector2 pt,Building plaza)
        {
            float y=snow.Top(pt);
            if(plaza==null) return y;
            // The walk back to a piste crosses the radial paving and snow
            // path. Follow the top of the stones through the change of kit.
            float rise=PavingHeight(pt,plaza,.06f);
            return y+Max(0,rise-Snowpack.Skin-snow.RiseAt(pt));
        }

        // Counter the transverse roll without levelling the downhill pitch.
        // The articulated turn already includes the skier's own lean.
        internal static Quaternion Balance(Quaternion plane,float bank,float wedge)
        {
            float cross=Atan2((plane*Vector3.right).y,(plane*Vector3.up).y);
            // Release the uphill edges into a turn or a two-edge braking wedge.
            float roll=Clamp(cross,-.5f,.5f)*.94f*(1-SmoothStep(0,1,Max(Abs(bank)/.72f,wedge)));
            return plane*Quaternion.AngleAxis(-roll*Rad2Deg,Vector3.forward);
        }

        internal static Quaternion Plane(Snowpack snow,Vector2 p,Vector2 heading,float width,Building plaza,float scale=1)
        {
            if(heading.sqrMagnitude<.01f) heading=Vector2.up;
            var side=Right(heading);
            float Sample(Vector2 at) => Surface(snow,at,plaza);
            // Span both bindings. A single cell normal flips at every diagonal
            // and throws the rider about on the smallest bumps.
            float length=Length*scale;
            width*=scale;
            float pitch=(Sample(p+heading*length)-Sample(p-heading*length))/(2*length);
            float roll=(Sample(p+side*width)-Sample(p-side*width))/(2*width);
            var fore=Flat(heading)+Vector3.up*pitch;
            var cross=Flat(side)+Vector3.up*roll;
            return Quaternion.LookRotation(fore,Vector3.Cross(fore,cross));
        }
        public static Vector3 Place(Snowpack snow,Vector2 p,Vector2 heading,bool board,out Quaternion tilt,Building plaza=null,float scale=1)
        {
            float sole=board?Board:Ski;
            float width=board?.246f:.32f;
            tilt=Plane(snow,p,heading,width,plaza,scale);
            // The rigid equipment rests on the highest supporting point across
            // the two edges. Offset vertically to keep the simulated XZ exact.
            Vector3 end=tilt*Vector3.forward*(Length*scale), edge=tilt*Vector3.right*(width*scale);
            Vector3 centre=tilt*Vector3.up*(sole*scale);
            float support=float.NegativeInfinity;
            void Contact(Vector3 sample)
            {
                float height=Surface(snow,new Vector2(p.x+sample.x,p.y+sample.z),plaza);
                support=Max(support,height-sample.y);
            }
            for(int i=-1;i<=1;i++)
            {
                var line=centre+end*i;
                Contact(line-edge); Contact(line+edge);
                if(board) Contact(line);
            }
            return new Vector3(p.x,support+.005f,p.y);
        }
    }
}
