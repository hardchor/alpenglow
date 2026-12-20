using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        public void ChoosePlan(int i)
        {
            resetScroll=true;
            Selected=(i+map.routes.Length)%map.routes.Length;
            ShowPlans();
            Frame(map.routes[Selected],true,true);
        }
        void ShowPlans()
        {
            Open("Plans");
            var q=map.routes[Selected];
            var quote=Game.Plan(Selected);
            world.Preview(q,quote.lift,quote.run,quote.Valid);
        }
        public void Purchase()
        {
            if(!Game.Build(Selected)) { Notify(Game.Message); return; }
            dirty=true;
            var l=Game.s.lifts.Find(x=>x.plan==Selected);
            Focused=l.id;
            Open("Inspect");
        }

        string drawing,draftIssue,snapped;
        Product item;
        float width,rotation;
        Vector2 cursor;
        readonly List<Vector2> pins=new();
        Route draft;
        Building site;
        readonly Stack<Vector2[]> history=new();
        bool locked,surveying,stroke,pinnedValid;
        int pinnedCost;
        Vector2 cursorRay;
        float nextSurvey;
        int DraftPrice => item.IsLift?draft?.liftPrice??item.cost:item.IsTrail?draft?.cost??item.cost:item.cost;
        public void BeginDraft(string type)
        {
            Unfollow();
            Open("Draw");
            drawing=type; item=map.Product(type);
            pins.Clear(); history.Clear(); pinnedValid=surveying=stroke=false;
            cursorRay=new Vector2(float.PositiveInfinity,0);
            rotation=yaw+180;
            width=item.size;
            cursor=centre;
            site=null; draft=null; locked=false;
            draftIssue=item.IsLift?"Choose the lower station":item.IsTrail?"Choose a summit or piste":"Choose a plot";
            nextSurvey=0;
            world.Preview(null,false,false,true);
            needsHud=true;
        }
        void CancelDraft()
        {
            drawing=null; item=null; draft=null; site=null; snapped=null; pins.Clear();
            history.Clear();
            pinnedValid=locked=surveying=stroke=false;
        }
        public void UndoPin()
        {
            if(item==null) return;
            locked=stroke=false;
            if(history.Count>0)
            {
                pins.Clear();
                pins.AddRange(history.Pop());
                locked=item.IsLift && pins.Count>1;
            }
            else if(pins.Count>0) pins.RemoveAt(pins.Count-1);
            site=null; snapped=null;
            Calculate(false);
            needsHud=true;
        }
        void StopSurvey()
        {
            if(!surveying || item==null || !item.IsTrail && !item.IsLift) return;
            snapped=null;
            Calculate(false);
            cursorRay=new Vector2(float.PositiveInfinity,0);
        }
        void Trace(Vector2 pixel,bool finish)
        {
            if(!stroke)
            {
                if(!Raycast(pressPoint,out var start) || !map.Inside(start)) return;
                history.Push(pins.ToArray());
                stroke=true;
                var first=Magnet(start);
                if(pins.Count<512 && (pins.Count==0 || Vector2.Distance(first,pins[^1])>3.1f)) pins.Add(first);
            }
            if(Raycast(pixel,out var p) && map.Inside(p))
            {
                cursor=finish?Magnet(p):p;
                float gap=Vector2.Distance(cursor,pins[^1]);
                if(pins.Count<512 && gap>(finish?3.1f:14f)) pins.Add(cursor);
                else if(finish && pins.Count>1 && gap<=3.1f && Vector2.Distance(cursor,pins[^2])>3.1f) pins[^1]=cursor;
            }
            if(finish) FinishTrace();
            else if(Time.unscaledTime>nextSurvey)
            {
                Calculate(false);
                nextSurvey=Time.unscaledTime+.052f;
            }
        }
        void FinishTrace()
        {
            stroke=false;
            Calculate(false);
            needsHud=true;
        }
        void Reshape(string choice)
        {
            StopSurvey();
            if(draft==null || !item.IsTrail) return;
            var result=Game.Revise(draft,choice);
            if(result==null)
            {
                Notify(choice=="detour"?"No clear detour. Move a bend or trim the route.":"This section is too short");
                return;
            }
            history.Push(pins.ToArray());
            pins.Clear();
            pins.AddRange(result);
            cursor=pins[^1];
            Calculate(false);
            Frame(draft,false,true);
            needsHud=true;
        }
        void Extend(Piste old)
        {
            BeginDraft(old.type);
            pins.Add(old.Finish);
            width=old.width;
            CentreOn(old.Finish,Max(124,old.path.distance*.8f),Yaw(old.path.Direction(old.path.distance)),54);
            Calculate(false);
        }
        Vector2 Magnet(Vector2 p)
        {
            snapped=null;
            if(!(item.IsLift || item.IsTrail)) return p;
            float closest=Clamp(range*.023f,3.8f,15);
            var result=p;
            string title=null;
            void Test(Vector2 anchor,string name)
            {
                float distance=Vector2.Distance(p,anchor);
                if(distance>=closest) return;
                result=anchor; closest=distance; title=name;
            }
            if(item.IsTrail)
                foreach(var l in Game.s.lifts)
                {
                    Test(l.cable.SurfaceLift?l.cable.ReturnPin(true):l.top,l.name+" summit");
                    Test(l.cable.SurfaceLift?l.cable.ReturnPin(false):l.bottom,l.name+" base");
                }
            foreach(var r in Game.s.runs)
            {
                if(Route.IsSurface(item.key) || !r.path.Near(p,closest)) continue;
                var hit=r.path.Closest(p);
                Test(hit.metres<4?r.Start:r.path.distance-hit.metres<4?r.Finish:hit.point,r.name);
            }
            snapped=title;
            return result;
        }
        public void DraftAt(Vector2 point,bool commit)
        {
            if(item==null) return;
            if(!commit && (locked || Time.unscaledTime<nextSurvey || (cursorRay-point).sqrMagnitude<.046f)) return;
            cursorRay=point;
            nextSurvey=Time.unscaledTime+.041f;
            cursor=Magnet(point);
            if(commit)
            {
                if(!map.Inside(cursor)) { Notify("Stay inside the valley boundary"); return; }
                if(item.IsLift || item.IsTrail)
                {
                    if(pins.Count>0 && Vector2.Distance(pins[^1],cursor)<3.1f) { Notify("Extend the route a little farther"); return; }
                    if(pins.Count>=512) { Notify("Start the next section as a separate piste"); return; }
                    history.Push(pins.ToArray());
                    if(item.IsLift && pins.Count>1) pins.RemoveAt(1);
                    pins.Add(cursor);
                    locked=item.IsLift && pins.Count==2;
                }
                else locked=true;
            }
            Calculate(!commit && !locked);
            if(commit) needsHud=true;
        }
        void Calculate(bool hover)
        {
            if(item==null) return;
            surveying=hover;
            var pts=new List<Vector2>(pins);
            if(hover && pts.Count>0 && (cursor-pts[^1]).sqrMagnitude>4) pts.Add(cursor);
            draft=null; site=null;
            if(item.IsLift)
            {
                if(pts.Count>=2) draft=Route.Cable(map,pts[0],pts[1],drawing);
                draftIssue=pts.Count==0?"Choose the lower station":pts.Count==1?"Choose the upper station":Game.CheckLift(draft);
            }
            else if(item.IsTrail)
            {
                if(pts.Count>=2) draft=Route.Draw(map,pts,drawing,width);
                draftIssue=pts.Count==0?"Choose a summit or piste":pts.Count==1?"Add a bend or a finish":Game.CheckPiste(draft);
            }
            else
            {
                site=new Building {pos=cursor,yaw=rotation,type=drawing,spec=item};
                draftIssue=Game.CheckSite(cursor,drawing);
            }
            if(!hover)
            {
                pinnedValid=draftIssue==null && (item.IsLift || item.IsTrail?pins.Count>=2:locked);
                pinnedCost=DraftPrice;
            }
            world.Preview(draft,item.IsLift,item.IsTrail,draftIssue==null || pts.Count<2 && site==null,pins,site);
            nextText=0;
        }
        public void ConfirmDraft()
        {
            if(item==null || stroke) return;
            if(!item.IsLift && !item.IsTrail && !locked) { Notify("Click a site on the map first"); return; }
            Calculate(false);
            if(draftIssue!=null) { Notify(draftIssue); return; }
            Facility f;
            if(item.IsLift) f=Game.BuildCable(drawing,pins[0],pins[1]);
            else if(item.IsTrail) f=Game.BuildTrail(drawing,pins,width);
            else f=Game.Construct(site);
            if(f==null) { Notify(Game.Message); return; }
            dirty=true;
            Focused=f.id;
            Open("Inspect");
        }
        void SuggestSurface()
        {
            var line=Game.SurfaceSite(drawing,centre);
            if(line==null) { Notify("No clear slope found. Try placing the stations by hand."); return; }
            history.Push(pins.ToArray());
            pins.Clear();
            pins.Add(line.bottom);
            pins.Add(line.top);
            snapped=null;
            locked=true;
            Frame(line,true,false);
            Calculate(false);
            needsHud=true;
        }

        void DrawReturn(Lift lift)
        {
            BeginDraft("easy");
            if(lift.cable.SurfaceLift)
            {
                width=Route.ReturnWidth;
                pins.Add(lift.cable.ReturnPin(true));
                pins.Add(lift.cable.ReturnPin(false));
            }
            else pins.Add(lift.top);
            Frame(lift.cable,true,false);
            Calculate(false);
        }
        void SuggestCable(Piste run)
        {
            var proposal=Game.ConnectionFor(run);
            BeginDraft("chair");
            pins.Add(proposal?.bottom??run.Finish);
            pins.Add(proposal?.top??run.Start);
            locked=true;
            Calculate(false);
            Frame(draft,true,false);
        }
        void SurveySite(Building selected)
        {
            site=selected;
            CentreOn(site.pos,site.type=="cannon"?179:93,site.yaw-156,46);
            world.Preview(null,false,false,true,null,selected);
        }
        void BuySite()
        {
            var place=Game.Construct(site);
            if(place==null) { Notify(Game.Message); return; }
            dirty=true;
            Inspect(place.id);
        }
    }
}
