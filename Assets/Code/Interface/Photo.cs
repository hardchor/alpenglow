using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        Texture2D developed;
        Print viewing;
        partial void CloseAlbum()
        {
            if(developed) Destroy(developed);
            developed=null; viewing=null;
        }
        // A print taken from a live ride is a temporary overlay. Closing it
        // returns to the same seat, steering mode, speed and pause state.
        bool Reviewing => Page=="Gallery" && IsTracking;
        partial void Album()
        {
            bool album=Page=="Gallery";
            if(album)
            {
                if(Reviewing)
                    Act(Following?.tour!=null?"Back to the tour":"Return to view",()=>Open(null),"primary","resume-view");
                else Act("Find a new picture",()=>Open("Camera"),"positive");
                if(Game.s.album==null || Game.s.album.Count==0)
                {
                    Note("Take your first picture with P.");
                    return;
                }
                foreach(var shot in Game.s.album)
                    Line(Caption(shot.id),"Day "+shot.day+"    "+shot.time,()=>ShowPrint(shot),
                        shot==viewing?"chosen":"");
                Note("One print per assignment. A new picture replaces its previous print. Export a copy to keep both.");
                ShowFrame(viewing??Game.s.album[0]);
                return;
            }
            Stat("Postcards",()=>Game.Prints+"  /  8");
            Meter(()=>Game.Prints/8f);
            Note("Earn €800 for four different prints and €2,200 for all eight. Wait for the subject, then press P.");
            Pair("Free view",()=>Finder("view"),"View album",()=>Open("Gallery"),"positive");
            Section("Assignments");
            foreach(string id in Season.Assignments)
            {
                var job=id;
                Line(Caption(id),Game.FindPrint(id)!=null?"In album":"Find",()=>Finder(job),"","find-"+id);
                Note(Game.Blocker(id)??Hint(id));
            }
            Section("Saalbach");
            Act("Group photo",()=>Finder("apres"),"positive");
            Note("One extra print on the terraces. It has a separate spot in your album.");
        }
        void ShowPrint(Print shot)
        {
            CloseAlbum(); viewing=shot; needsHud=true;
        }
        void ShowFrame(Print shot)
        {
            if(shot==null) return;
            if(shot!=viewing || !developed)
            {
                CloseAlbum(); viewing=shot;
                developed=new Texture2D(2,2,TextureFormat.RGB24,false);
                try
                {
                    if(!developed.LoadImage(Convert.FromBase64String(shot.image),true))
                        throw new FormatException("Invalid photograph");
                }
                catch(Exception)
                {
                    CloseAlbum(); Note("Could not display this picture."); return;
                }
            }
            var frame=Box(Root,"bigmap dark capture");
            frame.pickingMode=PickingMode.Position;
            var top=Row(frame);
            Label(top,Caption(shot.id),"condensed drawer-title light");
            Button(top,"Export JPEG",()=>Export(shot),"positive","export");
            var photo=Add(frame,new Image{image=developed,scaleMode=ScaleMode.ScaleToFit},"grow");
            photo.style.minHeight=0;
            Label(frame,$"{shot.place.ToUpperInvariant()}    /    DAY {shot.day}     {shot.time}","eyebrow mint legend-title");
        }
        void Export(Print shot)
        {
            try
            {
                string dir=Path.Combine(Path.GetDirectoryName(regular.path),"Postcards");
                Directory.CreateDirectory(dir);
                string name=$"Alpenglow-{DateTime.Now:yyyyMMdd-HHmmssfff}.jpg";
                File.WriteAllBytes(Path.Combine(dir,name),Convert.FromBase64String(shot.image));
                Notify("JPEG saved to Postcards");
                if(!Application.isEditor && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST")))
                    Application.OpenURL(new Uri(dir+Path.DirectorySeparatorChar).AbsoluteUri);
            }
            catch(Exception e)
            {
                Debug.LogWarning("Cannot export the postcard. "+e.Message);
                Notify("Could not export the postcard");
            }
        }
        partial void CameraKey()
        {
            if(Page!="Photo") { Finder("view"); return; }
            if(capturing) return;
            if(!Ready) { Notify(found?Hint(Assignment):"Waiting for a subject"); return; }
            StartCoroutine(Shutter());
        }
        partial void PhotoHud()
        {
            var top=Box(Root,"header row");
            var card=Box(top,"tray dark");
            Label(card,Caption(Assignment),"bold mint");
            Live(card,()=>!found?"Waiting for the subject":Ready?"In frame    Press P":Hint(Assignment),"light");
            var controls=Box(top,"tray dark row capture");
            var speed=Button(controls,"",Pause,"invert");
            reads.Add(()=>speed.text=Paused?"Resume":"Pause");
            Gap(controls);
            Button(controls,"Exit",LeaveFinder,"invert","exit-finder");
            var cross=Box(Root,"overlay");
            cross.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                float w=cross.contentRect.width,h=cross.contentRect.height;
                pen.strokeColor=Ready?new Color(.42f,1,.75f,.91f):new Color(1,1,1,.73f);
                pen.lineWidth=2.3f;
                for(int i=-1;i<=1;i+=2)
                    for(int j=-1;j<=1;j+=2)
                    {
                        Vector2 p=new(w*(.5f+.324f*i),h*(.5f+.304f*j));
                        pen.BeginPath(); pen.MoveTo(p-Vector2.right*i*36); pen.LineTo(p); pen.LineTo(p-Vector2.up*j*36); pen.Stroke();
                    }
            };
            var bar=Box(Box(Root,"lower"),"tray row dark capture");
            Label(bar,"Drag to orbit     Scroll to zoom","light");
            Gap(bar); Gap(bar);
            var button=Button(bar,"Take photo    P",()=>CameraKey(),"large primary","shutter");
            reads.Add(()=>{button.SetEnabled(Ready);cross.MarkDirtyRepaint();});
        }
        IEnumerator Shutter()
        {
            capturing=true;
            Root.style.display=DisplayStyle.None;
            yield return new WaitForEndOfFrame();
            Texture2D shot=null;
            bool ok=false;
            try
            {
                shot=ScreenCapture.CaptureScreenshotAsTexture();
                if(!shot) throw new InvalidOperationException("No frame returned");
                byte[] jpg=Compress(shot);
                int prize=Game.KeepPrint(Assignment,jpg,centre.x);
                dirty=true;
                Notify(prize>0?"Postcard bonus    "+Signed(prize):"Postcard saved");
                ok=true;
            }
            catch(Exception e)
            {
                Debug.LogWarning("Photo unavailable. "+e.Message);
                Notify("Could not save this view");
            }
            finally
            {
                if(shot) Destroy(shot);
                Root.style.display=DisplayStyle.Flex;
                capturing=false;
            }
            if(!ok) yield break;
            Paused=initialPause;
            Assignment=null;
            ShowPrint(Game.s.album[0]);
            Open("Gallery");
            if(Reviewing) Paused=true;
        }
        static byte[] Compress(Texture2D shot)
        {
            int longest=Max(shot.width,shot.height);
            if(longest<=2048) return shot.EncodeToJPG(90);
            int w=shot.width*2048/longest,h=shot.height*2048/longest;
            var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prev=RenderTexture.active;
            var small=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                Graphics.Blit(shot,target);
                RenderTexture.active=target;
                small.ReadPixels(new Rect(0,0,w,h),0,0);
                return small.EncodeToJPG(90);
            }
            finally
            {
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(target);
                Destroy(small);
            }
        }
    }
}
