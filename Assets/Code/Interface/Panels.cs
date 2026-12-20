using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void Panels()
        {
            switch(Page)
            {
                case "Plans": PlanList(); break;
                case "Build": Catalogue(); break;
                case "Draw": DrawTools(); break;
                case "Sites": SiteList(); break;
                case "Inspect": InspectTools(); break;
                case "Manage": DirectoryPanel(); break;
                case "Race": Courses(); break;
                case "Free": FreeMenu(); break;
                default: OtherPanels(); break;
            }
        }
        partial void OtherPanels();
        void Done(bool ok,string error=null)
        {
            if(ok) Changed();
            else Notify(error??Game.Message??"Unavailable");
        }
        Button Line(string title,string right,Action click,string style="",string name=null)
        {
            var b=Act("",click,"row spread "+style,name??title);
            Label(b,title,"bold");
            Label(b,right,"mini");
            return b;
        }
        void Steps(string title,Func<string> value,Action remove,Action add)
        {
            var row=Box(body,"row smallbar");
            Label(row,title,"mini grow");
            Button(row,"−",remove,"small");
            var label=Live(row,value,"bold");
            label.style.width=77;
            label.style.unityTextAlign=TextAnchor.MiddleCenter;
            Button(row,"+",add,"small");
        }
        void PlanList()
        {
            var q=map.routes[Selected]; var quote=Game.Plan(Selected);
            var row=Row(body);
            Button(row,"‹",()=>ChoosePlan(Selected-1),"small","prev");
            Label(row,$"{Selected+1}   /   {map.routes.Length}     {q.town.ToUpperInvariant()}","eyebrow teal");
            Button(row,"›",()=>ChoosePlan(Selected+1),"small","next");
            Gap(body);
            var peak=Row(body);
            Label(peak,q.name,"big bold grow");
            Label(peak,Grade(q.grade).ToUpperInvariant(),"badge");
            Gap(peak);
            Glyph(peak,"fit","Show route on the mountain",()=>Frame(q,true,true),"locate-plan");
            Note(q.notes);
            Elevation(q);
            Stat("Length  /  Drop",$"{q.distance:0} m  /  {q.drop:0} m");
            Section("Build costs");
            Stat(q.type,quote.lift?Money(q.liftPrice):"Built");
            Stat($"{q.piste}  /  {Grade(q.grade)}",quote.run?Money(q.cost-q.liftPrice):"Built");
            if(quote.Valid)
            {
                Stat("Daily upkeep",Money(quote.daily));
                bool shortfall=Game.s.cash<quote.total;
                Stat(shortfall?"Still needed":"Balance after build",()=>Money(Math.Abs(Game.s.cash-quote.total)),shortfall?"red":"teal");
                Stat("At closing without sales",()=>Money(Game.AtClosing(quote.total,quote.daily)));
                var buy=Act("Build "+(quote.lift&&quote.run?"both":quote.run?"piste":"lift")+"    "+Money(quote.total),
                    Purchase,"large primary","buy");
                reads.Add(()=>{
                    bool affordable=Game.s.cash>=quote.total;
                    buy.SetEnabled(affordable);
                    if(affordable==shortfall) needsHud=true;
                });
                if(shortfall) Act("View financing",()=>{ Open("Finance");returnTo=()=>ShowPlans(); });
                else if(!Game.s.opening) Note("Your first connected circuit opens the resort. Guests buy a day pass at the ticket hall.");
            }
            else
            {
                Note(quote.issue);
                int land=Game.MissingRight(map.routes[Selected]);
                if(land>=0) Act("View rights    "+Game.LandName(land),()=>Browse(()=>ShowCareer(1)),"positive","land-rights");
                var l=Game.s.lifts.Find(l=>l.plan==Selected);
                var r=Game.s.runs.Find(r=>r.plan==Selected);
                if(l!=null) Act("Inspect "+l.name,()=>Inspect(l.id));
                if(r!=null) Act("Inspect "+r.name,()=>Inspect(r.id));
            }
            if(Game.s.runs.Count>0) Act(Game.CurrentTour==null?"Design a ski tour":"Resume or edit ski tour",()=>Open("Tours"),"positive","tours");
            Section("Across the Glemmtal");
            for(int i=0;i<map.routes.Length;i++)
            {
                int n=i;
                var route=map.routes[n];
                int cost=Game.Plan(n).total;
                var b=Act("",()=>ChoosePlan(n),"row menu-link"+(Selected==n?" selected":""),"plan-"+n);
                Art(b,"lifts","stat-symbol");
                var text=Box(b,"grow");
                Label(text,route.name,"bold");
                Label(text,$"{route.town}   /   {Grade(route.grade)}   /   {route.drop:0} m","mini subtle");
                var price=Label(b,cost==0?"Built":Money(cost),"bold gold");
                reads.Add(()=>price.EnableInClassList("red",cost>Game.s.cash));
            }
        }
        static string Grade(string type)=>type=="easy"?"Easy":type=="sport"?"Sport":"Expert";
        static string Category(Product p) => p.IsLift?"lifts":p.IsTrail?"runs":p.key=="cannon"?"snow":"village";
        void Catalogue()
        {
            Note(buildGroup switch {
                "lifts"=>"Place the base first. Connect the summit to a return piste.",
                "runs"=>"Start at the summit and draw downhill. Drag to sketch or click to add bends.",
                "snow"=>"Place cannons within 68 m of the piste. Blue shows the extra coverage.",
                _=>"Choose an item, then place it on the mountain. Drag to pan. Scroll to zoom."
            });
            string current=null;
            foreach(var p in map.Catalogue)
            {
                if(p.key=="gate") continue;
                if(buildGroup!=null && buildGroup!=Category(p)) continue;
                string group=Route.IsSurface(p.key)?"Surface lifts":p.IsLift?"Uphill":p.IsTrail?"Pistes":p.key is "cannon" or "pine" or "flag" or "bench"?"Outdoors":"Hospitality";
                if(group!=current) { current=group; Section(group); }
                void Place()
                {
                    if(p.key=="plaza") AllSites(p.key);
                    else BeginDraft(p.key);
                }
                Line(p.name,(p.IsLift || p.IsTrail?"From ":"")+Money(p.cost),Place,"","tool-"+p.key);
            }
            if(buildGroup=="village") LinkPage("Village life & suggested sites","village","Village");
            else if(buildGroup=="snow") LinkPage("Grooming & patrol","crew","Crew");
            else Act("Browse eight complete circuits",()=>ShowPlans(),"positive");
        }
        void DrawTools()
        {
            Note(Route.IsCarpet(item.key)?"Click the base, then the top. Choose a gentle slope, 14–120 m long. One rider at a time.":
                Route.IsSurface(item.key)?$"Click the base, then the top. Leave a clear tow path, 24–420 m long. {(item.size==2?"Two riders per bar.":"One rider per disc.")}":
                item.IsLift?"Click the base, then the summit. Drag to pan. Place both stations on the same bank.":
                item.IsTrail?"Click bends or drag downhill. Hold Shift to pan. Connect to a station or piste. Enter builds the pinned route.":
                "Click a plot to fix the position. Click elsewhere to move it.");
            if(Route.IsSurface(item.key))
            {
                if(pins.Count==0) Act("Find a slope",SuggestSurface,"positive","find-surface");
                Stat("Lift",Money(item.cost)+" + "+Money(item.MetrePrice)+" / m");
            }
            if(item.IsTrail)
                Steps("Width",()=>$"{width:0} m",()=>ChangeWidth(-1),()=>ChangeWidth(1));
            if(!item.IsLift && !item.IsTrail)
                Steps("Rotation",()=>$"{Repeat(rotation,360):0}°",()=>RotateDraft(-15),()=>RotateDraft(15));
            if(item.IsLift || item.IsTrail)
            {
                Stat("Survey pins",()=>pins.Count.ToString());
                Stat("Distance",()=>draft==null?"—":$"{(item.IsLift?draft.span:draft.distance):0} m");
                Stat(item.IsLift?"Rise":"Drop",()=>draft==null?"—":$"{(item.IsLift?map.Height(draft.top)-map.Height(draft.bottom):draft.drop):0.0} m");
                if(item.IsTrail)
                {
                    Stat("Uphill stretch",()=>draft==null?"—":$"{draft.climb:0.0} m");
                    if(pins.Count>0) Elevation();
                }
            }
            Stat("Construction",()=>Money(DraftPrice));
            Stat("Upkeep",Money(item.daily)+" / day");
            Stat("Close without sales",()=>Money(Game.AtClosing(DraftPrice,item.daily)));
            if(drawing=="cannon") CoverageGuide();
            Live(body,()=>snapped==null?"":$"On  {snapped}","mini teal");
            Live(body,()=>draftIssue??(surveying && !locked?"Preview    Click to set the position":"Ready to build"),"story bold");
            var build=Act("Build here",ConfirmDraft,"primary large","confirm-drawing");
            reads.Add(()=>
            {
                build.SetEnabled(!stroke && pinnedValid && Game.s.cash>=pinnedCost);
                build.text=surveying && pinnedValid?"Build pinned route   "+Money(pinnedCost):"Build here";
            });
            if(item.IsLift || item.IsTrail) Act("Undo",UndoPin,"","undo");
            if(item.IsTrail && pins.Count>1)
            {
                Note("Orange marks a climb above 2.65 m. Click the profile for a full view.");
                Pair("Try detour",()=>Reshape("detour"),"Reverse run",()=>Reshape("reverse"));
                if(draft?.climb>2.65f)
                    Pair("Start at crest",()=>Reshape("crest"),"Trim to dip",()=>Reshape("dip"));
            }
            if(item.Service || drawing=="cannon") Act("Show suggested sites",()=>AllSites(drawing),"positive");
            Act("Back to construction",()=>Open("Build"));
        }
        void ChangeWidth(int by) { width=Clamp(width+by,10,42); Calculate(false); }
        void RotateDraft(float by) { rotation+=by; Calculate(false); }

        List<Building> suggestions;
        string siteType;
        int siteIndex;
        void AllSites(string type,Piste run=null)
        {
            var list=new List<Building>();
            if(type=="plaza" || type=="cannon")
            {
                foreach(var r in Game.s.runs)
                    if(run==null || r==run) list.AddRange(type=="plaza"?Game.Plazas(r):Game.SnowSites(r));
                list.Sort((a,b)=>(a.pos-centre).sqrMagnitude.CompareTo((b.pos-centre).sqrMagnitude));
            }
            else list=Game.Plots(type,centre);
            if(list.Count==0)
            {
                Notify("No clear sites along these pistes");
                return;
            }
            CancelDraft();
            siteType=type; suggestions=list;
            Open("Sites");
            SelectSite(0);
        }
        void SelectSite(int index)
        {
            siteIndex=(index+suggestions.Count)%suggestions.Count;
            var selected=suggestions[siteIndex];
            selected.spec=map.Product(siteType);
            SurveySite(selected);
            needsHud=true;
        }
        void TurnSite(float by)
        {
            site.yaw+=by;
            world.Preview(null,false,false,true,null,site);
        }
        void CoverageGuide()
        {
            Stat("New snow cover",()=>site==null?"—":$"{Game.NewCoverage(site.pos):0} m");
            Note("Blue adds cover. Green is served. Dashes mark gaps. A cannon reaches 68 m.");
        }
        Piste NearestExit(Vector2 p)
        {
            float near=float.PositiveInfinity;
            Piste winner=null;
            foreach(var r in Game.s.runs)
            {
                if(!Game.net.active.Contains(r.id) || !map.Base(r.Finish) || map.Bank(p)!=map.Bank(r.Finish)) continue;
                float distance=Vector2.Distance(r.Finish,p);
                if(distance>=near) continue;
                winner=r; near=distance;
            }
            return winner;
        }
        void SiteList()
        {
            Label(body,site.spec.name,"big bold");
            var row=Row(body);
            Button(row,"‹",()=>SelectSite(siteIndex-1),"small");
            Label(row,$"{siteIndex+1}    /    {suggestions.Count}","eyebrow teal");
            Button(row,"›",()=>SelectSite(siteIndex+1),"small");
            Section(map.towns[map.District(site.pos.x)].name);
            if(siteType=="cannon") CoverageGuide();
            else if(siteType!="plaza")
            {
                Stat("Nearby runs",Game.Reach(site.pos).ToString());
                Stat("Exit on this bank",()=>NearestExit(site.pos) is Piste run?$"{Vector2.Distance(run.Finish,site.pos):0} m":"—");
                Steps("Rotation",()=>$"{Repeat(site.yaw,360):0}°",()=>TurnSite(-15),()=>TurnSite(15));
            }
            if(site.run!=0) Stat("Piste",Game.Trail(site.run)?.name);
            Stat("Daily upkeep",Money(site.spec.daily));
            Act("Build    "+Money(site.spec.cost),BuySite,"primary large","buy-site");
            if(siteType!="plaza") Act("Choose my own plot",()=>BeginDraft(siteType));
            Act("Back to construction",()=>Open("Build"));
        }
    }
}
