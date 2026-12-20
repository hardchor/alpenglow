using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        [StructLayout(LayoutKind.Explicit,Size=7)]
        struct Half : IInputStateTypeInfo
        {
            public FourCC format=>new FourCC('H','I','D');
            [FieldOffset(0)] public byte id;
            [FieldOffset(1)] public short a;
            [FieldOffset(3)] public short b;
            [FieldOffset(5)] public short c;
        }
        IEnumerable FlyCamera()
        {
            InputDeviceDescription Descriptor(int vendor,int usage=8)=>new()
            {
                interfaceName="HID",product="Alpenglow controller check",
                capabilities=$"{{\"vendorId\":{vendor},\"usagePage\":1,\"usage\":{usage}}}"
            };
            var layout=nameof(SpaceMouseDevice);
            Check(InputSystem.TryFindMatchingLayout(Descriptor(0x256f))==layout &&
                InputSystem.TryFindMatchingLayout(Descriptor(0x046d))==layout,"3Dconnexion and Logitech multi-axis devices");
            Check(InputSystem.TryFindMatchingLayout(Descriptor(0x256f,2))!=layout &&
                InputSystem.TryFindMatchingLayout(Descriptor(0x046d,6))!=layout &&
                InputSystem.TryFindMatchingLayout(Descriptor(0x0001))!=layout,"Ignore pointer, keyboard and other vendors");
            var camera=Camera.main.transform;
            int tick=g.Game.s.tick;
            var move=new SpaceMouseDevice.CapReport {report=1,x=350,y=-300,z=120,rx=-303,ry=290,rz=-310};
            var device=InputSystem.AddDevice(Descriptor(0x256f));
            try
            {
                var place=camera.position;
                InputSystem.QueueStateEvent(device,move);
                yield return wait;
                Check(place==camera.position,"SpaceMouse starts disabled");
                g.Open("Menu");
                yield return wait;
                Click("options"); yield return wait;
                Click("settings-2");
                yield return wait;
                Click("spacemouse");
                yield return wait;
                Click("cap-toggle");
                yield return wait;
                Click("axis-0");
                yield return wait;
                place=camera.position;
                for(int i=0;i<9;i++)
                {
                    InputSystem.QueueStateEvent(device,move);
                    yield return null;
                }
                Check(place==camera.position,"Controller preview leaves map still");
                Picture("spacemouse");
                yield return null;
                Click("Reset axes");
                yield return wait;
                g.Open(null);
                yield return wait;
                place=camera.position;
                var forward=camera.forward;
                var right=camera.right;
                var ignored=move;
                ignored.report=3;
                InputSystem.QueueStateEvent(device,ignored);
                yield return wait;
                Check(place==camera.position && camera.forward==forward,"Button report cannot move camera");
                InputSystem.QueueStateEvent(device,new Half{id=1,a=350});
                yield return new WaitForSecondsRealtime(.32f);
                float slide=Vector3.Dot(camera.position-place,right),drift=Vector3.Angle(camera.forward,forward);
                Check(slide>.2f && drift<.05f,$"Short slide report {slide} m, angle {drift}");
                place=camera.position;
                InputSystem.QueueStateEvent(device,new Half{id=2,c=350});
                yield return new WaitForSecondsRealtime(.32f);
                Check(Vector3.Angle(camera.forward,forward)>.25f,"Short rotate report");
                forward=camera.forward;
                InputSystem.QueueStateEvent(device,move);
                yield return null;
                yield return null;
                Check(Vector3.Angle(camera.forward,forward)>.01f && Mathf.Abs(camera.right.y)>.005f,"Combined report with bank");
                InputSystem.RemoveDevice(device);
                yield return wait;
                place=camera.position;
                forward=camera.forward;
                yield return wait;
                Check(camera.position==place && camera.forward==forward && Mathf.Abs(camera.right.y)<.001f,"Return to level without drifting");
                device=InputSystem.AddDevice(Descriptor(0x046d));
                InputSystem.QueueStateEvent(device,new Half{id=1,a=-350});
                yield return wait;
                Check(Vector3.Distance(camera.position,place)>.2f && tick==g.Game.s.tick && g.Paused,"Reconnect while paused");
                g.Open("SpaceMouse");
                yield return wait;
                Click("cap-toggle");
                g.Open(null);
                g.SeeTown(2);
                yield return wait;
                place=camera.position;
                InputSystem.QueueStateEvent(device,move);
                yield return wait;
                Check(place==camera.position,"Disable controller");
            }
            finally
            {
                if(device.added) InputSystem.RemoveDevice(device);
            }
        }
    }
}
