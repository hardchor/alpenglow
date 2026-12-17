using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable Festival()
        {
            g.Play(true);
            g.Speed(0);
            yield return wait;
            Click("calendar");
            yield return wait;
            var game=g.Game;
            var s=game.s;
            double cash=s.cash;
            Check(g.Page=="Calendar" && !game.Entered && game.Qualified(),"calendar opens on the active week");
            Picture("calendar");
            yield return null;
            Click("winter-enter");
            yield return wait;
            Check(game.Entered && s.cash==cash-220 && g.Root.Q<Button>("winter-enter")==null,"one market hosting fee");
            Click("market");
            yield return wait;
            Check(g.Page==null && Mathf.Abs(game.map.Offset(game.MarketSite)-16.25f)<.001f,"market over the river");
            Picture("market");
            yield return null;
            game.Advance(10*Season.Hour-s.tick);
            yield return wait;
            Picture("evening-market");
            yield return null;
            Check(game.Won && game.WinterScore==24,"operating sample actually earns the market award");
            game.Advance(13*Season.Hour+31-s.tick);
            yield return wait;
            Click("calendar");
            yield return wait;
            Check(game.Fireworks && game.s.campaign.celebration==s.day,"evening of the win");
            Click("market");
            yield return wait;
            Picture("fireworks");
            yield return null;
            game.Advance(54);
            yield return wait;
            Picture("fireworks2");
            yield return null;
            Transform Shutter()=>System.Array.Find(Object.FindObjectsByType<Transform>(),t=>t.name=="MarketPunch_LowerShutter");
            float raised=Shutter().localPosition.z;
            game.Advance(Season.LastDance+16-s.tick);
            yield return wait;
            float half=Shutter().localPosition.z-raised;
            Check(half>.25f && half<.31f,"shutters moving at closing time");
            game.Advance(20);
            yield return wait;
            Check(Mathf.Abs(Shutter().localPosition.z-raised-.56f)<.001f,"market closed");
            Click("calendar");
            yield return wait;
            Click("market");
            yield return wait;
            Picture("market-closed");
            yield return wait;
            Check(!game.Fireworks && game.Won && !game.EnterEvent(),"fireworks expire and no reentry");
        }
    }
}
