using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class Valley
    {
        public Vector2 Shelter(int town,int side) => Beside(towns[town].x+side*14,side*9.22f);
        public Vector2 ShelterAxis(int town,int side) => Right(AlongRoad(towns[town].x+side*14));
        public Vector2 Crossing(int town,int side) => Beside(towns[town].x+side*3.54f,side*5.08f);
    }

    internal sealed partial class AlpineWorld
    {
        // The Footbridge planks sit 0.525 m above the imported origin.
        const float BridgeHalf=5.68f, BridgeRise=.525f+.025f, ApproachLength=1.4f;
        static Vector2 Footbridge(Valley map,int townIndex)=>map.Beside(map.towns[townIndex].x,14.44f);
        internal static float FootCrossing(Valley map,Vector2 point)
        {
            float d=Abs(map.Offset(point));
            float ground=map.Height(point)+SmoothStep(.142f,0,(d-7.75f)/.5f);
            if(d<6 || d>23) return ground;
            var centre=Footbridge(map,map.District(point.x));
            float end=Abs(point.y-centre.y)-BridgeHalf;
            if(end>=ApproachLength || Abs(point.x-centre.x)>2.35f) return ground;
            float foot=point.y>centre.y?.142f:0;
            return map.Height(centre)+Lerp(BridgeRise,foot,end/ApproachLength);
        }

        // The compound VillageSquare contains Lengau's particular alignment. For
        // the other curves, build from the same shelters, footbridge and signals.
        void Stop(Geometry paving,int i)
        {
            float x=map.towns[i].x;
            void Paint(float a,float b,float z1,float z2)
            {
                Vector3 AtRoad(float dx,float z) => map.Ground(map.Beside(x+dx,z),.165f);
                paving.Quad(AtRoad(a,z1),AtRoad(b,z1),AtRoad(b,z2),AtRoad(a,z2),0xfff9ea);
            }
            for(int j=-5;j<=5;j++) Paint(-2.43f,2.43f,j*.72f-.195f,j*.72f+.195f);
            var bridge=Footbridge(map,i);
            At(town,"Footbridge",bridge,180,1,.025f);
            for(int side=-1;side<=1;side+=2)
            {
                var lip=map.Ground(bridge,BridgeRise)+Vector3.forward*(side*BridgeHalf);
                var run=new Vector3(0,(side>0?.142f:0)-BridgeRise,side*ApproachLength);
                var ramp=Quaternion.LookRotation(run);
                paving.Box(lip+run*.5f-ramp*Vector3.up*.053f,new(4.7f,.106f,run.magnitude),0x926042,ramp);
                Paint(side*6-.18f,side*6+.18f,-4.2f,4.2f);
                var p=map.Shelter(i,side);
                var rot=Slope(p,map.ShelterAxis(i,side));
                var floor=map.Ground(p,.165f);
                Vector3 On(float dx,float dy,float dz) => floor+rot*new Vector3(dx,dy,side*dz);
                Place(town,side<0?"BusShelterA":"BusShelterB",floor,rot);
                // A kerb extension also carries the sign and the back of the shelter.
                paving.Box(On(-.48f,-.19f,0),new(9.92f,.37f,4.76f),0x92a6b0,rot);
                paving.Box(On(-.48f,.012f,2.27f),new(9.97f,.11f,.29f),0xf4faff,rot);
                if(side>0)
                {
                    for(int j=-2;j<=2;j++)
                    {
                        float at=-.48f+j*2.38f;
                        paving.Bar(On(at,-.87f,2.1f),On(at,1.05f,2.1f),.14f,0x56372b);
                        paving.Box(On(at,1.06f,2.1f),new(.19f,.071f,.19f),0xf4ffff,rot);
                    }
                    for(int rail=0;rail<2;rail++)
                        paving.Bar(On(-5.3f,.49f+rail*.49f,2.1f),On(4.34f,.49f+rail*.49f,2.1f),.12f,0x955734);
                }
                At(town,"StreetGarland",map.Beside(x,side<0?-27:36),180);
            }
        }
        void Chimneys(Season g)
        {
            float heading=g.Weather.direction;
            var wind=new Vector3(Cos(heading),0,-Sin(heading))*(g.Wind*.132f);
            var tint=Color.Lerp(new Color(.83f,.89f,.98f),new Color(.31f,.41f,.59f),g.Dusk);
            foreach(var c in map.village)
            {
                if(c.church || !string.IsNullOrEmpty(c.apres) || c.style%3==0) continue;
                var origin=map.Ground(c.at);
                if((origin-eye).sqrMagnitude>420*420 || !models.Visible(origin,24) || models.Blocks(origin,c.radius,26)) continue;
                var stack=new Vector3(-2.4f,Clamp(c.floors,1,3)*3.1f+5.50f,1.74f);
                var chimney=origin+Quaternion.Euler(0,c.yaw,0)*stack*c.scale;
                for(int i=0;i<9;i++)
                {
                    float age=Frac(simTime*.145f+i/9f+c.at.x);
                    var p=chimney+wind*(age*age)+Vector3.up*(.31f+8*age)+Vector3.right*(.36f*Sin(5*age+c.at.y));
                    Particle(p,.59f+1.57f*age,.46f*(1-age),tint);
                }
            }
        }

        static readonly int[] parkedPaint={0,1,4,5};
        void Promenade(Season g,int i,float blend)
        {
            if(g.s.tick>=Season.LastDance) return;
            var t=map.towns[i];
            if(!models.Visible(map.Ground(t.At),126)) return;
            float time=g.Seconds-(1-blend)*Season.Dt+i;
            for(int n=0;n<2;n++)
            {
                var place=map.Beside(t.x+28+6.1f*n,-11.8f);
                // Only stationary cars accumulate a cap of snow.
                models.Put("Car_"+paints[parkedPaint[(i+n)%4]],map.Ground(place,.04f),
                    Slope(place,map.AlongRoad(place.x)),color:1);
            }
            if(g.s.tick>45*Season.Hz && g.s.tick<345*Season.Hz)
            {
                foreach(var b in g.s.buildings)
                {
                    if(b.type!="school" || !b.Open || map.District(b.pos.x)!=i) continue;
                    // Sample the instructor's earlier footsteps along the opposite bank.
                    for(int j=0;j<5;j++)
                    {
                        float metres=time*1.52f-j*2.15f;
                        Walker(t.x,i==0?89:54,.86f,metres,time,j,j!=0,false,j==0?0xd43b36:0xffab22);
                    }
                    break;
                }
            }
            for(int j=0;j<13;j++)
            {
                float half=i==0?61:108;
                float metres=time*(1.12f+.12f*(j%5))+j*.416f*(2*half+PI*.43f);
                Walker(t.x,half,.43f,metres,time,j,j%4==0,j%2==0,jackets[(3*i+5*j)%jackets.Length]);
            }
        }

        // Join the two lanes with a semicircle. The class uses a common
        // distance along this path so pupils follow through the turn.
        void Walker(float centre,float half,float radius,float metres,float time,int j,bool child,bool north,int coat)
        {
            float straight=2*half,lap=straight+PI*radius;
            float d=Repeat(metres,2*lap);
            float sign=d<lap?1:-1;
            if(d>=lap) d-=lap;
            float angle=Max(0,d-straight)/radius;
            float dx=sign*(Min(d,straight)-half+radius*Sin(angle));
            float z=north?-6.65f:22.45f;
            float slope=0;
            if(north)
            {
                float u=Clamp01(1-Abs(dx+14)/10);
                z+=1.38f*SmoothStep(0,1,u);
                slope=1.38f*.6f*u*(1-u)*Sign(dx+14);
            }
            var p=map.Beside(centre+dx,z+sign*radius*Cos(angle));
            var road=map.AlongRoad(p.x);
            var heading=(road/road.x+Vector2.up*slope)*Cos(angle)+Vector2.up*Sin(angle);
            float scale=CrowdFit.Walker(child);
            float phase=metres*(2*PI/(child?.83f:1.12f))+j;
            var at=map.Ground(p,(north?.145f:.012f)+.024f*scale*Sin(phase)*Sin(phase));
            var facing=Face(heading*sign)*Quaternion.Euler(0,(child?-83.5f:-77)+3*Cos(phase),0);
            var gait=Walk(phase,1.48f,child?0:-1,Sin(time*1.34f+j));
            models.Put(child?"VillageChild":"Villager",at,facing,scale,new ModelBank.Motion(pose:gait),coat);
        }
    }
}
