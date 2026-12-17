using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckDetail()
        {
            count=0; Detail();
            Debug.Log($"PASS close camera and model detail {count} checks");
        }
        static void Detail()
        {
            Vector3 eye=new(0,2,-10),target=new(0,1.3f,0);
            float Cover(float x,float z,float y=0)=>Sightlines.Foreground(eye,target,new Vector3(x,y,z));
            Check(Cover(0,-6)==0 && Cover(.83f,-9.6f)==0,"a passing skier clears the chase camera");
            Check(Cover(1.14f,-6)>0 && Cover(1.14f,-6)<1,"ease in at the edge");
            Check(Cover(0,2)==1 && Cover(3,-5)==1 && Cover(0,-5,-4)==1 && Cover(0,-14)==1,
                "keep riders behind, beside and below the sightline");
            Check(Sightlines.Foreground(eye,target,new Vector3(0,1.43f,-3),1.6f,2.6f)==0 &&
                Sightlines.Foreground(eye,target,new Vector3(-2.53f,1.43f,-3),1.6f,2.6f)==1,
                "only cut the gondola crossing the eye line");
            Check(Sightlines.Foreground(new Vector3(2.1f,3.2f,7.85f),new Vector3(-.68f,1.52f,-.73f),
                new Vector3(0,0,-.73f))==1,"two passengers abreast stay opaque on the island");
            // The pavement runs close to the camera in the Saalbach bus view.
            // These are the subject and pedestrian positions relative to the lens.
            var seat=new Vector3(.59f,-.035f,-.81f)*9.636f;
            var pavement=new Vector3(.28f,-2.77f,-1.15f);
            float hat=Resources.Load<GameObject>("Models/Villager").GetComponent<LODGroup>().size;
            Check(Sightlines.Foreground(Vector3.zero,seat,pavement,.56f,hat)==0 &&
                Sightlines.Foreground(Vector3.zero,seat,pavement+Vector3.right*3,.56f,hat)==1,
                "only hide a walker whose hat reaches the bus camera");
            float Height(float x) => ModelDetail.Project(6,1,new Vector3(x,0,50),Vector3.zero,Vector3.forward);
            Check(Height(0)==Height(55) && Abs(Height(0)-.12f)<.00001f,"sideways pan keeps projected size");
            float[] levels={.18f,.077f,.03f,0};
            var tree=new ModelDetail();
            tree.Update(levels,.19f,3);
            Check(tree.Current==0 && tree.Previous<0,"start immediately on the best available geometry");
            tree.Update(levels,.161f,3.04f);
            Check(tree.Current==0 && tree.Previous<0,"suppress threshold chatter");
            tree.Update(levels,.13f,3.08f);
            Check(tree.Current==1 && tree.Previous==0 && tree.Mix>0 && tree.Mix<.25f,"blend out");
            float mix=tree.Mix;
            tree.Update(levels,.187f,3.08f);
            Check(tree.Current==1 && tree.Mix==mix,"guard the return crossing");
            tree.Update(levels,.21f,3.08f);
            Check(tree.Current==0 && tree.Previous==1 && Abs(tree.Mix+mix-1)<.0001f,"reverse without a coverage jump");
            tree.Update(levels,.01f,3.094f);
            Check(tree.Current==0 && tree.Previous==1,"do not introduce a third mesh");
            for(int i=1;i<=16;i++) tree.Update(levels,.01f,3.094f+i*.022f);
            Check(tree.Current==3 && tree.Previous<0 && tree.Mix==1,"end a quick multi-tier zoom on the requested mesh");
            tree.Update(levels,.32f,3.86f);
            Check(tree.Current==0 && tree.Previous==3 && tree.Mix<.27f,"cap fade step after slow frame");
            tree.Update(levels,.098f,5.1f);
            Check(tree.Current==1 && tree.Previous<0,"off-camera transition forgotten");
            tree.Update(new[]{.045f,0},.016f,5.11f);
            Check(tree.Current==1 && tree.Previous<0,"a different pose must not reuse obsolete geometry");
            tree.Update(levels,.005f,5.12f,2);
            Check(tree.Current==2 && tree.Previous<0,"roof cutaway requires detachable pieces");
        }
    }
}
