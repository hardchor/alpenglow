using UnityEngine;
namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckController()
        {
            int before=count;
            var cap=new CapMotion();
            cap.Slide(14,-15,0,1);
            cap.Turn(-10,1,15,1);
            cap.Step(1.05,.05f);
            for(int i=0;i<6;i++) Check(cap[i]==0,"SpaceMouse neutral axis "+i);
            cap.Slide(355,-175,350,2);
            cap.Turn(-350,350,-350,2);
            cap.Step(2.15f,.15f);
            Check(cap[0]>.97f && cap[0]<1 && cap[1]<-.28f && cap[1]>-.34f && cap[2]<-.97f,"cap slide and zoom");
            Check(cap[3]>.97f && cap[4]>.97f && cap[5]<-.97f,"cap rotation");
            cap.inverted=63;
            Check(cap[0]<0 && cap[1]>0 && cap[2]>0 && cap[3]<0 && cap[4]<0 && cap[5]>0,"invert all axes");
            cap.swap=true;
            cap.speed=2;
            Check(cap.Gain==1.76f && cap[1]<-.97f && cap[2]>.28f,"forward zoom");
            cap.Turn(-350,350,-350,2.16);
            cap.Step(2.18,.03f);
            Check(cap[0]==0 && cap[1]==0 && cap[2]==0 && cap[5]>.97f,"release one lost report");
            cap.Step(2.4,.05f);
            Check(cap[5]==0,"stop turning on disconnect");
            cap.Slide(350,0,0,3);
            cap.Step(3,.03f);
            cap.Reset();
            cap.Step(3.01,.01f);
            Check(cap[0]==0,"no residual movement after a modal");
            Debug.Log($"PASS controller {count-before} checks");
        }
    }
}
