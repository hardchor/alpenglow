using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        // Real menus and saves in an isolated editor session. Run separately
        // from the season test, which expects both save slots to start empty.
        IEnumerable Interface()
        {
            yield return wait;
            Picture("ui-title"); yield return null;
            Click("new"); yield return wait;
            var game=g.Game;
            double initial=game.s.cash;
            Check(g.Page=="Plans" && g.Root.Q("plan-profile")?.layout.height>40,"live elevation profile");
            Picture("ui-plan"); yield return null;
            Click("next"); yield return wait;
            Check(g.Selected==1 && game.s.cash==initial && game.s.runs.Count==0,"preview spends nothing");
            game.s.cash=100; yield return wait; yield return wait;
            Check(!g.Root.Q<Button>("buy").enabledInHierarchy && g.Root.Q("View financing")!=null,"shortfall blocks purchase");
            Picture("ui-shortfall"); yield return null;
            game.s.cash=initial;
            Click("close"); yield return wait;
            Picture("ui-opening"); yield return null;
            Click("goals"); yield return wait;
            Check(g.Page=="Plans","first goal opens lift plans");
            Click("prev"); yield return wait;
            Click("buy"); yield return wait;
            Check(game.s.lifts.Count==1 && game.s.runs.Count==1 && game.s.cash<initial,"build a circuit");
            g.Speed(0);
            Click("close"); yield return wait;
            Click("manage"); yield return wait;
            Click("to-Crew"); yield return wait;
            Click("crew-1"); yield return wait;
            Click("groom-"+game.s.runs[0].id); yield return wait;
            Check(g.Page=="Inspect" && g.Root.Q("Dispatch")!=null,"crew opens grooming");
            Picture("ui-grooming"); yield return null;
            Click("back"); yield return wait;
            Check(g.Page=="Crew" && g.Root.Q("groom-"+game.s.runs[0].id)!=null,"return to assignments");
            Click("back"); yield return wait;
            Check(g.Page=="Manage","crew returns to management");
            g.Inspect(game.s.runs[0].id); yield return wait;
            Check(g.Root.Q("snow-strip")!=null,"piste starts on snow");
            Picture("ui-snow"); yield return null;
            Click("piste-2"); yield return wait;
            Check(g.Root.Q("Suggest a plaza")!=null && g.Root.Q("snow-strip")==null,"route tools separated");
            Picture("ui-route"); yield return null;
            Click("menu"); yield return wait;
            var slider=g.Root.Q<SliderInt>("volume-Master");
            slider.value=36;
            Check(slider.Q(className:"volume-fill")?.style.width.value.value==36,"master slider fill follows value");
            Click("toggle-sound"); yield return wait;
            Click("toggle-sound"); yield return wait;
            Check(g.Root.Q<SliderInt>("volume-Master").value==36,"mute keeps master volume");
            Picture("ui-settings"); yield return null;
            Click("settings-1"); yield return wait;
            Check(g.Root.Q("spacemouse")!=null,"controls include SpaceMouse");
            Picture("ui-controls"); yield return null;
            Click("settings-2"); yield return wait;
            Click("save-now"); yield return wait;
            Check(Season.Restore(game.map,File.ReadAllText(g.SavePath)).s.lifts.Count==1,"save slot contains the lift");
            Picture("ui-saves"); yield return null;
            g.Play(false,true); yield return wait;
            Check(g.Game.s.runs.Count==1 && g.Paused,"reopen built season");
            g.Play(true); g.Speed(0); yield return wait;
            Check(g.Root.Q("relief")!=null,"sample mini map");
            Check(g.Root.Q("trails").worldBound.xMax<g.Root.Q("plans").worldBound.xMin,"actions clear of toolbar");
            Check(g.Root.Q("pause").resolvedStyle.backgroundColor.a>.9f,"pause highlight is visible");
            Picture("ui-valley"); yield return null;
            foreach(string page in new[]{"play-menu","manage","lifts","runs","village","snowmaking","mountain"})
            {
                Click(page); yield return wait;
                Check(g.Root.Q("close")!=null && g.Page!=null,page+" opens a panel");
                Picture("ui-"+page); yield return null;
                Click("close"); yield return wait;
            }
            Click("play-menu"); yield return wait;
            Click("to-Crew"); yield return wait;
            Check(g.Page=="Crew" && g.Root.Q("groom-"+g.Game.s.runs[0].id)!=null,"play goes straight to piste assignments");
            Click("close"); yield return wait;
            Click("manage"); yield return wait;
            Check(g.Root.Q("to-Guests").Query<Label>().ToList().Any(l=>l.text==g.Game.s.people.Count+" in resort"),"manage shows current guest count");
            Click("to-Finance"); yield return wait;
            Click("back"); yield return wait;
            Check(g.Page=="Manage","finance returns to management");
            Click("close"); yield return wait;
            Click("village"); yield return wait;
            Click("tool-cafe"); yield return wait;
            Click("Back to construction"); yield return wait;
            Check(g.Root.Q("tool-cafe")!=null && g.Root.Q("tool-chair")==null,"exit drawing returns to village tools");
            Click("to-Village"); yield return wait;
            Click("back"); yield return wait;
            Check(g.Page=="Build" && g.Root.Q<Button>("village").ClassListContains("chosen"),"back keeps village category");
            Click("close"); yield return wait;
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                foreach(var key in new[]{Key.U,Key.U,Key.M,Key.Slash})
                {
                    bool visible=g.Root.Q("relief")!=null;
                    InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                    yield return wait;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());
                    yield return wait;
                    if(key==Key.U)
                    {
                        Check((g.Root.Q("relief")!=null)!=visible && (g.Root.Q("zoom-in")!=null)!=visible,"compact view toggles tools and map");
                        if(visible) { Picture("ui-compact"); yield return null; }
                    }
                    if(key==Key.M)
                    {
                        Check(g.Root.Q("trails").ClassListContains("running"),"trail overlay");
                        Picture("ui-trails"); yield return null;
                    }
                    if(key==Key.Slash) Check(g.Page=="Help","guide shortcut");
                }
            }
            finally { InputSystem.RemoveDevice(keys); }
            Picture("ui-guide"); yield return null;
            g.Open(null);
            g.Game.s.tick=Season.LastDance;
            g.Open("Play");
            yield return wait; yield return wait;
            Picture("ui-night"); yield return null;
        }
    }
}
