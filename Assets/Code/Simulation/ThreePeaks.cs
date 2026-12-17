using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class ResortData
    {
        public int soloStars,teamStars;
    }

    // Only completed legs are banked. Retrying or replaying the current leg
    // replaces that attempt and can never award the same stars twice.
    public sealed class ThreePeaks
    {
        public int Heat {get; private set;}
        int red,green;
        public int Plan=>Heat switch { 0=>0,1=>5,_=>2 };
        public int Surface=>Heat switch { 0=>0,1=>3,_=>2 };
        public int Sky=>Heat==1?1:0;
        public string Name=>Heat switch { 0=>"Rhythm",1=>"Air",_=>"Speed" };
        public string Goal=>Heat switch {
            0=>"Link turns    4 / 8 / 12",
            1=>"Land 360s    1 / 2 / 3",
            _=>"Finish in    26 / 23 / 21 s"
        };
        public int Stars(Slalom run)
        {
            if(run==null || run.timeout) return 0;
            return Heat switch {
                0=>Min(3,run.Form.turns/4),
                1=>Min(3,run.Form.spins),
                _=>!run.finished?0:run.Score<=21?3:run.Score<=23?2:run.Score<=26?1:0
            };
        }
        public int Total(Slalom run,bool second=false)=>(second?green:red)+Stars(run);
        public int Combined(Slalom lead)=>Total(lead)+(lead.partner!=null?Total(lead.partner,true):0);
        public bool Advance(Slalom lead)
        {
            if(Heat>=2 || !Matches(lead)) return false;
            red+=Stars(lead);
            green+=Stars(lead.partner);
            Heat++;
            return true;
        }
        bool Matches(Slalom lead)=>lead!=null && lead.free && lead.Complete &&
            lead.course.run.plan==Plan && lead.Category/4==Surface;
        public void Record(ResortData book,Slalom lead)
        {
            if(Heat!=2 || !Matches(lead)) return;
            if(lead.partner==null) book.soloStars=Max(book.soloStars,Combined(lead));
            else book.teamStars=Max(book.teamStars,Combined(lead));
        }
    }
}
