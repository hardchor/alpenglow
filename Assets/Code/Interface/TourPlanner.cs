using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        TextField nameField;
        bool EditingName()
        {
            if(nameField?.panel?.focusController?.focusedElement is not VisualElement el) return false;
            return el==nameField || nameField.Contains(el);
        }
        void Depart(bool board)
        {
            var p=Game.StartTour(board);
            if(p==null) { Notify("No departure available"); return; }
            dirty=true; toastUntil=0;
            Follow(p.id);
            Paused=false;
        }
        void TourPlanner()
        {
            var book=Game.s.tours;
            var stages=book.stages;
            var rider=Game.CurrentTour;
            var routes=stages.ConvertAll(Game.RouteFor);
            if(rider!=null)
            {
                Label(body,rider.tour.name,"story bold");
                Act("Resume my "+(rider.board?"snowboard":"ski")+" tour",()=>Depart(rider.board),"positive","resume-tour");
                Note("Edits apply to the next departure.");
            }
            Section("Tour name");
            nameField=Add(body,new TextField{name="tour-name",maxLength=32,value=book.name},"tour-name");
            nameField.RegisterValueChangedCallback(e=>{
                var value=e.newValue.Trim();
                book.name=value.Length==0?"Valley tour":value;
                dirty=true;
            });
            var field=nameField;
            field.RegisterCallback<FocusOutEvent>(_=>field.SetValueWithoutNotify(book.name));
            if(rider==null)
            {
                if(Game.TourReady)
                {
                    var r=Box(body,"row smallbar");
                    Button(r,"Ski it",()=>Depart(false),"grow positive","tour-ski"); Gap(r);
                    Button(r,"Snowboard",()=>Depart(true),"grow primary","tour-board");
                }
                else Note(stages.Count==0?"Add a complete route below.":Game.AfterHours?"Departures resume at 08:00.":
                    routes.Contains(null)?"Reopen or remove closed stages.":"The resort is at capacity.");
            }
            Line("Invite guests",book.guests?"Open":"Off",()=>{ book.guests=!book.guests; Changed(); },
                book.guests?"chosen":"","tour-guests");
            var visitor=Game.s.people.Find(p=>p.tour!=null && !p.tour.player);
            if(visitor!=null) Act("Follow "+visitor.name,()=>Follow(visitor.id),"","tour-guest");
            for(int i=0;i<stages.Count;i++)
            {
                var stage=stages[i];
                var route=routes[i];
                string link=i>0?Game.Connection(routes[i-1],route):"Start";
                if(link!="") Section(link);
                var row=Box(body,"row spread tour-stage");
                Label(row,$"{i+1}     "+stage.name,"grow bold story"+(route==null?" red":""));
                Gap(row);
                Button(row,"×",()=>{ stages.Remove(stage); Changed(); },"small","drop-stage-"+i);
                if(route==null) { Note("Closed"); continue; }
                var sites=Game.TourStops(route);
                if(stage.stop>0 && !sites.Exists(b=>b.id==stage.stop))
                    Act("Remove unavailable stop",()=>{ stage.stop=0; Changed(); });
                foreach(var b in sites)
                {
                    bool picked=stage.stop==b.id;
                    Line(b.name,picked?"Stop  ✓":"Stop  +",()=>{
                        stage.stop=picked?0:b.id; Changed();
                    },picked?"chosen":"","meal-"+i+"-"+b.id);
                }
            }
            Section($"Add a stage    {stages.Count} / {TourBook.Limit}");
            if(Game.net.trips.Count==0) Note("Open a lift and a route back to the valley.");
            else if(stages.Count==TourBook.Limit) Note("Remove a stage to make space.");
            else foreach(var trip in Game.net.trips)
            {
                var btn=Act("",()=>{ if(Game.AddStage(trip)) Changed(); },"tour-route","stage-"+trip.key);
                Label(btn,"+    "+Game.RouteName(trip),"story bold");
                Label(btn,$"{map.towns[map.District(Game.Chair(trip.First).bottom.x)].name}    /    {trip.distance:0} m    /    "+
                    (trip.skill==0?"Easy":trip.skill==1?"Sport":"Expert"),"mini teal");
            }
            Section("Valley passport");
            foreach(var place in map.towns)
                Stat(place.name,book.stamps.Contains(map.District(place.x))?"Stamped":"—","teal");
            Stat("My tours",()=>book.finished.ToString());
            Stat("Most villages in one tour",()=>book.best+" / "+map.towns.Length);
            Stat("Guest finishes",()=>book.visitors.ToString());
            Note("Each lift base earns a village stamp after the descent. A chosen stop needs a free seat. Start each stage before 17:00.");
            Act("Back to plans",()=>ChoosePlan(Selected));
        }

        readonly List<TourFork> forks=new();
        bool passenger;
        public bool Passenger=>passenger && Following?.mode==Activity.Lift;
        bool ChooseBranch(int i)
        {
            if(Page!="Follow" || i>=forks.Count || Following?.tour==null) return false;
            var next=forks[i];
            if(Game.ChangeBranch(Following,next.trip))
            {
                Notify("Turning onto "+Game.Get(next.id).name);
                Changed();
            }
            return true;
        }

        int TourKey()
        {
            var p=Following;
            if(p==null || Page!="Follow") return 0;
            int k=p.mode==Activity.Lift?1:0;
            if(p.tour==null) return k;
            k=System.HashCode.Combine(k,p.mode==Activity.Ski,p.tour.at,p.tour.name,p.tour.Current.key);
            foreach(var f in forks) k=System.HashCode.Combine(k,f.id,f.at);
            return k;
        }

        void RiderCard(Visitor p)
        {
            if(p.tour==null && p.mode!=Activity.Lift) return;
            var block=Box(Root,"tour-card dark capture");
            if(p.tour is TourRide t)
            {
                Label(block,t.name,"bold mint story");
                Label(block,$"STAGE   {t.at+1} / {t.stages.Count}","eyebrow gold");
                Label(block,t.Current.name,"mini light story");
                if(Game.Shop(t.Current.stop) is Building stop)
                    Live(block,()=>p.meal==stop.id?"Lunch    "+stop.name:"Stop    "+stop.name,"mini mint story");
                if(forks.Count>0)
                {
                    for(int i=0;i<Min(forks.Count,2);i++)
                    {
                        int n=i;
                        var f=forks[i];
                        var option=Button(block,"",()=>ChooseBranch(n),"row spread invert action","fork-"+n);
                        Label(option,$"{n+1}   {Game.Get(f.id).name}","bold light");
                        Live(option,()=>$"{Max(0,f.at-p.metres):0} m","mini gold");
                    }
                }
            }
            if(p.mode==Activity.Lift)
                Button(block,Passenger?"Chase view":"Passenger view",()=>{
                    passenger=!passenger; snapView=needsHud=true;
                },"invert action","passenger");
        }
    }
}
