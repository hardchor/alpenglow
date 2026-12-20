using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        const int LeftHeld=1, RightHeld=2, TuckHeld=4, BrakeHeld=8, SkateHeld=16;
        int heldPads;
        Label gateTag,raceReadout;
        void OnApplicationFocus(bool focused)
        {
            if(focused) return;
            heldPads=0;
            ResetInput();
        }
        Control ReadControl(int id)
        {
            var k=Keyboard.current;
            var pad=Gamepad.current;
            bool left=(heldPads&LeftHeld)!=0 || k!=null && (k.aKey.isPressed || k.leftArrowKey.isPressed);
            bool right=(heldPads&RightHeld)!=0 || k!=null && (k.dKey.isPressed || k.rightArrowKey.isPressed);
            float turn=(right?1:0)-(left?1:0);
            if(pad!=null && !left && !right)
            {
                float digital=pad.dpad.x.ReadValue();
                turn=digital==0?pad.leftStick.ReadValue().x:digital;
            }
            bool tuck=(heldPads&TuckHeld)!=0 || k!=null && (k.wKey.isPressed || k.upArrowKey.isPressed)
                || pad!=null && pad.rightTrigger.isPressed;
            bool brake=(heldPads&BrakeHeld)!=0 || k!=null && (k.sKey.isPressed && !saveHeld && !Shortcut(k) || k.downArrowKey.isPressed)
                || pad!=null && pad.leftTrigger.isPressed;
            bool skate=(heldPads&SkateHeld)!=0 || k!=null && k.shiftKey.isPressed || pad!=null && pad.buttonSouth.isPressed;
            return new Control(id,turn,tuck,brake,skate);
        }
        void SkiPads()
        {
            var turns=Box(Root,"ski-pad row dark capture");
            var pace=Box(Root,"ski-pad row dark capture");
            turns.style.left=pace.style.right=21;
            if(Manual) turns.style.bottom=pace.style.bottom=Driving?14:104;
            void Key(VisualElement row,string text,string hint,int flag)
            {
                if(row.childCount>0) Gap(row);
                var key=Box(row,"ski-key center capture");
                key.pickingMode=PickingMode.Position;
                key.name="ski-"+text.ToLowerInvariant();
                Label(key,text,"bold");
                Label(key,hint,"ski-hint");
                int pointer=-1;
                void Release(int owner)
                {
                    if(pointer!=owner) return;
                    pointer=-1;
                    heldPads&=~flag;
                    if(key.HasPointerCapture(owner)) key.ReleasePointer(owner);
                    key.RemoveFromClassList("held");
                }
                key.RegisterCallback<PointerDownEvent>(e=>{
                    if(e.button!=0 || pointer!=-1) return;
                    pointer=e.pointerId;
                    heldPads|=flag;
                    key.CapturePointer(pointer);
                    key.AddToClassList("held");
                    e.StopPropagation();
                });
                key.RegisterCallback<PointerUpEvent>(e=>Release(e.pointerId));
                key.RegisterCallback<PointerCancelEvent>(e=>Release(e.pointerId));
                key.RegisterCallback<PointerCaptureOutEvent>(e=>Release(e.pointerId));
                key.RegisterCallback<DetachFromPanelEvent>(_=>heldPads&=~flag);
            }
            Key(turns,"Left","A",LeftHeld);
            Key(turns,"Right","D",RightHeld);
            if(!Driving) Key(pace,"Skate","Shift",SkateHeld);
            Key(pace,"Brake","S",BrakeHeld);
            Key(pace,Driving?"Throttle":"Tuck","W",TuckHeld);
        }
        void RaceOverlay()
        {
            var race=Race;
            if(raceReadout!=null) raceReadout.text=replay>=0?$"{replay:0.00} s":$"{race.Score:0.00} s    {race.hits}/{race.Gates} gates";
            if(gateTag==null) return;
            var goal=race.Target;
            float range=goal.metres-race.rider.metres;
            var p=view.WorldToViewportPoint(Game.Terrain.Ground(goal.pos,4.35f));
            var area=Root.contentRect.size;
            if(p.z<=0 || range<3.5f || Paused || race.count>0 || area.x<240 || area.y<260)
            {
                gateTag.style.display=DisplayStyle.None;
                return;
            }
            gateTag.style.display=DisplayStyle.Flex;
            gateTag.style.left=Clamp(p.x*area.x,66,area.x-66);
            gateTag.style.top=Clamp((1-p.y)*area.y,132,area.y-113);
            var target=race.next<race.Gates?"Gate "+(race.next+1):"Finish";
            gateTag.text=$"{target}   {range:0} m";
        }
    }
}
