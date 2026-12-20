using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        System.Action wheelTick;
        static void WheelRim(Painter2D pen,Vector2 c,float angle)
        {
            Color grip=new Color32(16,25,34,255),rim=new Color32(66,86,100,255),edge=new Color32(4,9,15,255);
            void Ring(float r,float width,Color tint)
            {
                pen.lineWidth=width; pen.strokeColor=tint;
                pen.BeginPath(); pen.Arc(c,r,0,360); pen.Stroke();
            }
            void Spokes(float width,Color tint)
            {
                pen.lineWidth=width; pen.strokeColor=tint;
                for(int i=0;i<3;i++)
                {
                    float a=angle+(i==2?PI*.5f:i==0?-.23f:PI+.23f);
                    pen.BeginPath(); pen.MoveTo(c); pen.LineTo(c+new Vector2(Cos(a),Sin(a))*90); pen.Stroke();
                }
            }
            Spokes(28,edge); Spokes(18,rim); Spokes(10,grip);
            Ring(91,26,edge); Ring(91,21,grip); Ring(100,2,rim); Ring(82,1,rim);
            var up=new Vector2(Sin(angle),-Cos(angle));
            pen.strokeColor=new Color32(255,168,51,255); pen.lineWidth=10;
            pen.BeginPath(); pen.MoveTo(c+up*80); pen.LineTo(c+up*102); pen.Stroke();
            pen.fillColor=grip; pen.BeginPath(); pen.Arc(c,38,0,360); pen.Fill();
            Ring(38,3,edge); Ring(34,1,rim);
        }

        void MachinePanel()
        {
            var j=Game.Job(watchId);
            if(j==null) return;
            bool seated=InCab;
            if(seated)
            {
                var frame=Box(Root,"overlay");
                frame.name="cab-frame";
                frame.generateVisualContent+=ctx=>DrawCab(ctx.painter2D,frame.contentRect.size);
            }
            var head=Box(Box(Root,"cab-top"),"row dark capture cab-tools");
            var name=Box(head,"cab-title");
            Label(name,Game.Trail(watchId).name,"bold");
            Live(name,()=>$"{Game.Clock}  ·  Pass {j.pass+1}/{j.Count}  ·  {j.Progress:P0}","mini subtle");
            var cameraKey=Button(head,chaseMachine?"Cab  (C)":"Chase  (C)",SwitchMachineCamera,"invert","cab-camera");
            cameraKey.tooltip="Switch view (C)";
            Gap(head);
            Button(head,"Hand back",ControlSkier,"invert");
            Gap(head);
            var pause=Button(head,"",Pause,"invert","pause");
            reads.Add(()=>pause.text=Paused?"Resume":"Pause");
            Gap(head);
            Button(head,"Photo",()=>CameraKey(),"invert");
            Glyph(head,"settings","Game menu",()=>Open("Menu"),"menu");
            Glyph(head,"close","Return to resort (Esc)",()=>Open(null),"exit-drive");

            var dash=Box(Box(Root,"cab-bottom"),"row center");
            var speed=Box(dash,"cab-meter center");
            var pace=Box(speed,"row center");
            Live(pace,()=>$"{Abs(j.groundSpeed)*3.6f:0}","condensed cab-number");
            Gap(pace);
            Label(pace,"km/h","bold subtle");
            Live(speed,()=>Paused?"Paused":j.Activity,"bold mint");
            var brand=Box(dash,"center cab-brand");
            float rotation=0;
            if(seated)
            {
                brand.generateVisualContent+=ctx=>WheelRim(ctx.painter2D,brand.contentRect.center,rotation);
                Label(brand,"AG 660","condensed cab-logo");
            }
            else Live(brand,()=>$"{j.driven:0} m driven","bold light dark cab-driven");
            var pass=Box(dash,"cab-meter center");
            Live(pass,()=>$"{CeilToInt(Max(0,j.Lane.Length-j.metres))} m","condensed cab-number");
            Label(pass,"TO PASS END","eyebrow subtle");
            SkiPads();
            if(seated) wheelTick=()=>{
                float next=Clamp(j.offset/WorkOrder.SteeringLimit,-1,1)*.92f;
                if(next==rotation) return;
                rotation=next;
                brand.MarkDirtyRepaint();
            };

            void DrawCab(Painter2D pen,Vector2 size)
            {
                if(size.x<=0 || size.y<=0) return;
                float w=size.x,h=size.y;
                float scale=Min(1.3f,w/1080,h/670);
                float y=h-100;
                Color ink=new Color32(6,14,23,255),rim=new Color32(70,91,107,255),
                    steel=new Color32(32,48,62,255),amber=new Color32(255,168,51,255);
                void Line(Vector2 a,Vector2 b,float thickness,Color tint)
                {
                    pen.strokeColor=tint; pen.lineWidth=thickness;
                    pen.BeginPath(); pen.MoveTo(a); pen.LineTo(b); pen.Stroke();
                }
                void Ring(Vector2 c,float radius,float thickness,Color tint)
                {
                    pen.strokeColor=tint; pen.lineWidth=thickness;
                    pen.BeginPath(); pen.Arc(c,radius,0,360); pen.Stroke();
                }
                for(int s=-1;s<=1;s+=2)
                {
                    float edge=s==1?0:w;
                    Vector2 Pillar(float t,float inset=0)=>new(edge+s*scale*(68-53*t+inset),t*y);
                    Line(Pillar(-.1f),Pillar(1.1f),66*scale,ink);
                    Line(Pillar(-.1f),Pillar(1.1f),50*scale,steel);
                    Line(Pillar(-.1f,-18),Pillar(1.1f,-18),8*scale,new Color32(18,30,44,255));
                    Line(Pillar(-.1f,22),Pillar(1.1f,22),2*scale,rim);
                    for(int i=0;i<4;i++)
                    {
                        float t=i<2?.16f+i*.05f:.78f+(i-2)*.05f;
                        Ring(Pillar(t),4*scale,3*scale,rim);
                        Line(Pillar(t,-3),Pillar(t,3),2,ink);
                    }
                    Line(Pillar(.38f),Pillar(.38f,43),13*scale,ink);
                    Line(Pillar(.63f),Pillar(.63f,43),13*scale,ink);
                    Line(Pillar(.36f,43),Pillar(.65f,43),19*scale,ink);
                    Line(Pillar(.38f,43),Pillar(.63f,43),10*scale,amber);
                    Line(Pillar(.38f,46),Pillar(.63f,46),2*scale,new Color32(255,212,134,255));
                }
                Line(new(0,0),new(w,0),35,ink);
                Line(new(0,18),new(w,18),2,rim);
                Line(new(0,h-50),new(w,h-50),103,steel);
                Line(new(0,h-41),new(w,h-41),85,ink);
                Line(new(0,y),new(w,y),3,rim);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=w*.5f+s*w*.32f;
                    Line(new(x-96,y+9),new(x+96,y+9),7,ink);
                    Line(new(x-88,y+10),new(x+88,y+10),1,rim);
                }
            }
        }
    }
}
