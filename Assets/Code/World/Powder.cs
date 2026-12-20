using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        readonly List<Vector3> flakes=new();
        readonly List<Vector4> corners=new();
        readonly List<Color32> pigments=new();
        readonly List<int> faces=new();
        Mesh powder,slide,cuts;
        readonly Geometry grooves=new();
        readonly Geometry deposits=new();
        int lastSlideTick;
        Material particle;
        Vector3 across,vertical,eye;
        Color powderTint;
        float simTime;
        static float Frac(float x) => x-Floor(x);
        static float Noise(int index)
        {
            uint x=(uint)index;
            x^=x>>16; x*=0x7feb352d; x^=x>>15; x*=0x846ca68b; x^=x>>16;
            return (x>>8)*(1f/16777216);
        }
        void DisposeWeather()
        {
            if(powder) Object.Destroy(powder);
            if(slide) Object.Destroy(slide);
            if(cuts) Object.Destroy(cuts);
            if(particle) Object.Destroy(particle);
        }
        void BeginWeather(Season g,Slalom race)
        {
            if(!powder)
            {
                powder=new Mesh {name="Snowfall and spray"};
                powder.MarkDynamic();
                particle=new Material(Resources.Load<Shader>("Flurries"));
                MeshObject(powder,particle,false);
            }
            flakes.Clear(); corners.Clear(); faces.Clear(); pigments.Clear();
            grooves.Clear();
            across=camera.transform.right;
            vertical=camera.transform.up;
            eye=camera.transform.position;
            simTime=race!=null?Max(race.Elapsed+race.runOut,race.partner?.Elapsed??0):g.Seconds;
            powderTint=Color.Lerp(new Color(.98f,1,1),new Color(.44f,.56f,.9f),race?.night==true?1:g.Dusk);
            int count=Clamp(g.Weather.cm*68,0,1840);
            if(count==0) return;
            float drift=1+g.Weather.Wind*.083f;
            Snowfall(eye,count,drift);
            if(PartnerCamera!=null && (eye-PartnerCamera.transform.position).sqrMagnitude>900)
                Snowfall(PartnerCamera.transform.position,count,drift);
        }
        void Snowfall(Vector3 focus,int count,float drift)
        {
            for(int i=1;i<=count;i++)
            {
                float x=(Noise(i)*2-1)*34;
                float z=(Noise(i+817)*2-1)*34;
                float y=Noise(i+2914)*45;
                float speed=1.6f+Noise(i+4174)*1.5f;
                Vector3 p=focus+new Vector3(Repeat(x-focus.x+simTime*drift,68)-34,
                    Repeat(y-focus.y-simTime*speed,45)-22,Repeat(z-focus.z-simTime*.64f,68)-34);
                if(!models.Visible(p,.15f) || (p-focus).sqrMagnitude<2.1f) continue;
                Puff(p,.056f+.063f*Noise(i+6612),.86f);
            }
        }
        void Puff(Vector3 p,float size,float alpha)=>Particle(p,size,alpha,powderTint);
        void Particle(Vector3 p,float size,float alpha,Color tint,float seed=0,float age=0)
            => SoftQuad(p,across*size,vertical*size,alpha,tint,seed,age);

        // A small pool of shade stays on the pavement as the boot lifts.
        // Reuse the transparent snow mesh and its soft radial falloff.
        void BootShadow(Vector3 sole,Transform root,float size,bool crossing)
        {
            var up=root.up;
            float lift=crossing?sole.y-FootCrossing(map,new Vector2(sole.x,sole.z)):Vector3.Dot(sole-root.position,up);
            float contact=1-SmoothStep(0,1,lift/(size*.16f));
            var p=sole-up*(lift-.006f);
            SoftQuad(p,root.right*(.145f*size),root.forward*(.275f*size),
                .39f*contact,new Color(.049f,.073f,.12f),0,0);
        }

        void SoftQuad(Vector3 p,Vector3 x,Vector3 y,float alpha,Color tint,float seed,float age)
        {
            if(alpha<.016f || flakes.Count>63400) return;
            tint.a=Clamp01(alpha);
            Color32 c=tint;
            int k=flakes.Count;
            flakes.Add(p-x-y); flakes.Add(p+x-y); flakes.Add(p+x+y); flakes.Add(p-x+y);
            corners.Add(new(-1,-1,seed,age)); corners.Add(new(1,-1,seed,age));
            corners.Add(new(1,1,seed,age)); corners.Add(new(-1,1,seed,age));
            pigments.Add(c); pigments.Add(c); pigments.Add(c); pigments.Add(c);
            faces.Add(k); faces.Add(k+1); faces.Add(k+2); faces.Add(k); faces.Add(k+2); faces.Add(k+3);
        }
        void EndWeather()
        {
            if(grooves.Count>0 && !cuts)
            {
                cuts=new Mesh {name="Fresh ski and board tracks"};
                cuts.MarkDynamic();
                MeshObject(cuts,ordinary,false);
            }
            if(cuts && (cuts.vertexCount>0 || grooves.Count>0)) grooves.Apply(cuts);
            powder.Clear();
            if(flakes.Count==0) return;
            powder.SetVertices(flakes);
            powder.SetUVs(0,corners); powder.SetColors(pigments);
            powder.SetTriangles(faces,0);
        }

        float EyeGap(Vector3 p)=>PartnerCamera==null?(eye-p).sqrMagnitude:
            Min((eye-p).sqrMagnitude,(PartnerCamera.transform.position-p).sqrMagnitude);
        void Tracks(Visitor p)
        {
            var trail=p.trail;
            if(trail==null || trail.Count<2 || grooves.Count>=62000 ||
                EyeGap(map.Ground(p.pos))>58*58) return;
            var centre=new Vector3(p.pos.x,pack.Top(p.pos),p.pos.y);
            if(!models.Visible(centre,30)) return;
            for(int i=1;i<trail.Count;i++)
            {
                var (end,start)=trail[i-1];
                if(start) continue;
                var from=trail[i].at;
                if(pack.At(from) is not {bare:<.45f}) continue;
                TraceLine(from,end,p.board);
            }
        }
        void SnowHistory()
        {
            var pos=new Vector2(eye.x,eye.z);
            if(eye.y-map.Height(pos)>58) return;
            var origin=Snowpack.Block(pos);
            for(int z=-3;z<=3;z++)
                for(int x=-3;x<=3;x++)
                {
                    var id=origin+new Vector2Int(x,z);
                    var block=pack.Prints(id);
                    if(block==null) continue;
                    Vector2 mid=new Vector2(id.x*16+8,id.y*16+8);
                    if((mid-pos).sqrMagnitude>55*55 || !models.Visible(map.Ground(mid),14)) continue;
                    for(int i=0;i<block.Count;i++)
                    {
                        if(grooves.Count>=61400) return;
                        var mark=block.marks[i];
                        if(mark.Visible(pack) && (mark.to-pos).sqrMagnitude<43*43 && models.Visible(map.Ground(mark.to),2))
                            TraceLine(mark.from,mark.to,mark.board);
                    }
                }
        }
        void TraceLine(Vector2 from,Vector2 end,bool board)
        {
            var side=Right((end-from).normalized);
            if(board) Cut(0,.055f);
            else { Cut(-.145f,.022f); Cut(.145f,.022f); }
            void Cut(float offset,float width)
            {
                var half=Flat(side)*width;
                var a=Snow(from+side*offset);
                var b=Snow((from+end)*.5f+side*offset);
                var c=Snow(end+side*offset);
                grooves.Quad(a-half,b-half,b+half,a+half,0xc3d9eb);
                grooves.Quad(b-half,c-half,c+half,b+half,0xc3d9eb);
            }
            Vector3 Snow(Vector2 at)=>new(at.x,pack.Top(at)+.016f,at.y);
        }
        void Spray(Visitor p,Vector3 at,float landing)
        {
            if(EyeGap(at)>95*95 || pack?.At(p.pos)?.bare>.45f) return;
            if(p.plume>.01f)
            {
                // A transverse edge throws snow downhill. The suspended fan
                // outlives the last metre of travel and settles after the stop.
                for(int i=0;i<80;i++)
                {
                    int seed=p.id*97+i;
                    float age=Frac(simTime*1.88f+Noise(seed));
                    float spread=(Noise(seed+47)-.5f)*(1.55f+age*3.4f);
                    float reach=.12f+age*(.8f+2.35f*Noise(seed+31))*p.plume;
                    var pt=p.pos+Right(p.heading)*spread+p.heading*(reach-spread*.34f);
                    float height=.06f+age*(1-age)*(2+5*Noise(seed+17))*p.plume;
                    var centre=new Vector3(pt.x,pack.Top(pt)+height,pt.y);
                    float strength=(1-age)*p.plume;
                    Particle(centre,.12f+age*.59f,strength,powderTint,i+1,age);
                    // Short-lived crystals separate from the denser shaded snow.
                    var fleck=centre+Vector3.up*(Noise(seed+81)*age*.54f);
                    Puff(fleck,.014f+.032f*Noise(seed+24),strength);
                }
            }
            if(p.skid>.6f) return;
            float force=Clamp01(Max(landing*.86f,Abs(p.bank)*1.24f+p.braking+.24f*p.Wedge)*p.speed/9);
            if(pack.PracticePowder) force=Clamp01(force*1.35f+.34f*Clamp01(p.speed/11));
            if(force<.048f) return;
            Vector2 across=Right(p.heading);
            int count=EyeGap(at)<35*35?(pack.PracticePowder?79:44):18;
            for(int i=0;i<count;i++)
            {
                int seed=p.id*97+i;
                float t=Frac(simTime*1.92f+Noise(seed));
                float side=landing>0 || pack.PracticePowder && Abs(p.bank)<.16f || p.braking>.45f || p.Wedge>.5f?(i%2==0?1:-1):Sign(p.bank);
                float back=landing>0?.3f+t*p.speed*Jump.Recovery*(1-landing):.85f+t*p.speed*.47f;
                // The outer ski cuts the plume. The oldest puffs sit over
                // the arc just traversed instead of spinning with the tails.
                float bend=p.bank*back*back*4.4f/Max(16,p.speed*p.speed);
                var pos=p.pos-p.heading*back+across*(bend-side*(.25f+t*force*(.9f+2.7f*Noise(seed+571))));
                float up=.09f+force*t*(1-t)*(1.3f+4.4f*Noise(seed+94));
                Puff(new Vector3(pos.x,pack.Top(pos)+up,pos.y),.08f+t*(.21f+.37f*force),(1-t)*force*.91f);
            }
        }
        void Fan(Vector2 p,Quaternion angle,float t)
        {
            Vector3 basePoint=map.Ground(p,2.79f)+angle*Vector3.forward;
            if((basePoint-eye).sqrMagnitude>245*245 || !models.Visible(basePoint,24)) return;
            for(int i=0;i<104;i++)
            {
                float a=Frac(Noise(i)+t*.78f);
                float y=a*6.58f-a*a*9.26f;
                Vector3 pos=basePoint+angle*new Vector3((Noise(i+579)-.5f)*a*5.2f,
                    y+a*(Noise(i+743)-.5f)*2.1f,a*(15+Noise(i+951)*7));
                if(pos.y>map.Height(new Vector2(pos.x,pos.z))) Puff(pos,.15f+a*.9f,(1-a)*.69f);
            }
        }
        void Wake(Vector2 back,Vector2 dir,float t)
        {
            if(!models.Visible(map.Ground(back),6)) return;
            for(int i=0;i<33;i++)
            {
                float age=Frac(t*1.7f+Noise(i));
                var p=back-dir*(age*2.7f)+Right(dir)*((Noise(i+512)-.5f)*6.7f);
                Puff(map.Ground(p,.17f+age*(1-age)*1.88f),.27f+.46f*age,(1-age)*.53f);
            }
        }
        readonly List<(ModelBank.Model model,RaceFrame frame,ModelDetail detail)> warningGates=new();
        Incident currentWarning;
        bool barriers;
        void IncidentArt(Season g)
        {
            var evt=g.s.incident;
            bool shut=evt!=null && g.Get(evt.facility).blocked;
            if(evt!=currentWarning || shut!=barriers)
            {
                if(slide && slide.vertexCount!=0) slide.Clear();
                lastSlideTick=0;
                if(warningGates.Count>0) models.ClearCourse();
                warningGates.Clear();
                currentWarning=evt;
                barriers=shut;
                if(evt!=null)
                {
                    string id=shut?"Closure":"AvalancheWarning";
                    foreach(var gate in RaceFrame.WarningGates(g,evt))
                        warningGates.Add((models.Get(id),new RaceFrame(g,gate,id),new ModelDetail()));
                }
            }
            if(evt==null) return;
            bool flash=Sin(g.Seconds*4.6f)>0;
            var light=new Color(1,.79f,.24f);
            foreach(var (model,frame,detail) in warningGates)
            {
                models.Put(model,frame.pose,frame.scale,new ModelBank.Motion(frame:frame),detail:detail);
                if(!flash) continue;
                for(int side=-1;side<=1;side+=2)
                {
                    var head=frame.Fit(new Vector3(side*4,3.68f,0));
                    Particle(frame.pose.MultiplyPoint3x4(head),.71f,.94f,light);
                }
            }
            if(!evt.avalanche)
            {
                // FaultBeacon's Station socket is at the origin. Its mast
                // already starts seven metres up, inside the station canopy.
                var cable=g.Chair(evt.facility).cable;
                var at=cable.Terminal(false);
                if(models.Blocks(at,7.24f,10.5f)) return;
                models.Put("FaultBeacon",at,Face(cable.Uphill),owner:evt);
                if(flash) Particle(at+Vector3.up*11.8f,1.58f,1,light);
                return;
            }
            if(evt.phase=="Sliding" || evt.phase=="Buried") Avalanche(g,evt);
        }

        // All motion comes from the same clock and piste coordinates as the
        // camera. A pause or a reload must freeze every clod in the same place.
        void Avalanche(Season g,Incident evt)
        {
            if(!slide)
            {
                slide=new Mesh {name="Avalanche debris"};
                slide.MarkDynamic();
                MeshObject(slide,ordinary,true);
            }
            var run=g.Trail(evt.facility);
            var path=run.path;
            float half=run.width*.5f;
            int seed=evt.facility*1249;
            bool falling=evt.phase=="Sliding";
            float front=evt.Front;
            const int clearance=27*Season.Hz;
            int tick=falling?-evt.ticks:Min(clearance,evt.ticks);
            bool rebuild=tick!=lastSlideTick;
            if(!falling && !rebuild) return;

            Vector3 Surface(Vector2 p,float h)=>new(p.x,g.snow.Top(p)+h,p.y);
            if(rebuild)
            {
                deposits.Clear();
                float mass=falling?1:SmoothStep(0,1,evt.ticks/(float)clearance);
                // Fix each slab in the runout. The leading edge exposes them
                // one by one, and patrol clears them over the final 27 seconds.
                for(int i=0;i<110;i++)
                {
                    int k=seed+7*i;
                    float u=1-Pow(Noise(k),1.68f);
                    float d=Lerp(evt.start,evt.end,u);
                    if(d>=front) continue;
                    float side=(Noise(k+1)*2-1)*half*(.54f+.46f*u);
                    var p=path.Point(d,side);
                    float r=(.65f+Noise(k+2)*2.38f)*(.4f+.86f*u);
                    float h=r*mass*SmoothStep(0,1,(front-d)/5+.35f);
                    if(h<.015f) continue;
                    var pose=Slope(p,path.Direction(d))*Quaternion.Euler(0,Noise(k+3)*54-27,0);
                    float w=r*Sqrt(mass);
                    deposits.Ellipsoid(Surface(p,h*.18f),new(w,h*.81f,w*1.5f),
                        Noise(k+4)>.55f?0xf9fcff:0xe1ecfc,pose);
                }
            }

            if(falling)
            {
                float elapsed=(Incident.SlideTicks-evt.ticks)*Season.Dt;
                float swell=SmoothStep(0,1,elapsed/1.1f)*SmoothStep(0,1,evt.ticks*Season.Dt/1.7f);
                float head=half*(.74f+.59f*SmoothStep(0,1,elapsed/9));
                // Curls turn over behind the leading edge. Keep soft spray at
                // their edges so the sunlight and the shadows remain visible.
                for(int i=0;i<54;i++)
                {
                    int k=seed+785+8*i;
                    float a=Noise(k)*2-1;
                    float t=Frac(elapsed*(.32f+Noise(k+1)*.32f)+Noise(k+2));
                    float side=a*head*(.82f+.37f*t);
                    float d=Max(evt.start,front-t*(11+Noise(k+3)*20)-a*a*4);
                    float r=(1.68f+Noise(k+4)*3.92f)*swell*Pow(Sin(PI*t),.47f);
                    if(r<.01f) continue;
                    float h=r*(.2f+1.24f*Sin(t*PI*.86f))*(1-.32f*Abs(a));
                    var at=Surface(path.Point(d,side),h);
                    if(rebuild && t<.7f)
                    {
                        float lip=r*(1-SmoothStep(0,1,t/.7f));
                        var ground=at-Vector3.up*h;
                        deposits.Ellipsoid(ground,new(lip,lip*.79f,lip*1.28f),i%3==0?0xd9eafb:0xffffff,
                            Face(path.Direction(d))*Quaternion.Euler(t*235,0,a*33));
                    }
                    Particle(at,r*1.96f,.86f,powderTint,1+i,t);
                    Particle(at+Vector3.up*r*.53f,r*2.85f,.24f,powderTint,61+i,t);
                }

                // Fragments spin ahead of the front on short ballistic arcs.
                for(int i=0;rebuild && i<83;i++)
                {
                    int k=seed+1251+7*i;
                    float t=Frac(Noise(k)+elapsed*(.52f+.39f*Noise(k+1)));
                    float size=(.15f+Pow(Noise(k+2),3)*.95f)*swell*(1-.78f*t);
                    if(size<.01f) continue;
                    float side=(Noise(k+3)*2-1)*head*(.65f+t*.86f);
                    float h=.3f+4*t*(1-t)*(1.3f+Noise(k+4)*6.45f)*swell;
                    var pos=path.Point(Clamp(front+t*12-3,evt.start,evt.end),side);
                    deposits.Box(Surface(pos,h),new(1.33f*size,size,size),i%2==0?0xc7d7e8:0xffffff,
                        Quaternion.Euler(360*t,360*Noise(k+5),t*517));
                }
            }
            if(rebuild)
            {
                deposits.Apply(slide);
                lastSlideTick=tick;
            }
        }
    }
}
