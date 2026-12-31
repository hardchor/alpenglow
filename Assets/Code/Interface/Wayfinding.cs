using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        readonly List<Label> signs=new();
        readonly List<Rect> usedSigns=new();
        readonly List<(Rect box,object subject)> pickable=new();

        bool PickSign(Vector2 screen)
        {
            if(Root?.panel==null || IsTracking || Page=="Map") return false;
            var at=RuntimePanelUtils.ScreenToPanel(Root.panel,new Vector2(screen.x,Screen.height-screen.y));
            foreach(var sign in pickable)
            {
                if(!sign.box.Contains(at)) continue;
                switch(sign.subject)
                {
                    case WorkOrder j when Game.Job(j.run)==j: Track(Watch.Crew,j.run); return true;
                    case Rescue r when Game.s.patrol==r: Track(Watch.Patrol); return true;
                    case Visitor p when Game.Person(p.id)==p: Follow(p.id); return true;
                    case Facility f: Inspect(f.id); return true;
                    case Chalet: Open("Nightlife"); return true;
                    case Incident: Open("Radio"); return true;
                }
            }
            return false;
        }
        VisualElement guides;
        Vector2 panelSize;
        Vector2 ToPanel(Vector2 pos,float up=0)
        {
            var v=view.WorldToViewportPoint(Game.Terrain.Ground(pos,up));
            if(v.z<=0) return new(-5000,-5000);
            return new(v.x*panelSize.x,(1-v.y)*panelSize.y);
        }
        void AddGuides()
        {
            signs.Clear(); pickable.Clear();
            guides=Box(holder,"overlay");
            if(trails || Page=="Plans" || Page=="Draw" || Page=="Inspect" || Page=="Sites" || Page==null)
                guides.generateVisualContent+=context=>RouteOverlay(context.painter2D);
        }
        partial void Overlay()
        {
            wheelTick?.Invoke();
            if(room!=null) { DayTags(); return; }
            if(Race!=null) { RaceOverlay(); return; }
            if(Title || Page=="Photo" || IsTracking || guides==null || Page=="Map") return;
            panelSize=Root.contentRect.size;
            if(panelSize.x<=1 || panelSize.y<=1) return;
            bool plan=Page=="Plans",draw=Page=="Draw";
            guides.MarkDirtyRepaint();
            usedSigns.Clear(); pickable.Clear();
            int number=0;
            var eye=view.transform.position;
            void Sign(Vector2 pos,string title,Color background,float height=4,float dy=-24,
                object owner=null,float reach=0,float rise=0)
            {
                float alpha=1;
                Vector3 target=default;
                if(reach>0)
                {
                    target=Game.Terrain.Ground(pos,rise);
                    alpha=Sightlines.Opacity(reach,Vector3.Distance(target,eye),Vector2.Distance(pos,centre),pitch);
                    if(alpha<.12f) return;
                }
                var point=ToPanel(pos,height)+Vector2.up*dy;
                float w=24+title.Length*7.7f;
                Rect box=new(point.x-w*.5f,point.y-13,w,26);
                if(box.xMin<(Page==null?15:416) || box.yMin<88 || box.xMax>panelSize.x-11 || box.yMax>panelSize.y-103) return;
                if(box.xMax>panelSize.x-292 && box.yMin<145 || !compactView && box.xMax>panelSize.x-82 && box.yMax>panelSize.y-338) return;
                if(Page==null && box.xMin<320 && (box.yMax>panelSize.y-155 || !compactView && box.yMin<165)) return;
                foreach(var seen in usedSigns) if(seen.Overlaps(box)) return;
                if(reach>0 && !world.Sight.Clear(eye,target,owner)) return;
                usedSigns.Add(box);
                if(owner!=null) pickable.Add((box,owner));
                if(signs.Count==number) signs.Add(Label(guides,"","world-label bold"));
                var tag=signs[number++];
                tag.style.display=DisplayStyle.Flex;
                tag.style.left=point.x; tag.style.top=point.y;
                tag.style.backgroundColor=background;
                tag.style.opacity=alpha;
                tag.userData=owner;
                if(tag.text!=title) tag.text=title;
            }
            if(plan)
            {
                var q=map.routes[Selected];
                Sign(q.bottom,q.name+"    BASE",Ink);
                Sign(q.top,"SUMMIT    +"+RoundToInt(Game.Terrain.Height(q.top)-Game.Terrain.Height(q.bottom))+" m",Ink);
                Sign(q.Centre(q.distance*.42f),q.piste,PisteColor(q.grade));
            }
            if(draw)
            {
                if(pins.Count>0) Sign(pins[0],item.IsLift?"BASE":"START",Ink);
                if(site!=null) Sign(site.pos,draftIssue==null?item.name:"Cannot build",draftIssue==null?Ink:Tangerine,8);
                if(draft!=null) Sign(item.IsLift?draft.top:draft.line[^1],
                    draftIssue==null?Money(DraftPrice):"Check route",draftIssue==null?Ink:Tangerine);
            }
            if(Page=="Inspect" && Active is Lift active && range>150)
            {
                Sign(active.bottom,active.name,Ink); Sign(active.top,"SUMMIT",Ink);
            }
            if(showLabels && !draw && !plan)
            {
                var s=Game.s;
                var incident=s.incident;
                if(incident!=null && Game.Get(incident.facility) is Facility f)
                    Sign(f.Point,incident.avalanche?"Avalanche  /  "+incident.phase:"Power  /  "+incident.phase,
                        Tangerine,10,-22,incident,165,incident.avalanche?1.4f:9.5f);
                foreach(var j in s.jobs)
                    if(j.Visible) Sign(j.pos,(j.Working?"AG 660":"AG 660    II")+$"   {j.Progress:P0}",Tangerine,3,-18,j,92,2.2f);
                if(s.patrol is Rescue patrol) Sign(patrol.pos,"Ski patrol",Tangerine,3,-23,patrol,138,1.8f);
                // Falls last only a few seconds. Make the rider selectable
                // from the normal valley view before showing nearby chatter.
                if(range<520)
                    foreach(var p in s.people)
                    {
                        if(p.mode==Activity.Fall || p.mode==Activity.Stranded)
                        {
                            string text=p.mode==Activity.Fall?p.Reaction(s)??"Fall":p.injured?"Injured":"Pickup";
                            Sign(p.pos,p.name+"    "+text,Tangerine,1,-17,p,510,.55f);
                        }
                        else if(range<130 && p.PhysicallyHere && p.Reaction(s) is string words)
                            Sign(p.pos,p.name+"    "+words,Ink,2,-19,p,66,1.3f);
                    }
                if(range<130)
                {
                    // Show a short-lived comment once at the guest's current location.
                    foreach(var review in s.reviews)
                    {
                        if(review.elapsed==0 || s.elapsed-review.elapsed>10*Season.Hz) break;
                        var p=Game.Person(review.person);
                        if(p==null || !p.PhysicallyHere || p.mode==Activity.Break || p.Reaction(s)!=null) continue;
                        var at=world.Position(Game,p,Paused?1:(float)pending);
                        Vector2 pos=new(at.x,at.z);
                        float deck=at.y-Game.Terrain.Height(pos);
                        Sign(pos,p.name+"    "+review.cause,review.mood<60?Tangerine:Ink,2+deck,-15,p,44,1.25f+deck);
                    }
                }
                foreach(var l in s.lifts)
                    Sign(l.bottom,l.name+(l.waiting==0?"":$"    {l.waiting} waiting"),l.Open?Ink:Tangerine,10,-12,l,180,7.6f);
                foreach(var r in s.runs)
                    Sign(r.Point,(r.minimum<16?"LOW SNOW   ":r.packed>0 && r.packed==r.visits?"GROOMED   ":"")+r.name,
                        r.Open?PisteColor(r.type):Tangerine,1,-10,r,155,.3f);
                foreach(var b in s.buildings)
                {
                    if(b.type=="plaza") Sign(b.pos,b.name,Ink,1,-14,b,175,.6f);
                    else if(b.spec.Service || b.type=="gate")
                    {
                        float rise=(b.type=="bench"?1.5f:5.8f)+(b.type=="lodge" || b.type=="gate"?2.83f:0)+(b.level>=3?2.83f:0);
                        Sign(b.pos,b.name,b.Open?Ink:Tangerine,rise+3,-13,b,102,rise);
                    }
                }
                foreach(var c in Game.clubs) Sign(c.at,c.apres,Ink,7,-13,c,135,2.1f);
                if(range>160)
                {
                    foreach(var t in map.towns) Sign(t.At,t.name.ToUpperInvariant(),Ink,19,15,null,305,5);
                    foreach(var summit in map.peaks) Sign(summit.At,summit.name+"   "+summit.metres+" m",Ink,11,-22,null,260,.6f);
                }
            }
            for(int i=number;i<signs.Count;i++) signs[i].style.display=DisplayStyle.None;
        }
        void RouteOverlay(Painter2D pen)
        {
            if(panelSize.x<1 || panelSize.y<1) return;
            bool draw=Page=="Draw",plan=Page=="Plans";
            Route q=plan?map.routes[Selected]:draw?draft:null;
            pen.lineJoin=LineJoin.Round; pen.lineCap=LineCap.Round;
            void Dot(Vector2 pos,float up,Color color,float radius=5)
            {
                var v=ToPanel(pos,up);
                if(v.x<0 || v.y<0 || v.x>panelSize.x || v.y>panelSize.y) return;
                pen.BeginPath(); pen.fillColor=color; pen.strokeColor=Color.white;
                pen.lineWidth=1.6f; pen.Arc(v,radius,0,360); pen.Fill(); pen.Stroke();
            }
            void Cable(Route cable,Color tint,float alpha)
            {
                var a=ToPanel(cable.bottom,2); var b=ToPanel(cable.top,2);
                if(a.x>-4900 && b.x>-4900)
                {
                    tint.a=alpha;
                    pen.BeginPath(); pen.strokeColor=tint; pen.lineWidth=2.3f;
                    pen.MoveTo(a); pen.LineTo(b); pen.Stroke();
                }
                Dot(cable.bottom,2,tint); Dot(cable.top,2,tint);
            }
            void Link(Vector2 first,Vector2 second,Color tint,float weight)
            {
                Vector2 a=ToPanel(first,.34f),b=ToPanel(second,.34f);
                if(a.x<=-4900 || b.x<=-4900 || a.x<0 && b.x<0 || a.x>panelSize.x && b.x>panelSize.x ||
                    a.y<0 && b.y<0 || a.y>panelSize.y && b.y>panelSize.y) return;
                pen.strokeColor=tint; pen.lineWidth=weight;
                pen.BeginPath(); pen.MoveTo(a); pen.LineTo(b); pen.Stroke();
            }
            if(site!=null && (draw || Page=="Sites"))
            {
                if(site.type=="cannon")
                {
                    foreach(var run in Game.s.runs)
                    {
                        if(!run.path.Near(site.pos,Season.GunRange+104)) continue;
                        float step=run.path.distance/run.Sections;
                        for(int i=0;i<run.Sections;i++)
                        {
                            bool on=run.served[i],add=Season.InRange(run,i,site.pos);
                            if(!on && !add && i%4>=2) continue;
                            Color color=on?new Color32(9,155,119,255):add?new Color32(37,133,250,255):Ink;
                            Link(run.path.Centre(step*i),run.path.Centre(step*(i+1)),color,on || add?5.4f:2);
                        }
                    }
                }
                else if(site.spec?.Service==true && NearestExit(site.pos) is Piste run)
                {
                    var end=run.Finish;
                    float gap=Vector2.Distance(site.pos,end);
                    int n=Clamp(CeilToInt(gap/3),6,110);
                    for(int i=0;i<n;i+=2)
                        Link(Vector2.Lerp(site.pos,end,(float)i/n),Vector2.Lerp(site.pos,end,(float)(i+1)/n),gap<93?Ink:Tangerine,2.4f);
                    Dot(end,.5f,PisteColor(run.type));
                }
            }
            if(draw && item.IsLift)
            {
                // Both banks share the same base-band limits used for the route graph.
                foreach(int band in Valley.BaseLimits)
                    for(int i=-1080;i<1080;i+=12)
                    {
                        if(Abs(i-centre.x)>range*1.5f+20) continue;
                        Link(map.Beside(i,band),map.Beside(i+6,band),new Color(.12f,.42f,.5f,.64f),1.75f);
                    }
            }
            if(q!=null)
            {
                var warning=draw && draftIssue!=null;
                if(plan || item.IsLift) Cable(q,warning?Tangerine:Ink,.87f);
                if(plan || item.IsTrail)
                {
                    Color tint=warning && q.climb<=2.65f?Tangerine:PisteColor(q.grade);
                    var fill=tint;
                    fill.a=.21f;
                    pen.BeginPath(); pen.fillColor=fill; pen.strokeColor=tint; pen.lineWidth=1.86f;
                    int count=Clamp(CeilToInt(q.distance/4),8,260);
                    bool clear=true;
                    for(int i=0;i<2*(count+1);i++)
                    {
                        bool first=i<=count;
                        float t=(first?i:2*count+1-i)/(float)count;
                        var v=ToPanel(q.Point(t*q.distance,(first?1:-1)*q.width*.5f),.34f);
                        if(v.x<-4900) {clear=false;break;}
                        if(i==0) pen.MoveTo(v); else pen.LineTo(v);
                    }
                    if(clear) { pen.ClosePath(); pen.Fill(FillRule.NonZero); pen.Stroke(); }
                    if(q.climb>2.65f)
                    {
                        for(float d=q.lowPoint;d<q.crest;d+=2) Link(q.Centre(d),q.Centre(Min(q.crest,d+2)),Tangerine,5);
                        Dot(q.Centre(q.lowPoint),.55f,Tangerine);
                        Dot(q.Centre(q.crest),.55f,Tangerine);
                    }
                    Dot(q.line[0],.4f,tint); Dot(q.line[^1],.4f,tint);
                }
            }
            if(draw)
            {
                foreach(var pin in pins) Dot(pin,.3f,Ink,5.4f);
                foreach(var lift in Game.s.lifts) { Dot(lift.bottom,0,Ink); Dot(lift.top,0,Ink); }
            }
            if(trails && !draw && !plan)
            {
                foreach(var run in Game.s.runs)
                {
                    var path=run.path;
                    var color=run.Open?PisteColor(run.type):Tangerine;
                    for(int i=1;i<path.line.Length;i++)
                    {
                        Link(path.line[i-1],path.line[i],Color.white,6);
                        Link(path.line[i-1],path.line[i],color,3.5f);
                    }
                }
                foreach(var lift in Game.s.lifts) Cable(lift.cable,Ink,.9f);
            }
            else if(showLabels && range>230 && !draw && !plan)
                foreach(var l in Game.s.lifts) Cable(l.cable,Ink,Clamp01((range-230)/420)*.64f);
        }
    }
}
