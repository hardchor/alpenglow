using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckTerrace()
        {
            v=Valley.Read(); count=0;
            TerraceHeights();
            Debug.Log($"PASS terrace {count} checks");
        }
        static void TerraceHeights()
        {
            var sample=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            float worst=0;
            int sets=0;
            void Patio(Valley map,Building b)
            {
                float door=Terraces.Base(map,b);
                for(int seat=0;seat<8;seat++)
                {
                    float floor=Terraces.Seat(map,b,seat).y-Terraces.Bench;
                    // The lowest stripe of the entrance awning is 2.6 m above the door.
                    // Keep 2.1 m of headroom over the deck even on the uphill side.
                    worst=Max(worst,floor-door);
                }
                sets++;
            }
            foreach(var b in sample.s.buildings) if(b.spec.Food) Patio(sample.Terrain,b);
            for(int i=0;i<8;i++)
            {
                var game=Resort(i,100000);
                var site=game.Plazas(game.s.runs[0])[0];
                var plaza=game.Construct(site);
                for(int j=0;j<3;j++)
                {
                    var venue=game.RentLot(plaza,j,j==0?"cafe":j==1?"restaurant":"bar");
                    Check(venue!=null,"patio in plan "+i+" plot "+j);
                    Patio(game.Terrain,venue);
                }
            }
            Debug.Log($"TRACE {8*sets} terrace seats, highest deck {worst:F3} m above its entrance");
            Check(worst<.5f,"terrain pushes tables "+worst.ToString("F3")+" m into the awning");
        }
    }
}
