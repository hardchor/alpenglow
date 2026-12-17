using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable SkiTour()
        {
            g.Play(true);
            g.Speed(0);
            g.ChoosePlan(0);
            yield return wait;
            Click("tours");
            yield return wait;
            var s=g.Game;
            var b=s.s.tours;
            var field=g.Root.Q<TextField>("tour-name");
            Check(field!=null && b.stages.Count==2 && b.stages[0].stop>0 && s.TourReady,"sample ride and lunch");
            Picture("tour");
            yield return null;
            field.Focus();
            yield return wait;
            var typer=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(typer,new KeyboardState(Key.G));
                yield return wait;
                InputSystem.QueueStateEvent(typer,new KeyboardState());
                Check(g.Page=="Tours","typing a tour name never opens a race");
                field.value="Two banks";
                field.Blur();
            }
            finally { InputSystem.RemoveDevice(typer); }
            Click("drop-stage-1");
            yield return wait;
            var second=s.net.trips.Find(o=>o.Includes(s.s.runs[1].id));
            Click("stage-"+second.key);
            yield return wait;
            Check(b.name=="Two banks" && b.stages.Count==2 && s.RouteFor(b.stages[1])==second,"tour edits");
            var cash=s.s.cash;
            Click("tour-board");
            g.Speed(0);
            yield return wait;
            var player=s.CurrentTour;
            Check(g.Page=="Follow" && g.Manual && player==g.Following && player.board && s.s.cash==cash,"tour start");
            for(int i=0;i<3200 && (player.mode!=Activity.Lift || player.metres<76);i++) s.Step();
            yield return wait; yield return wait;
            Check(g.Passenger && player.metres>=76,"lift at passenger height");
            Picture("passenger");
            yield return null;
            Click("passenger");
            yield return wait;
            Check(!g.Passenger && g.Manual,"chase view on a chair");
            Picture("chair");
            yield return null;
            Check(g.Save(false),"save in mid air");
            g.Play(true,true);
            g.Open("Tours");
            yield return wait;
            Click("resume-tour");
            g.Speed(0);
            yield return wait;
            s=g.Game;
            Check(s.CurrentTour.id==player.id && g.Following==s.CurrentTour && g.Passenger && g.Manual,"resume seat and controls");
            player=s.CurrentTour;
            for(int i=0;i<2400 && player.mode!=Activity.Ski;i++) s.Step();
            yield return wait; yield return wait;
            Check(player.mode==Activity.Ski && !g.Passenger && g.Root.Q("ski-left")!=null,"tour skier has steering");
            Picture("tour-run");
            yield return null;
            var control=new Control(player.id,0,false,false);
            for(int i=0;i<1520 && player.mode!=Activity.Break;i++) s.Step(control);
            yield return wait;
            Check(player.mode==Activity.Break && player.meal==s.s.tours.stages[0].stop,"player restaurant visit");
            Picture("tour-lunch");
            yield return null;
            int meal=player.meal, seat=player.seat, orders=s.s.meals;
            Check(g.Save(false),"save lunch during service");
            g.Play(true,true);
            g.Open("Tours");
            yield return wait;
            Click("resume-tour");
            g.Speed(0);
            yield return wait;
            s=g.Game;
            player=s.CurrentTour;
            Check(g.Manual && player.meal==meal && player.seat==seat && player.mode==Activity.Break && player.speed==0 &&
                s.s.meals==orders && !g.Passenger,"one lunch, same table, no second bill");
            // Look from every bench without displacing a diner in the simulation.
            for(int i=0;i<8;i++)
            {
                if(i==seat) continue;
                var mate=s.s.people.Find(p=>p.mode==Activity.Break && p.service==meal && p.seat==i);
                if(mate!=null) mate.seat=seat;
                player.seat=i;
                g.Follow(player.id);
                yield return wait;
                Picture("terrace-"+i);
                yield return null;
                if(mate!=null) mate.seat=i;
                player.seat=seat;
            }
            g.Follow(player.id);
            for(int i=0;i<3300 && player.tour?.at==0;i++) s.Step(control);
            for(int i=0;i<1180 && player.trip?.ski==true && s.CrossingHeight(player)<5.77f;i++) s.Step();
            yield return wait; yield return wait;
            Check(player.trip?.ski==true && s.CrossingHeight(player)>5.7f && player.tour?.at==1 && g.Manual,"snow bridge after lunch");
            Picture("tour-bridge");
            yield return null;
            var crossing=player.pos;
            Check(g.Save(false),"save during the bridge transfer");
            g.Play(true,true);
            g.Open("Tours");
            yield return wait;
            Click("resume-tour");
            g.Speed(0);
            yield return wait;
            s=g.Game;
            player=s.CurrentTour;
            Check(g.Manual && player.trip?.ski==true && s.CrossingHeight(player)>5.7f && player.pos==crossing &&
                player.tour.at==1 && player.laps==1,"same crossing after reload");
            for(int i=0;i<4100 && player.tour!=null && player.mode!=Activity.Ski;i++) s.Step(control);
            Check(player.mode==Activity.Ski && player.tour?.at==1 && g.Manual,"take control for the second descent");
            for(int i=0;i<2180 && player.tour!=null;i++) s.Step(control);
            yield return wait; yield return wait;
            Check(player.tour==null && player.laps==2 && s.s.tours.finished==1 && !g.Manual &&
                g.Root.Q("ski-left")==null,"finished and handed back");
            Picture("tour-finish");
            yield return null;
            g.Play(true);
            g.Speed(0);
            var gondola=GondolaRider();
            g.Follow(gondola.id);
            yield return wait;
            Click("passenger");
            yield return wait;
            Check(g.Passenger,"gondola passenger");
            Picture("gondola");
            yield return null;
        }
    }
}
