namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        ThreePeaks peaks;
        int originalSurface,originalSky,originalPiste;

        void BeginPeaks()
        {
            if(!quickSki || Race!=null) return;
            originalPiste=freeRun;
            originalSurface=practiceSurface;
            originalSky=practiceSky;
            peaks=new ThreePeaks();
            NextPeak();
        }
        void NextPeak()
        {
            if(peaks==null || Race!=null && !peaks.Advance(Race)) return;
            practiceSurface=peaks.Surface;
            practiceSky=peaks.Sky;
            freeRun=Game.s.runs.Find(r=>r.plan==peaks.Plan).id;
            Game.PracticeConditions(practiceSurface,practiceSky);
            StartFree();
        }
        void LeavePeaks()
        {
            peaks=null;
            freeRun=originalPiste;
            practiceSurface=originalSurface;
            practiceSky=originalSky;
            Game.PracticeConditions(practiceSurface,practiceSky);
        }
        void PeaksResult(Slalom lead)
        {
            var other=lead.partner; bool duo=other!=null,final=peaks.Heat==2;
            var panel=Box(Box(Root,"overlay center"),"dialog capture");
            body=panel;
            int a=peaks.Total(lead),b=peaks.Total(other,true);
            Label(panel,"THREE PEAKS    /    "+(peaks.Heat+1)+" OF 3    /    "+peaks.Name.ToUpperInvariant(),"eyebrow mint");
            var title=final?duo?a==b?"Dead heat":a>b?"P1 wins":"P2 wins":a==9?"Perfect tour":a>=6?"Gold tour":a>=3?"Silver tour":"Tour finish":lead.course.run.name;
            Label(panel,title,"condensed huge");
            Note(peaks.Goal);
            void Show(Slalom s,bool second)
            {
                string done=s.timeout?"Time up":peaks.Heat==0?s.Form.turns+" turns":peaks.Heat==1?s.Form.spins+" spins":$"{s.Score:0.00} s";
                Stat((duo?second?"P2    ":"P1    ":"")+done,peaks.Stars(s)+" / 3 stars",second?"gold":"mint");
            }
            Show(lead,false);
            if(duo)
            {
                Show(other,true);
                Stat("Standings","P1   "+a+"      P2   "+b);
            }
            Stat(duo?"Team total":"Tour total",peaks.Combined(lead)+" / "+(duo?18:9)+" stars","gold");
            if(final) Stat("Local best",(duo?Game.s.teamStars:Game.s.soloStars)+" stars");
            Act("Watch replay",()=>{replay=0; Paused=false; snapView=needsHud=true;},"","free-replay");
            if(final)
            {
                Act("Retry final leg",StartFree);
                Act("Back to free skiing",EndRace,"primary","tour-end");
            }
            else
            {
                Pair("Leave tour",EndRace,"Retry this leg",StartFree);
                Act(peaks.Heat==0?"Next    /    Wild Twelve":"Final    /    Hochalm",NextPeak,"primary large","next-peak");
            }
        }
    }
}
