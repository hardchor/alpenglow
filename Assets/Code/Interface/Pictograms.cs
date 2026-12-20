using System;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        // Web 54's badges, line icons and ridge, rasterised from the shared SVG artwork.
        static Texture2D Artwork(string id) => Resources.Load<Texture2D>("AlpineUI/"+id);
        static VisualElement Art(VisualElement parent,string id,string style)
        {
            var art=Box(parent,style);
            art.style.backgroundImage=new StyleBackground(Artwork(id));
            return art;
        }

        Button Glyph(VisualElement parent,string icon,string label,Action click,string id)
        {
            var b=Button(parent,"",click,"dial capture",id);
            Hint(b,label);
            Art(b,"i-"+icon,"glyph");
            return b;
        }

        void Hint(Button b,string label)
        {
            b.tooltip=label;
            Label hint=null;
            b.RegisterCallback<PointerEnterEvent>(_=>{
                if(hint!=null || b.panel==null || Title && titleSettings) return;
                hint=Label(Root,b.tooltip,"glyph-hint");
                var bounds=Root.WorldToLocal(b.worldBound);
                if(bounds.yMax+42>Root.layout.height) hint.style.bottom=Root.layout.height-bounds.yMin+6;
                else hint.style.top=bounds.yMax+6;
                if(bounds.center.x>Root.layout.width/2) hint.style.right=Max(4,Root.layout.width-bounds.xMax);
                else hint.style.left=Max(4,bounds.xMin);
            });
            b.RegisterCallback<PointerLeaveEvent>(_=>{
                hint?.RemoveFromHierarchy();
                hint=null;
            });
        }
        string PanelIcon() => Page switch {
            "Menu"=>"settings","Play"=>"skis","Manage" or "Facilities"=>"manage","Plans"=>"lifts",
            "Build"=>buildGroup switch { "snow"=>"snow","village"=>"village","lifts"=>"lifts",_=>"mountain" },
            "Race"=>"flag","Crew" or "Patrol"=>"crew","Help"=>"guide","Weather"=>"sun","Radio"=>"radio",
            "Guests" or "Bookings"=>"people","Reviews"=>"guide","SpaceMouse"=>"spacemouse",
            "Winter" or "Calendar"=>"calendar","Finance"=>"money","Visits"=>"share","Goals"=>"cup",
            "Map" or "Tours"=>"map","Village"=>"village","Nightlife"=>"bar","Transit"=>"transit",
            "Camera" or "Gallery"=>"cam","Music"=>"sound","Report"=>"finance",_=>"mountain"
        };

        // Remember the caller only for explicit drill-downs. Switching tools or
        // choosing a new subject on the mountain starts a new navigation path.
        Action returnTo;
        bool resetScroll,compactView,trails;
        float? restoreScroll;
        int settingsTab,pisteTab,crewTab;
        string buildGroup;
        string BuildTitle=>buildGroup switch {
            "lifts"=>"Lifts","runs"=>"Pistes","village"=>"Village","snow"=>"Snowmaking",_=>"Construction"
        };
        void Browse(Action visit)
        {
            string from=Page,group=buildGroup;
            float offset=scroll?.scrollOffset.y??0;
            var previous=returnTo;
            int tab=settingsTab,team=crewTab;
            visit();
            returnTo=()=>{
                Open(from);
                settingsTab=tab; crewTab=team; buildGroup=group;
                restoreScroll=offset;
                returnTo=previous;
            };
        }
        void BackPanel()
        {
            if(returnTo!=null) returnTo();
            else Open(null);
        }
        void MenuItem(string title,string icon,Action click,string id,string hint=null,Func<string> status=null)
        {
            var b=Act("",click,"row menu-link",id);
            Art(b,"i-"+icon,"glyph");
            Label(b,title,"bold grow");
            if(status!=null) Live(b,status,"mini subtle hint");
            else if(!string.IsNullOrEmpty(hint)) Label(b,hint,"mini subtle hint");
            Art(b,"i-next","chevron");
        }
        void LinkPage(string title,string icon,string page,string hint=null,string id=null,Func<string> status=null)
            => MenuItem(title,icon,()=>Browse(()=>Open(page)),id??"to-"+page,hint,status);

        void Tabs(string id,int current,Action<int> change,params string[] names)
        {
            var row=Box(body,"tabs row");
            for(int i=0;i<names.Length;i++)
            {
                int n=i;
                Button(row,names[i],()=>{
                    change(n); resetScroll=needsHud=true;
                },"tab grow"+(i==current?" selected":""),id+"-"+i);
            }
        }
        void Switch(string title,string icon,bool on,Action click,string id,string caption=null)
        {
            var b=Act("",click,"row menu-link",id);
            Art(b,"i-"+icon,"glyph");
            var copy=Box(b,"grow");
            Label(copy,title,"bold");
            if(caption!=null) Label(copy,caption,"mini subtle");
            b.tooltip=title+(on?" on":" off");
            Box(Box(b,on?"switch enabled":"switch"),"thumb");
        }
        void ToggleCompact()
        {
            compactView=!compactView;
            StoreSettings(); needsHud=true;
        }
        void ToggleTrails()
        {
            trails=!trails;
            if(trails && Game.s.runs.Count==0) Notify("Build a piste to see its route on the mountain.");
            needsHud=true;
        }
        void HomeView()
        {
            Open(null);
            SeeTown(2);
        }
        void GoalTicket()
        {
            var g=Game; var s=g.s;
            if(g.InCareer && !g.AfterHours) { CareerTicket(); return; }
            var b=Button(Root,"",()=>{
                if(g.AfterHours) { Open("Report"); return; }
                switch(s.goals)
                {
                    case 0: case 3: case 6: ShowPlans(); break;
                    case 2: case 7: Open("Village"); break;
                    case 4: Open("Crew"); break;
                    case 5: case 9: Open("Transit"); break;
                    default: Open("Goals"); break;
                }
            },"row ticket capture","goals");
            var icon=Art(b,"plans","ticket-icon");
            var copy=Box(b);
            var label=Label(copy,"","eyebrow");
            var name=Label(copy,"","bold");
            var reward=Label(b,"","bold reward");
            int previous=-1;
            reads.Add(()=>{
                int index=g.AfterHours?-2:s.goals;
                if(index==previous) return;
                previous=index;
                bool goal=index>=0 && index<map.goals.Length;
                icon.style.backgroundImage=new StyleBackground(Artwork(index switch {
                    -2 or 4=>"crew",0 or 3 or 6=>"plans",2 or 7=>"village",5 or 9=>"transit",_=>"cup"
                }));
                label.text=index==-2?"NIGHT SHIFT":index==0?"START HERE  /  PLANS":goal?"NEXT GOAL":"WEEK "+s.week;
                name.text=goal?map.goals[index].name:index==-2?"Daily report":"Glemmtal Cup";
                reward.text=goal?"+"+Money(map.goals[index].prize):"›";
            });
        }
    }
}
