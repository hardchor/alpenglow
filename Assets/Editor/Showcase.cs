using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Alpenglow
{
    // A playable, synthetic resort for the title scene and the optional "visit" slot.
    public static class Showcase
    {
        [MenuItem("Alpenglow/Build sample season")]
        public static void Build()
        {
            var v=Valley.Read();
            var g=new Season(v,winterSeed:44);
            g.s.cash=134000;
            foreach(int i in new[]{0,1,7,3,2})
                if(!g.Build(i)) throw new Exception(v.routes[i].name+" "+g.Message);
            var main=g.s.runs[0];
            foreach(string kind in new[]{"school","cafe","rental","lodge","bar"})
            {
                var sites=g.Plots(kind,main.Finish);
                if(sites.Count>0) g.Construct(sites[0]);
            }
            var lots=g.Plazas(main);
            if(lots.Count>0)
            {
                var q=g.Construct(lots[0]);
                g.RentLot(q,0,"cafe"); g.RentLot(q,1,"restaurant");
            }
            var guns=g.SnowSites(main);
            if(guns.Count>0) g.Construct(guns[0]);
            g.BookLights(main);
            g.Staff(1); g.AdjustFleet(1);
            g.Advance(300);
            g.SignDeal("opening");
            g.Advance(4790);
            foreach(int i in new[]{0,1})
                if(!g.AddStage(g.net.trips.Find(o=>o.Includes(g.s.runs[i].id)))) throw new Exception("Sample tour "+i);
            var stop=g.TourStops(g.RouteFor(g.s.tours.stages[0])).Find(b=>b.type=="restaurant");
            if(stop==null) throw new Exception("Sample tour needs a lunch stop");
            if(!g.Upgrade(stop)) throw new Exception("The tour restaurant needs a larger terrace");
            g.s.tours.stages[0].stop=stop.id;
            const string path="Assets/Resources/Saalbach.bytes";
            string data=g.Save();
            var restored=Season.Restore(v,data);
            File.WriteAllText(path,data);
            AssetDatabase.ImportAsset(path);
            Debug.Log($"PASS sample {restored.Clock} {g.s.people.Count} active guests {g.s.riders} rides {g.s.laps} descents €{g.s.cash:F0} {g.s.buildings.Count} buildings");
        }
    }
}
