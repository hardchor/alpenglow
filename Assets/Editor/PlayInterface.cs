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
            Click("crew"); yield return wait;
            Click("crew-1"); yield return wait;
            Click("groom-"+game.s.runs[0].id); yield return wait;
            Check(g.Page=="Inspect" && g.Root.Q("Dispatch")!=null,"crew opens grooming");
            Picture("ui-grooming"); yield return null;
            Click("back"); yield return wait;
            Check(g.Page=="Crew" && g.Root.Q("groom-"+game.s.runs[0].id)!=null,"return to assignments");
            Click("close"); yield return wait;
            Check(g.Page==null,"close crew to return to the resort");
            g.Inspect(game.s.runs[0].id); yield return wait;
            Check(g.Root.Q("snow-strip")!=null,"piste starts on snow");
            Picture("ui-snow"); yield return null;
            Click("piste-2"); yield return wait;
            Check(g.Root.Q("Suggest a plaza")!=null && g.Root.Q("snow-strip")==null,"route tools separated");
            Picture("ui-route"); yield return null;
            Click("menu"); yield return wait;
            void Centered()
            {
                var panel=g.Root.Q("pause-panel");
                Check(panel!=null && Vector2.Distance(panel.worldBound.center,g.Root.worldBound.center)<3 &&
                    panel.worldBound.yMin>=0 && panel.worldBound.yMax<=g.Root.worldBound.yMax,"pause panel centered and fits");
            }
            Centered();
            Check(g.Paused && g.Root.Q("menu-quit")!=null && g.Root.Q("menu-title")!=null,"top-level exits");
            Click("resume"); yield return wait;
            Check(g.Paused && g.Page=="Inspect" && g.Root.Q("Suggest a plaza")!=null,"previous pause and inspector preserved");
            g.Open(null); g.Speed(4); yield return wait;
            Click("menu"); yield return wait;
            int frozen=game.s.tick;
            var eye=Camera.main.transform;
            var still=eye.position;
            var facing=eye.rotation;
            Picture("ui-pause"); yield return null;
            Click("options"); yield return wait;
            Centered();
            Check(g.Root.Q<ScrollView>().verticalScroller.highValue<1,"game settings fit without scrolling");
            Check(g.Root.Q("ski-blur")?.Q(className:"enabled")!=null,"motion blur defaults on in game settings");
            Click("ski-blur"); yield return wait;
            Check(g.Root.Q("ski-blur").Q(className:"enabled")==null,"game settings disable blur");
            Click("ski-blur"); yield return wait;
            Picture("ui-game"); yield return null;
            var tabs=g.Root.Q("settings-1").worldBound;
            Click("settings-1"); yield return wait;
            Centered();
            Check(g.Root.Q("settings-1").worldBound==tabs,"tabs stay put between pages");
            Check(g.Root.Q<ScrollView>().verticalScroller.highValue<1,"audio settings fit without scrolling");
            var volumes=g.Root.Query<SliderInt>().ToList();
            Check(volumes.Count==2,"master and band controls");
            foreach(var volume in volumes)
            {
                var track=volume.Q(className:"unity-base-slider__tracker");
                var knob=volume.Q(className:"unity-base-slider__dragger");
                Check(Mathf.Abs(track.worldBound.center.y-knob.worldBound.center.y)*Screen.height/g.Root.worldBound.height<1.6f,
                    volume.name+" centered on track: "+track.worldBound+" vs "+knob.worldBound);
            }
            var slider=g.Root.Q<SliderInt>("volume-Master");
            slider.value=36;
            Check(slider.Q(className:"volume-fill")?.style.width.value.value==36,"master slider fill follows value");
            Click("toggle-sound"); yield return wait;
            Click("toggle-sound"); yield return wait;
            Check(g.Root.Q<SliderInt>("volume-Master").value==36,"mute keeps master volume");
            Picture("ui-settings"); yield return null;
            Click("to-Music"); yield return wait;
            Check(g.Paused && g.Root.Q("pause-panel")!=null,"stage music stays paused");
            Click("back"); yield return wait;
            Check(g.Root.Q("volume-Master")!=null,"music returns to audio");
            Click("settings-2"); yield return wait;
            Check(g.Root.Q("spacemouse")!=null,"controls include SpaceMouse");
            var lean=g.Root.Q<SliderInt>("ski-roll");
            Check(lean.value==100,"controls show chase lean strength");
            lean.value=0;
            Click("settings-0"); yield return wait;
            Click("settings-2"); yield return wait;
            lean=g.Root.Q<SliderInt>("ski-roll");
            Check(lean.value==0,"lean stays off after changing tabs");
            lean.value=65; yield return wait;
            Picture("ui-controls"); yield return null;
            Click("back"); yield return wait;
            Click("menu-quit"); yield return wait;
            Check(g.Root.Q<Button>("confirm")?.text=="Save & quit","quit requests confirmation");
            Click("Cancel"); yield return wait;
            Check(g.Paused && game.s.tick==frozen && eye.position==still && eye.rotation==facing,"settings freeze camera and clock");
            Click("resume"); yield return wait;
            Check(!g.Paused && g.EffectiveSpeed==4 && game.s.tick>frozen,"resume at 4x");
            Click("menu"); yield return wait;
            Click("save-now"); yield return wait;
            Check(Season.Restore(game.map,File.ReadAllText(g.SavePath)).s.lifts.Count==1,"save slot contains the lift");
            Picture("ui-saves"); yield return null;
            Click("share"); yield return wait;
            Check(g.Page=="Visits" && g.Root.Q("back")==null,"sharing opens as a separate activity");
            Click("close"); yield return wait;
            Check(g.Page==null && !g.Paused,"closing sharing returns to the mountain");
            g.Play(false,true); yield return wait;
            Check(g.Game.s.runs.Count==1 && g.Paused,"reopen built season");
            g.Play(true); g.Speed(0); yield return wait;
            Check(g.Root.Q("relief")!=null,"sample mini map");
            Check(g.Root.Q("trails").worldBound.xMax<g.Root.Q("plans").worldBound.xMin,"actions clear of toolbar");
            Check(g.Root.Q("pause").resolvedStyle.backgroundColor.a>.9f,"pause highlight is visible");
            Picture("ui-valley"); yield return null;
            var mountain=eye.position;
            var orientation=eye.rotation;
            float fov=Camera.main.fieldOfView;
            void Stationary(string panel)
            {
                Check(eye.position==mountain && eye.rotation==orientation && Camera.main.fieldOfView==fov,
                    panel+" leaves the camera unchanged");
            }
            foreach(string page in new[]{"play-menu","manage","plans","lifts","runs","village","snowmaking","mountain"})
            {
                Click(page); yield return wait;
                Check(g.Root.Q("close")!=null && g.Page!=null,page+" opens a panel");
                Stationary(page);
                Picture("ui-"+page); yield return null;
                Click("close"); yield return wait;
                Stationary("close "+page);
            }
            Click("play-menu"); yield return wait;
            Click("to-Crew"); yield return wait;
            Check(g.Page=="Crew" && g.Root.Q("groom-"+g.Game.s.runs[0].id)!=null,"play goes straight to piste assignments");
            Click("close"); yield return wait;
            Click("manage"); yield return wait;
            var directory=g.Root.Q(className:"directory");
            Check(directory.Query<Button>(className:"menu-link").ToList().Count==4 &&
                directory.worldBound.height<g.Root.worldBound.height*.5f &&
                directory.Q<ScrollView>().verticalScroller.highValue<1,"four management actions fit without scrolling");
            foreach(string page in new[]{"Report","Bookings","Stories","Village"})
            {
                Click("to-"+page); yield return wait;
                Check(g.Page==page,"manage opens "+page);
                Stationary(page);
                Click("back"); yield return wait;
                Check(g.Page=="Manage",page+" returns to management");
            }
            Click("close"); yield return wait;
            foreach(var (id,page) in new[]{("finance","Finance"),("guests","Guests"),("reviews","Reviews"),
                ("weather","Weather"),("resort","Goals"),("calendar","Calendar"),("bulletin","Radio"),
                ("crew","Crew"),("transit","Transit"),("mountain","Facilities"),("toggle-map","Map")})
            {
                Click(id); yield return wait;
                Check(g.Page==page,"direct control opens "+page);
                Stationary(id);
                Click("close"); yield return wait;
            }
            Click("plans"); yield return wait;
            Click("locate-plan"); yield return wait;
            Check(Vector3.Distance(eye.position,mountain)>1,"explicit route focus moves camera");
            var route=eye.position;
            Click("close"); yield return wait;
            Check(eye.position==route,"closing plans retains explicit focus");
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
                g.Speed(2);
                foreach(var key in new[]{Key.Escape,Key.Space,Key.Digit4,Key.Escape})
                {
                    InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                    yield return wait;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());
                    yield return wait;
                    if(key!=Key.Escape) Check(g.Page=="Menu" && g.Paused && g.Rate==2,"menu blocks "+key);
                }
                Check(g.Page==null && !g.Paused && g.Rate==2,"Escape closes menu at old speed");
                g.Speed(0);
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
                        if(visible)
                        {
                            Picture("ui-compact"); yield return null;
                            Click("manage"); yield return wait;
                            Click("to-Map"); yield return wait;
                            Check(g.Page=="Map","map still available in compact mode");
                            Click("close"); yield return wait;
                        }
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
