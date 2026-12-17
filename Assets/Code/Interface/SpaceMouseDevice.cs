using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Alpenglow
{
    // Match only the multi-axis collection, never the mouse or keyboard on a receiver.
    [InputControlLayout(stateType=typeof(CapReport),displayName="SpaceMouse")]
    public sealed class SpaceMouseDevice : HID
    {
        [StructLayout(LayoutKind.Explicit,Size=13)]
        public struct CapReport : IInputStateTypeInfo
        {
            public FourCC format=>new FourCC('H','I','D');
            [FieldOffset(0),InputControl(layout="Integer",format="BYTE",sizeInBits=8)] public byte report;
            [FieldOffset(1),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short x;
            [FieldOffset(3),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short y;
            [FieldOffset(5),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short z;
            [FieldOffset(7),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short rx;
            [FieldOffset(9),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short ry;
            [FieldOffset(11),InputControl(layout="Integer",format="SHRT",sizeInBits=16)] public short rz;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            InputDeviceMatcher MultiAxis(int vendor)=>new InputDeviceMatcher().WithInterface("HID")
                .WithCapability("vendorId",vendor).WithCapability("usagePage",1).WithCapability("usage",8);
            InputSystem.RegisterLayout<SpaceMouseDevice>(matches:MultiAxis(0x256f));
            InputSystem.RegisterLayoutMatcher<SpaceMouseDevice>(MultiAxis(0x046d));
        }

        IntegerControl report,x,y,z,rx,ry,rz;
        bool split;
        protected override void FinishSetup()
        {
            base.FinishSetup();
            report=GetChildControl<IntegerControl>("report");
            x=GetChildControl<IntegerControl>("x");
            y=GetChildControl<IntegerControl>("y");
            z=GetChildControl<IntegerControl>("z");
            rx=GetChildControl<IntegerControl>("rx");
            ry=GetChildControl<IntegerControl>("ry");
            rz=GetChildControl<IntegerControl>("rz");
            // Some receivers pad short reports to their longest input size.
            if(hidDescriptor.elements!=null)
                foreach(var e in hidDescriptor.elements)
                    if(e.usagePage==UsagePage.GenericDesktop && e.usage==(int)GenericDesktop.Rx && e.reportId==2)
                        split=true;
        }

        public void Read(InputEventPtr e,CapMotion motion,double time)
        {
            if(!e.IsA<StateEvent>() || !report.ReadValueFromEvent(e,out int id) || id<0 || id>2 ||
                !z.ReadValueFromEvent(e,out int c)) return;
            int a=x.ReadValueFromEvent(e),b=y.ReadValueFromEvent(e);
            if(id==2)
            {
                motion.Turn(a,b,c,time);
                return;
            }
            if(!split && rz.ReadValueFromEvent(e,out int f))
                motion.Turn(rx.ReadValueFromEvent(e),ry.ReadValueFromEvent(e),f,time);
            else if(id==0) return;
            motion.Slide(a,b,c,time);
        }
    }

    // Follow dist/spacemouse.js. Each half of a split report expires independently.
    public sealed class CapMotion
    {
        Vector3 slide,turn,move,rotate;
        double lastSlide,lastTurn;
        public int inverted,speed=1;
        public bool swap;
        public float Gain=>speed==1?1:speed==0?.47f:1.76f;
        static float Axis(int raw)
        {
            float a=Mathf.Clamp01((Mathf.Abs(raw/350f)-.045f)/.955f);
            return Mathf.Sign(raw)*a*(.36f+.64f*a);
        }
        public void Slide(int x,int y,int z,double now)
        {
            slide=new Vector3(Axis(x),Axis(y),Axis(z));
            lastSlide=now;
        }
        public void Turn(int x,int y,int z,double now)
        {
            turn=new Vector3(Axis(x),Axis(y),Axis(z));
            lastTurn=now;
        }
        public void Reset()=>move=slide=rotate=turn=Vector3.zero;
        public void Step(double now,float delta)
        {
            float f=1-Mathf.Exp(-26*delta);
            if(now-lastSlide>.175) move=slide=Vector3.zero;
            else move=Vector3.Lerp(move,slide,f);
            if(now-lastTurn>.175) rotate=turn=Vector3.zero;
            else rotate=Vector3.Lerp(rotate,turn,f);
        }
        public float this[int i]
        {
            get
            {
                float value=i switch
                {
                    0=>move.x, 1=>swap?move.z:move.y, 2=>swap?move.y:-move.z,
                    3=>-rotate.x, 4=>rotate.y, _=>rotate.z
                };
                if(Mathf.Abs(value)<.00015f) return 0;
                return (inverted&(1<<i))==0?value:-value;
            }
        }
    }
}
