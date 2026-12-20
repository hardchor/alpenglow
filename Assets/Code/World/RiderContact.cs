using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Use the actual articulated equipment after playback. Never add a second
    // bank rotation. The running surfaces match Tools/High/equipment.py.
    internal sealed class RiderContact
    {
        sealed class Blade
        {
            readonly Transform pivot;
            readonly Quaternion basis;
            readonly bool board;
            readonly float length,scale;
            public Blade(Transform contact,Transform tip,bool board)
            {
                pivot=contact;
                this.board=board;
                basis=Quaternion.Inverse(contact.rotation);
                // Riders.py scales both width and rocker. Nose rise also
                // encodes fit, even on the shorter junior and senior decks.
                var rise=tip.position-contact.position;
                scale=rise.y/(board?.088f:.111f);
                length=2*(rise.z-(board?0:.07f*scale));
            }

            public Quaternion SetEdge(Transform root,float load)
            {
                // Add pressure only once the tails swing across the path.
                // Lift the downhill edge and let Support seat the uphill edge.
                var pose=pivot.rotation*basis;
                var axis=pose*Vector3.forward;
                var normal=Vector3.ProjectOnPlane(root.up,axis).normalized;
                float cross=Vector3.Dot(Vector3.Cross(normal,axis),root.forward);
                float current=Vector3.SignedAngle(normal,pose*Vector3.up,axis);
                var edge=Quaternion.AngleAxis((38*cross-current)*load,axis);
                pivot.parent.rotation=edge*pivot.parent.rotation;
                return edge;
            }

            public float Support(Snowpack snow,Building plaza)
            {
                Quaternion pose=pivot.rotation*basis;
                var forward=pose*Vector3.forward;
                var right=pose*Vector3.right;
                var up=pose*Vector3.up;
                var root=pivot.position+forward*(board?0:.07f*scale);
                float support=float.NegativeInfinity;
                void Sample(float t,float h,float w)
                {
                    var centre=root+forward*(length*t)+up*((.0075f+h*.72f)*scale);
                    var across=right*((board?.162f:.0725f)*w*scale);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var pt=centre+across*i;
                        float floor=SkiContact.Surface(snow,new Vector2(pt.x,pt.z),plaza);
                        support=Max(support,floor-pt.y);
                    }
                }
                Sample(0,0,board?.846f:.741f);
                if(board)
                {
                    for(int s=-1;s<=1;s+=2)
                    {
                        Sample(s*.33f,-.011f,.976f);
                        Sample(s*.39f,.001f,1);
                        Sample(s*.438f,.029f,.938f);
                    }
                }
                else
                {
                    Sample(-.443f,.005f,.964f);
                    Sample(-.361f,-.008f,.886f);
                    Sample(.323f,-.011f,.907f);
                    Sample(.38f,.001f,.98f);
                    Sample(.415f,.018f,1);
                }
                return support+.001f;
            }
        }

        sealed class Side
        {
            public readonly Transform boot,sole,ski,pole,tip,grip,binding;
            public readonly Vector3 mount;
            public readonly Blade blade;
            public Side(Dictionary<string,Transform> nodes,string suffix,bool board)
            {
                boot=nodes["Foot"+suffix]; sole=nodes["Sole"+suffix];
                binding=nodes["Binding"+suffix];
                if(board) return;
                ski=nodes["Ski"+suffix];
                mount=ski.InverseTransformPoint(sole.position);
                blade=new Blade(nodes["SkiContact"+suffix],nodes["SkiTip"+suffix],false);
                pole=nodes["Pole"+suffix]; tip=nodes["PoleTip"+suffix]; grip=nodes["Grip"+suffix];
            }

            public void Align(float release,Snowpack snow)
            {
                if(!ski)
                {
                    boot.position+=(binding.position-sole.position)*(1-release);
                    return;
                }
                boot.position+=ski.TransformPoint(mount)-sole.position;
                pole.position=grip.position;
                if(snow==null) return;
                // Keep the intended swing. Only lift a spike that struck rising snow.
                var end=tip.position;
                float intrusion=snow.Top(new Vector2(end.x,end.z))-end.y;
                if(intrusion<=0) return;
                var shaft=end-pole.position;
                float length=shaft.magnitude;
                var flat=new Vector3(shaft.x,0,shaft.z).normalized;
                // Raising a rigid pole moves its tip farther uphill. Sample
                // the new point as well, allowing for the metal spike radius.
                var target=shaft;
                for(int i=0;i<5 && intrusion>0;i++)
                {
                    float y=Clamp(target.y+intrusion+.003f,-length,length);
                    target=flat*Sqrt(Max(0,length*length-y*y))+Vector3.up*y;
                    end=pole.position+target;
                    intrusion=snow.Top(new Vector2(end.x,end.z))-end.y;
                }
                pole.rotation=Quaternion.FromToRotation(shaft,target)*pole.rotation;
            }
        }

        readonly Side left,right;
        readonly Blade deck;
        public RiderContact(Dictionary<string,Transform> nodes,bool board)
        {
            left=new Side(nodes,"_L",board);
            right=new Side(nodes,"_R",board);
            if(board) deck=new Blade(nodes["BoardContact"],nodes["BoardNose"],true);
        }

        public Vector2 SkiOffsets {get; private set;}

        public void SetEdges(Transform root,float load)
        {
            var a=(deck??left.blade).SetEdge(root,load);
            var b=deck==null?right.blade.SetEdge(root,load):a;
            left.boot.rotation=a*left.boot.rotation;
            right.boot.rotation=b*right.boot.rotation;
        }

        public float Ground(Transform placement,Snowpack snow,Building plaza,bool fallen,float skate,bool flying)
        {
            SkiOffsets=default;
            float a=deck!=null?deck.Support(snow,plaza):left.blade.Support(snow,plaza);
            float b=deck!=null?a:right.blade.Support(snow,plaza);
            if(flying)
            {
                // Lift a tip that would clip a crest. Never pull the airborne
                // equipment down into a trough or split the skis apart.
                placement.position+=Vector3.up*Max(0,Max(a,b));
                return 0;
            }
            // During a push one ski deliberately leaves the snow. During a fall
            // keep the two legs together and support the lower of the two edges.
            float independent=fallen?0:1-skate;
            float y=Lerp(Max(a,b),(a+b)*.5f,independent);
            placement.position+=Vector3.up*y;
            if(deck==null && independent>0)
            {
                SkiOffsets=new Vector2(a-y,b-y)*independent;
                left.ski.position+=Vector3.up*SkiOffsets.x;
                right.ski.position+=Vector3.up*SkiOffsets.y;
            }
            return Max(0,(Max(a,b)-y)*(1-independent));
        }

        public void Attach(float release,Snowpack snow)
        {
            left.Align(0,snow);
            right.Align(Clamp01(release),snow);
        }
    }
}
