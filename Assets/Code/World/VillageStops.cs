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
            At(town,"Footbridge",map.Beside(x,14.44f),180,1,.025f);
            for(int side=-1;side<=1;side+=2)
            {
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
                        float span=i==0?89:54;
                        float step=Repeat(time*2.1f-j*2.15f,4*span);
                        int dir=step<2*span?1:-1;
                        var p=map.Beside(t.x+span-Abs(step-2*span),22.6f+dir*.86f);
                        Walker(p,dir,time,j,j!=0,false,j==0?0xd43b36:0xffab22);
                    }
                    break;
                }
            }
            for(int j=0;j<13;j++)
            {
                float cycle=Repeat(time*(.01f+j%3*.0009f)+j*.416f,2);
                float dx=(Abs(cycle-1)-.5f)*(i==0?122:216);
                int dir=cycle<1?-1:1;
                // Residents stay on the promenade or on the far side of the river.
                bool north=j%2==0;
                float z=north?-6.65f:22.45f;
                if(north) z+=1.38f*SmoothStep(0,1,1-Abs(dx+14)/10);
                var p=map.Beside(t.x+dx,z+dir*.43f);
                Walker(p,dir,time,j,j%4==0,north,jackets[(3*i+5*j)%jackets.Length]);
            }
        }
        void Walker(Vector2 p,int dir,float time,int j,bool child,bool north,int coat)
        {
            float phase=time*(child?9.8f:7.3f)+j;
            float scale=CrowdFit.Walker(child);
            var at=map.Ground(p,(north?.163f:.019f)+.026f*scale*Abs(Sin(phase)));
            var facing=Face(map.AlongRoad(p.x)*dir)*Quaternion.Euler(0,(child?-83.5f:-77)+3*Sin(phase),0);
            var gait=Walk(phase,1,child?0:-1,Sin(time*1.34f+j));
            models.Put(child?"VillageChild":"Villager",at,facing,scale,new ModelBank.Motion(pose:gait),coat);
        }
    }
}
