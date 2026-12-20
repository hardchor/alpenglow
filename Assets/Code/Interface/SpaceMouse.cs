using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        readonly CapMotion cap=new();
        SpaceMouseDevice controller;
        bool fly;
        float bank;

        void FindController()
        {
            controller=null;
            if(fly)
                foreach(var d in InputSystem.devices)
                    if(d is SpaceMouseDevice device && device.enabled) { controller=device; break; }
            ReleaseCap();
        }
        void DeviceChanged(InputDevice device,InputDeviceChange change)
        {
            if(device is SpaceMouseDevice) FindController();
        }
        void CapReport(InputEventPtr e,InputDevice source)
        {
            if(source==controller) controller.Read(e,cap,Time.realtimeSinceStartupAsDouble);
        }
        void Listen(bool active)
        {
            InputSystem.onEvent-=CapReport;
            InputSystem.onDeviceChange-=DeviceChanged;
            controller=null;
            ReleaseCap();
            if(!active) return;
            InputSystem.onDeviceChange+=DeviceChanged;
            InputSystem.onEvent+=CapReport;
            FindController();
        }
        void ReleaseCap()
        {
            cap.Reset();
            bank=0;
        }
        Vector2 CapFrame()
        {
            if(controller==null) return Vector2.zero;
            var m=Mouse.current;
            // Editor replay devices are driven by the test runner without a focused Game view.
            bool inactive=!Application.isFocused && (controller.native || !Application.isEditor);
            bool preview=Page=="SpaceMouse" || Page=="Menu" && pauseView==PauseView.Controller;
            if(Title || Race!=null || Page=="Menu" && !preview || question!=null || capturing || pressed || stroke ||
               inactive || m!=null && (m.leftButton.wasPressedThisFrame ||
               m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed) ||
               Page!=null && !preview && Page!="Photo" && !IsTracking && drawing==null)
            {
                ReleaseCap();
                return Vector2.zero;
            }
            float dt=Min(Time.unscaledDeltaTime,.065f);
            cap.Step(Time.realtimeSinceStartupAsDouble,dt);
            bank=0;
            if(preview) return Vector2.zero;

            float seconds=dt*cap.Gain;
            float zoom=Exp(cap[2]*seconds*1.47f);
            float tilt=cap[3]*seconds*1.05f*Rad2Deg;
            float turn=-cap[5]*seconds*1.72f*Rad2Deg;
            if(IsTracking)
            {
                if(Page=="Photo")
                {
                    followYaw+=turn;
                    followPitch=Clamp(followPitch+tilt,-22,82);
                }
                if(watch==Watch.Photo) ZoomFinder(zoom);
                else followRange=Clamp(followRange*zoom,3.8f,180);
                return Vector2.zero;
            }
            bank=cap[4]*.26f*Rad2Deg;
            yaw+=turn;
            pitch=Clamp(pitch+tilt,9,87);
            range=Clamp(range*zoom,8,1940);
            float pan=range*.775f*.64f*seconds;
            return new Vector2(cap[0]*pan,-cap[1]*pan/Max(.38f,Sin(pitch*Deg2Rad)+.21f));
        }

        void CapPanel()
        {
            Stat("Controller",()=>!fly?"Off":controller==null?"Waiting for device":"Connected");
            Act(fly?"Disconnect":"Enable SpaceMouse",()=>{
                fly=!fly; Listen(fly); StoreSettings(); needsHud=true;
            },fly?"chosen":"primary","cap-toggle");
            Note("Pair in macOS or plug in the receiver. Close this panel to fly. In a follow view you can zoom. In postcards you can also turn and tilt.");
            string speed=cap.speed==0?"Fine":cap.speed==1?"Normal":"Fast";
            Pair("Speed   "+speed,()=>{cap.speed=(cap.speed+1)%3; StoreSettings(); needsHud=true;},
                 cap.swap?"Zoom   Forward":"Zoom   Down",()=>{cap.swap=!cap.swap; StoreSettings(); needsHud=true;});
            Section("Tap an axis to reverse it");
            string[] names={"Slide sideways","Slide forward","Zoom","Tilt","Bank","Turn"};
            for(int i=0;i<names.Length;i++)
            {
                int axis=i,mask=1<<i;
                bool reversed=(cap.inverted&mask)!=0;
                var row=Box(body,"row spread");
                Button(row,names[i]+(reversed?"   −":"   +"),()=>{
                    cap.inverted^=mask; StoreSettings(); needsHud=true;
                },"compact grow"+(reversed?" chosen":""),"axis-"+i);
                Gap(row);
                var strip=Box(row,"cap-meter");
                Box(strip,"cap-line");
                var fill=Box(strip,"cap-fill");
                reads.Add(()=>{
                    float v=cap[axis]*50;
                    fill.style.left=Length.Percent(50+Min(v,0));
                    fill.style.width=Length.Percent(Abs(v));
                });
            }
            Pair("Reset axes",()=>{cap.speed=1; cap.swap=false; cap.inverted=0; StoreSettings(); needsHud=true;},
                "Controls",()=>OpenSettings(2));
        }
    }
}
