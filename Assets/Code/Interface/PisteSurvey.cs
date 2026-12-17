using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        static readonly Color Groomed=new Color32(235,249,250,255), Tracks=new Color32(170,197,210,255),
            Bumps=new Color32(219,159,62,255), Glaze=new Color32(57,147,217,255), Earth=new Color32(103,91,67,255);

        (float along,float side,Vector2 point)? snowProbe;

        // Independent of the camera LOD. The preview and the physics read the same cells.
        void SnowProfile(Piste run)
        {
            var strip=Box(body,"survey-plot capture");
            strip.name="snow-strip";
            strip.pickingMode=PickingMode.Position;
            var survey=Game.snow.Inspect(run);
            int version=Game.snow.Version;
            float next=0;
            reads.Add(()=>{
                if(Time.unscaledTime<next || version==Game.snow.Version) return;
                next=Time.unscaledTime+.36f;
                survey=Game.snow.Inspect(run);
                version=Game.snow.Version;
                strip.MarkDirtyRepaint();
            });
            strip.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                float w=strip.contentRect.width,h=strip.contentRect.height;
                if(w<1 || h<1) return;
                const int rows=12,columns=80;
                for(int j=0;j<rows;j++)
                {
                    float d=((j+.5f)/rows-.5f)*run.width;
                    for(int i=0;i<columns;i++)
                    {
                        var point=run.path.Point((i+.5f)*run.path.distance/columns,d);
                        var c=Game.snow.At(point);
                        Color tint=Tracks;
                        if(c!=null)
                        {
                            tint=Color.Lerp(Tracks,Groomed,c.Ridges);
                            tint=Color.Lerp(tint,Bumps,Clamp01(c.rough*2));
                            tint=Color.Lerp(tint,Glaze,Clamp01(c.icy*2));
                            tint=Color.Lerp(tint,Earth,c.bare);
                        }
                        float x=i*w/columns,y=j*h/rows;
                        pen.BeginPath(); pen.fillColor=tint;
                        pen.MoveTo(new(x,y)); pen.LineTo(new(x+w/columns+.5f,y));
                        pen.LineTo(new(x+w/columns+.5f,y+h/rows+.5f)); pen.LineTo(new(x,y+h/rows+.5f));
                        pen.ClosePath(); pen.Fill();
                    }
                }
                if(snowProbe is {} p)
                {
                    var marker=new Vector2(Clamp(p.along/run.path.distance*w,6,w-6),Clamp((.5f+p.side/run.width)*h,6,h-6));
                    void Dot(float radius,Color tint)
                    {
                        pen.fillColor=tint; pen.BeginPath(); pen.Arc(marker,radius,0,360); pen.Fill();
                    }
                    Dot(6,Ink); Dot(4.5f,Color.white); Dot(3,Tangerine);
                }
            };
            void Select(float along,Vector2 point)
            {
                float side=Vector2.Dot(point-run.path.Centre(along),Valley.Right(run.path.Direction(along)));
                snowProbe=(along,side,point);
                strip.MarkDirtyRepaint();
                CentreOn(point,13,Valley.Yaw(run.path.Direction(along))-12,30);
                focusHeight=.38f;
            }
            strip.RegisterCallback<PointerDownEvent>(e=>{
                float metres=run.path.distance*Clamp01(e.localPosition.x/Max(1,strip.contentRect.width));
                float side=(Clamp01(e.localPosition.y/Max(1,strip.contentRect.height))-.5f)*run.width;
                Select(metres,run.path.Point(metres,side));
                e.StopPropagation();
            });
            var key=Box(body,"row spread");
            void Swatch(Color paint,System.Func<string> read)
            {
                var square=Box(key,"key-chip");
                square.style.backgroundColor=paint;
                Live(key,read,"mini");
            }
            Swatch(Bumps,()=>$"Bumps {survey.moguls}%");
            Swatch(Glaze,()=>$"Ice {survey.ice}%");
            Swatch(Groomed,()=>$"Combed {survey.cord}%");
            Swatch(Earth,()=>$"Bare {survey.bare}%");
            Live(body,()=>{
                if(snowProbe is not {} spot) return "Click a patch to inspect it. The summit is on the left.";
                float cm=Game.snow.At(spot.point)?.depth??run.Depth(spot.along);
                return $"{spot.along:0} m from start     {Depth(cm)} cm snow";
            },"note").name="snow-reading";
            Pair("Inspect snow",()=>Select(survey.worst,survey.point),"Whole piste",()=>{
                snowProbe=null;
                strip.MarkDirtyRepaint();
                Frame(run.path,false,true);
            },"positive");
        }

        void Elevation(Route plan=null)
        {
            var plot=Box(body,"survey-plot capture");
            plot.name=plan==null?"elevation":"plan-profile";
            plot.pickingMode=PickingMode.Position;
            Route last=null;
            reads.Add(()=>{
                if(plan!=null || last==draft) return;
                last=draft;
                plot.MarkDirtyRepaint();
            });
            plot.generateVisualContent+=ctx=>{
                var q=plan??draft;
                var pen=ctx.painter2D;
                float w=plot.contentRect.width,h=plot.contentRect.height;
                if(w<1 || h<1 || q==null || q.line==null) return;
                float floor=float.PositiveInfinity,peak=float.NegativeInfinity;
                foreach(var p in q.line)
                {
                    float y=map.Height(p); floor=Min(floor,y); peak=Max(peak,y);
                }
                Vector2 Point(int i)=>new((i+.5f)*w/101,h-6-(map.Height(q.Centre(q.distance*i/100))-floor)*(h-12)/Max(1,peak-floor));
                pen.BeginPath();pen.MoveTo(new Vector2(0,h));
                for(int i=0;i<=100;i++) pen.LineTo(Point(i));
                pen.LineTo(new Vector2(w,h));pen.ClosePath();
                pen.fillColor=new Color32(167,217,218,255);
                pen.Fill();
                pen.lineWidth=2.8f; pen.lineCap=LineCap.Round;
                for(int i=1;i<=100;i++)
                {
                    bool rise=q.climb>2.65f && q.distance*i/100>q.lowPoint && q.distance*(i-1)/100<q.crest;
                    pen.strokeColor=rise?Tangerine:Ink;
                    pen.BeginPath(); pen.MoveTo(Point(i-1)); pen.LineTo(Point(i));pen.Stroke();
                }
            };
            plot.RegisterCallback<PointerDownEvent>(e=>{
                if(plan!=null) Frame(plan,true,true);
                else
                {
                    StopSurvey();
                    if(draft!=null) Frame(draft,false,true);
                }
                e.StopPropagation();
            });
        }
    }
}
