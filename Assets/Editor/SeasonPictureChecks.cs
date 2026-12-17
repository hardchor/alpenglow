using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckAlbum()
        {
            count=0; v=Valley.Read();
            Pictures();
            Debug.Log($"PASS photo album    {count} checks");
        }
        static void Pictures()
        {
            var g=Resort(0);
            Check(g.Blocker("groomer")!=null && g.Blocker("cafe")!=null && g.Blocker("ski")==null,"photo prerequisites");
            var p=new Visitor{id=32,mode=Activity.Crossing,pos=v.Beside(v.towns[2].x+43,2),trip=new Transfer{ski=true,next=1}};
            Check(g.Decisive("bridge",p),"bridge print possible on the upper deck");
            p.trip.next=0;
            Check(!g.Decisive("bridge",p),"bridge print not at foot of bridge");
            p.mode=Activity.Ski; p.metres=72; p.plan=new[]{new Leg{run=g.s.runs[0].id,end=168}};
            Check(!g.Decisive("ski",p),"turn must be visible");
            p.bank=.3f;
            Check(g.Decisive("ski",p),"edging");
            p.mode=Activity.Fall;
            p.time=.49f; p.recovery=2;
            Check(g.Decisive("tumble",p),"fall timing");
            p.time=1.64f;
            Check(!g.Decisive("tumble",p),"recovering");
            var start=g.s.cash;
            var frame=new byte[]{0xff,0xd8,0xff,0xd9};
            Check(g.KeepPrint("view",frame,0)==0 && g.KeepPrint("apres",frame,0)==0 && g.Prints==0,"bonus and free shot separate");
            for(int i=0;i<8;i++)
            {
                string key=Season.Assignments[i];
                int euros=g.KeepPrint(key,frame,v.towns[2].x);
                Check(euros==(i==3?800:i==7?2200:0),"photo reward "+i);
                Check(g.KeepPrint(key,frame,v.towns[1].x)==0 && g.Prints==i+1,"no duplicate reward "+i);
                Check(g.FindPrint(key).place==v.towns[1].name,"photo location");
                if(i==3) g=Season.Restore(v,g.Save());
            }
            var restored=Season.Restore(v,g.Save());
            Check(restored.s.album.Count==10 && restored.Prints==8 && restored.s.cash==start+3000 && restored.s.books.prizes==3000,"postcard save");
            Check(restored.FindPrint("bridge").image==System.Convert.ToBase64String(frame),"actual image data");
        }
    }
}
