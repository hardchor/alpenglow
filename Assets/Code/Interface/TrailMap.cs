using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        Texture2D mapTexture;
        VisualElement mapView;
        bool showLabels=true,mapCollapsed;
        static readonly Color Ink=new Color32(17,51,66,255);
        static readonly Color Tangerine=new Color32(248,89,29,255);
        static Color PisteColor(string grade) => grade switch {
            "easy"=>new Color32(0,125,133,255),"sport"=>new Color32(0,97,195,255),_=>new Color32(179,49,53,255)
        };
        Vector2 WorldUV(Vector2 p) => new(.5f+p.x/(map.halfX*2),.5f-p.y/(map.halfZ*2));
        Texture2D Relief()
        {
            if(mapTexture!=null) return mapTexture;
            int w=map.halfX*2/3,h=map.halfZ*2/3;
            mapTexture=new Texture2D(w,h,TextureFormat.RGBA32,true){name="Glemmtal trail map",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            var source=new Vector3(-.72f,.63f,.28f).normalized;
            Color pine=new Color32(117,170,164,255),valley=new Color32(193,222,210,255),snow=new Color32(234,245,251,255);
            for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    Vector2 at=new(3*i-map.halfX,3*j-map.halfZ);
                    float z=map.Height(at);
                    float x=map.Height(at-Vector2.right*5)-map.Height(at+Vector2.right*5);
                    float y=map.Height(at-Vector2.up*5)-map.Height(at+Vector2.up*5);
                    float shade=Vector3.Dot(source,new Vector3(x,9,y).normalized);
                    float contour=Abs(Repeat(z+10,20)-10)<.76f && z>12?.932f:1;
                    var baseColor=Color.Lerp(Color.Lerp(valley,pine,SmoothStep(0,1,(z-9)/39)),snow,SmoothStep(0,1,(z-43)/171));
                    var c=baseColor*((.81f+shade*.32f)*contour);
                    c.a=1;
                    pixels[j*w+i]=c;
                }
            mapTexture.SetPixels32(pixels); mapTexture.Apply(true,true);
            return mapTexture;
        }
        partial void MiniMap()
        {
            bool large=Page=="Map";
            mapView=null;
            if((mapCollapsed || compactView) && !large) return;
            var frame=Box(Root,(large?"bigmap":"map")+" dark capture");
            frame.pickingMode=PickingMode.Position;
            var title=Row(frame);
            Hint(Button(title,"GLEMMTAL",()=>Open(large?null:"Map"),"compact plain","toggle-map"),large?"Close map":"Valley map");
            Label(title,"N  ↑","eyebrow mint");
            Button(title,large?"×":"−",()=>{
                if(large) Open(null); else {mapCollapsed=true;StoreSettings();needsHud=true;}
            },"plain small");
            var chart=Box(frame,"chart");
            chart.pickingMode=PickingMode.Position;
            chart.style.backgroundImage=new StyleBackground(Relief());
            chart.name="relief";
            chart.generateVisualContent+=c=>DrawChart(chart,c.painter2D,large);
            mapView=chart;
            chart.RegisterCallback<PointerDownEvent>(e=>{
                var size=chart.contentRect.size;
                if(size.x<1 || size.y<1) return;
                Vector2 p=new(map.halfX*(2*e.localPosition.x/size.x-1),map.halfZ*(1-2*e.localPosition.y/size.y));
                centre=p; focusHeight=4; pitch=Max(39,pitch); range=Clamp(range,116,533);
                if(large) Open(null);
                e.StopPropagation();
            });
            if(large)
            {
                foreach(var town in map.towns)
                {
                    var text=Label(chart,town.name,"place bold");
                    var pos=WorldUV(town.At);
                    text.style.left=Length.Percent(pos.x*100);
                    text.style.top=Length.Percent(pos.y*100);
                }
                NoteLegend(frame);
            }
            reads.Add(()=>chart.MarkDirtyRepaint());
        }
        void NoteLegend(VisualElement frame)
        {
            var row=Box(frame,"row legend");
            foreach(string id in new[]{"easy","sport","steep","lift"})
            {
                var dot=Box(row,"key");
                dot.style.backgroundColor=id=="lift"?Ink:PisteColor(id);
                Label(row,id=="lift"?"Lift":Grade(id),"mini bold");
                Gap(row);
            }
            Label(row,"Click to visit","grow mini");
        }
        void DrawChart(VisualElement chart,Painter2D pen,bool large)
        {
            Vector2 size=chart.contentRect.size;
            if(size.x<1 || size.y<1) return;
            float width=large?2.45f:1;
            Vector2 P(Vector2 at)=>WorldUV(at)*size;
            pen.lineJoin=LineJoin.Round; pen.lineCap=LineCap.Round;
            void Dot(Vector2 pos,float radius,Color color)
            {
                pen.fillColor=color; pen.BeginPath(); pen.Arc(P(pos),radius,0,360); pen.Fill();
            }
            void Start(Vector2 from,Color color,float pixels)
            {
                pen.strokeColor=color; pen.lineWidth=pixels; pen.BeginPath(); pen.MoveTo(P(from));
            }
            void Run(Route path,Color color,float pixels)
            {
                Start(path.line[0],color,pixels);
                int step=Max(1,path.line.Length/(large?88:20));
                for(int i=step;i<path.line.Length;i+=step) pen.LineTo(P(path.line[i]));
                pen.LineTo(P(path.line[^1])); pen.Stroke();
            }
            void Cable(Route cable,Color color)
            {
                Start(cable.bottom,color,width);
                pen.LineTo(P(cable.top)); pen.Stroke();
                Dot(cable.bottom,width*1.72f,color); Dot(cable.top,width*1.72f,color);
            }
            for(int j=0;j<2;j++)
            {
                float offset=j==0?11:0;
                Start(map.Beside(-1180,offset),j==0?new Color32(27,163,185,255):Color.white,width*1.65f);
                for(int x=-1170;x<=1180;x+=10) pen.LineTo(P(map.Beside(x,offset)));
                pen.Stroke();
            }
            foreach(var r in Game.s.runs) Run(r.path,r.Open?PisteColor(r.type):Color.gray,width*1.7f);
            foreach(var l in Game.s.lifts) Cable(l.cable,l.Open?Ink:Color.gray);
            foreach(var b in Game.s.buildings) if(large && b.type!="pine") Dot(b.pos,width*.98f,b.Open?Ink:Color.gray);
            foreach(var t in map.towns)
            {
                Dot(t.At,width*2.7f,Ink); Dot(t.At,width*1.5f,Color.white);
            }
            if(Page=="Plans")
            {
                Run(map.routes[Selected],Tangerine,width*1.7f);
                Cable(map.routes[Selected],Tangerine);
            }
            if(Page=="Draw" && draft!=null)
            {
                if(item.IsLift) Cable(draft,Tangerine);
                if(item.IsTrail) Run(draft,Tangerine,width*1.7f);
            }
            foreach(var bus in Game.s.road) if(bus.Bus) Dot(bus.Position(map),width*1.1f,Tangerine);
            foreach(var j in Game.s.jobs) if(j.Visible) Dot(j.pos,2*width,Tangerine);
            if(room!=null) return;
            Vector2 f=Valley.Forward(yaw),rgt=Valley.Right(f);
            float d=Max(39,range*.62f);
            Start(centre-f*d*.45f-rgt*d*.37f,Ink,1.3f);
            pen.LineTo(P(centre+f*d*.58f-rgt*d*.62f));
            pen.LineTo(P(centre+f*d*.58f+rgt*d*.62f));
            pen.LineTo(P(centre-f*d*.45f+rgt*d*.37f));
            pen.ClosePath(); pen.fillColor=new Color(1,1,1,.28f); pen.Fill(); pen.Stroke();
            Dot(centre,large?6:4,Color.white); Dot(centre,large?4:2.5f,Tangerine);
        }
        partial void Chart()
        {
            Note("Click a point on the map or take a village shortcut. The outlined area follows your camera.");
            for(int i=0;i<map.towns.Length;i++)
            {
                int town=i;
                int count=Game.s.runs.FindAll(r=>map.District(r.Finish.x)==town).Count;
                Line(map.towns[i].name,count+(count==1?" run":" runs"),()=>{ SeeTown(town); Open(null); });
            }
            Section("Summits");
            foreach(var p in map.peaks) Line(p.name,p.metres+" m",()=>{ CentreOn(p.At,292,p.y>0?168:-13,32); Open(null); });
            Section("Display");
            Act(showLabels?"Mountain labels on":"Mountain labels off",()=>{showLabels=!showLabels;StoreSettings();needsHud=true;},showLabels?"chosen":"");
            if(!compactView) Act(mapCollapsed?"Show mini map":"Hide mini map",()=>{mapCollapsed=!mapCollapsed;StoreSettings();needsHud=true;});
        }
        partial void DisposeInterface()
        {
            if(mapTexture) Destroy(mapTexture);
            CloseAlbum();
        }
        partial void CloseAlbum();
    }
}
