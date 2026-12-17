using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable Hillside()
        {
            g.Play();
            g.Speed(0);
            g.Open(null);
            var map=g.Game.Terrain;
            // Keep the exact side views that first showed a snowman and
            // all five garden fence supports hanging above the hillside.
            void Aim(Chalet house,float angle,float pitch,float range,float up)
            {
                void Set(string key,object value) =>
                    g.GetType().GetField(key,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(g,value);
                Set("centre",Valley.Local(house.at,Valley.Forward(house.yaw),0,7*house.scale));
                Set("range",range);
                Set("pitch",pitch);
                Set("yaw",house.yaw+180+angle);
                Set("focusHeight",up);
            }
            var cottage=map.village[106];
            Aim(cottage,-27,12,24,2.4f);
            yield return wait; yield return wait;
            var approach=new ChaletEntry(map,cottage);
            var steps=g.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.sharedMesh &&
                f.sharedMesh.name=="Chalet steps "+cottage.town)?.sharedMesh;
            Check(steps && approach.steps>20 && Shown("Snowman"),"keep the snowman beside the new flight of steps");
            var vertices=steps.vertices;
            for(int i=1;i<=approach.steps;i++)
            {
                // Check the actual outer lip of each tread on the rendered mesh.
                var corner=approach.Point(ChaletEntry.Half+.035f,approach.Level(i),
                    ChaletEntry.Sill+i*approach.tread+.018f);
                Check(vertices.Any(p=>(p-corner).sqrMagnitude<.000001f),"missing tread at hillside entrance "+i);
            }
            Picture("chalet");
            yield return null;
            Aim(map.village[115],-20,22,13,1.3f);
            yield return wait; yield return wait;
            Check(Shown("TimberFence"),"the sloping fence follows the snow");
            Picture("chalet-fence");
            yield return null;
        }
    }
}
