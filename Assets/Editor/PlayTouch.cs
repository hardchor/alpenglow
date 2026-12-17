using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable TouchCamera()
        {
            g.Play();
            g.Speed(0);
            g.Open(null);
            var view=Camera.main.transform;
            var surface=InputSystem.AddDevice<Touchscreen>();
            void Send(int id,Phase phase,float x,float y)
                => InputSystem.QueueStateEvent(surface,new TouchState{touchId=id,phase=phase,position=new Vector2(x*Screen.width,y*Screen.height)});
            try
            {
                yield return wait; yield return wait;
                var origin=view.position;
                Send(1,Phase.Began,.61f,.62f);
                yield return wait;
                Send(1,Phase.Moved,.53f,.52f);
                yield return wait;
                Send(1,Phase.Ended,.52f,.51f);
                yield return wait;
                Check(Vector3.Distance(view.position,origin)>1 && g.Page==null,"pan with one finger");
                float height=view.position.y;
                float angle=view.eulerAngles.y;
                Send(2,Phase.Began,.48f,.55f); Send(3,Phase.Began,.65f,.55f);
                yield return wait;
                Send(2,Phase.Moved,.39f,.50f); Send(3,Phase.Moved,.72f,.60f);
                yield return wait;
                Send(2,Phase.Ended,.39f,.50f); Send(3,Phase.Ended,.72f,.60f);
                yield return wait;
                Check(view.position.y<height-10 && Mathf.Abs(Mathf.DeltaAngle(view.eulerAngles.y,angle))>5 &&
                    g.Page==null,"spread to zoom and turn without selecting a building");
                g.Open("Menu");
                yield return wait;
                origin=view.position;
                Send(4,Phase.Began,.17f,.51f);
                yield return wait;
                Send(4,Phase.Moved,.18f,.65f);
                yield return wait;
                Send(4,Phase.Ended,.18f,.65f);
                yield return wait;
                Check(g.Page=="Menu" && origin==view.position,"scrolling a panel leaves the camera alone");
                g.Play();
                g.Speed(0);
                g.BeginDraft(g.Game.map.routes[0].grade);
                yield return wait;
                Send(5,Phase.Began,.64f,.68f);
                yield return wait;
                Send(5,Phase.Canceled,.64f,.68f);
                yield return wait;
                Check(g.Root.Q<Button>("Reverse run")==null,"cancelled touch adds no route");
                Send(6,Phase.Began,.64f,.68f);
                yield return wait;
                Send(6,Phase.Moved,.58f,.56f);
                yield return wait;
                Send(6,Phase.Ended,.51f,.44f);
                yield return wait;
                Check(g.Root.Q<Button>("Reverse run")!=null && g.Game.s.runs.Count==0,"sketch by touch before confirmation");
                Picture("touch-sketch");
                yield return null;
            }
            finally { InputSystem.RemoveDevice(surface); }
        }
    }
}
