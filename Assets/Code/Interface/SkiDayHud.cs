using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void CopyCode()
        {
            GUIUtility.systemCopyBuffer=room.Code;
            copyUntil=Time.unscaledTime+2;
        }
        void DayHud()
        {
            System.Array.Clear(tags,0,3);
            var me=Local;
            if(exitDay || Day.Lobby)
            {
                var panel=Box(Box(Root,"overlay center"),"dialog day-lobby capture");
                Label(panel,"GLEMMTAL     /     SKI DAY","eyebrow teal");
                if(exitDay)
                {
                    bool end=room.Host && !room.Practice;
                    Label(panel,end?"End the day for everyone?":"Leave the mountain?","condensed drawer-title");
                    Label(panel,$"{me.completed} runs    ·    {me.Total} pts    ·    {me.Best:0} m clean");
                    Button(panel,"Keep riding   Esc",()=>{ exitDay=false; needsHud=true; },"primary");
                    Button(panel,end?"End room   Enter":"Leave   Enter",()=>LeaveDay());
                    return;
                }
                Label(panel,"First chair","condensed huge");
                foreach(var p in Day.team)
                    Label(panel,p.Name+"    /    "+(p.Board?"Snowboard":"Skis")+"     ·     "+
                        (p==me?"You":Day.Here(p.slot)?"Ready":"Open"),Day.Here(p.slot)?"bold teal":"");
                if(room.Host)
                {
                    if(room.Online) Label(panel,"Room   "+room.Code,"bold teal");
                    var copy=Button(panel,"Copy invite",CopyCode);
                    reads.Add(()=>copy.text=Time.unscaledTime<copyUntil?"Copied":"Copy invite");
                    Button(panel,"Start skiing   Enter",()=>room.Waiting=false,"primary large");
                    Label(panel,room.Online?"Wait for everyone before starting.":"Friends can join later with the same code.","mini");
                }
                else Label(panel,"Waiting for the host to start.");
                Button(panel,"Leave   Esc",()=>LeaveDay());
                return;
            }
            foreach(var p in Day.team) if(p!=me && Day.Here(p.slot))
                tags[p.slot]=Label(holder,p.Name,"day-tag dark bold");
            var summary=Box(Root,"day-score dark");
            Live(summary,()=>Game.Clock+"    /    "+me.Name+"   ·   "+me.Status,"mint bold");
            Live(summary,()=>Race.finished?$"{me.Total} pts   ·   {me.Best:0} m clean":Day.InRace(me.slot)?$"Race   {Race.Score:0.00} s    ·    {Race.rider.speed*3.6f:0} km/h":
                $"{Race.rider.speed*3.6f:0} km/h     {me.Total} pts     {me.Best:0} m clean","bold");
            Live(summary,()=>Race.ride!=null?(world.Helmet?"A / D   Look around":"C   Switch view"):
                me.AtBase?(me.waiting?"Enter   Leave for lift":"Space   Hold at base"):
                me.direct?"G   Direct    ·    Take a glade":"G   Guided    ·    Shift to spin","mini");
            var tools=Box(Root,"day-tools dark row");
            Button(tools,"Map   Tab",()=>{ standings=!standings; needsHud=true; },"invert");
            Button(tools,"Race   R",()=>commands|=DayKey.Race,"invert","day-race");
            Button(tools,"View   C",CycleCamera,"invert");
            Button(tools,"Exit",()=>{ exitDay=needsHud=true; },"invert");
            var center=Box(Root,"overlay center");
            var cue=Live(center,()=>Race.count>0?CeilToInt(Race.count/30f).ToString():
                Race.finished?"":Race.BalanceHint!=""?Race.BalanceHint:Race.flashUntil>Race.Elapsed?Race.flash:
                Race.Elapsed<2?Day.Surface(me.next)+"   ·   WASD":"", "ski-flash dark bold");
            reads.Add(()=>cue.style.opacity=cue.text==""?0:1);
            var bottom=Box(Root,"ski-tools center");
            var news=Live(bottom,()=>Day.Invite>=0?
                Day.team[Day.Invite].Name+"   /   "+Day.Challenge+"   ·   "+((Day.Accept&(1<<me.slot))==0?"R to race":"Ready")+"   "+CeilToInt(Day.Remaining/30f)+" s":
                Day.NewsFor(me)??(Day.InRace(me.slot) && me.AtBase?"Waiting at the finish":""),
                "day-news dark gold bold");
            reads.Add(()=>news.style.display=news.text==""?DisplayStyle.None:DisplayStyle.Flex);
            if(me.AtBase && !Day.InRace(me.slot))
            {
                if(me.stop?.mode==Activity.Break) Live(bottom,()=>Day.Tip,"day-news dark mint bold");
                var next=Box(bottom,"tray dark center");
                Live(next,()=>Day.Feeder(me.next).name+"    /    "+Day.Slope(me.next).name+"   ·   "+Day.Surface(me.next)+
                    (me.waiting?"   ·   Holding":Day.InRace(me.slot)?"":me.departure<=Day.Tick?"   ·   In line":
                    $"   ·   {CeilToInt((me.departure-Day.Tick)/30f)} s"),"mint bold");
                var bar=Row(next); bar.AddToClassList("day-choice");
                void Key(string name,DayKey key)=>Button(bar,name,()=>commands|=key,"invert");
                Key("‹  A",DayKey.Left); Key("D  ›",DayKey.Right); Key("Lift   Enter",DayKey.Go);
                var hold=Button(bar,"Wait",()=>commands|=DayKey.Wait,"invert");
                reads.Add(()=>hold.text=me.waiting?"Resume":"Wait");
                Key("Meet   M",DayKey.Meet);
                if(me.stop?.mode!=Activity.Break) Key("Hut   H",DayKey.Hut);
                if(me.stop?.Dancing!=true) Key("Après   P",DayKey.Party);
            }
            if(Race.ride!=null)
            {
                var skip=Button(Box(bottom,"tray dark"),"",()=>commands|=DayKey.Go,"invert");
                reads.Add(()=>skip.text=Day.Slope(me.next).name+"    /    "+(me.skip?"Waiting for votes":"Skip together   Enter"));
            }
            if(standings) DayBoard();
        }

        void DayBoard()
        {
            var frame=Box(Root,"day-board dark");
            Live(frame,()=>$"TEAM    /    {Day.Drop:0} m vertical    ·    {Day.Stamps} of {Day.Count} pistes","mint bold");
            var chart=Box(frame,"chart");
            chart.style.backgroundImage=new StyleBackground(Relief());
            chart.generateVisualContent+=c=>{ if(room!=null) DrawChart(chart,c.painter2D,false); };
            foreach(var friend in Day.team) if(Day.Here(friend.slot))
            {
                var p=friend;
                var icon=Label(chart,p.Name[..1],p==Local?"day-pin bold selected":"day-pin bold dark");
                reads.Add(()=>{
                    var at=WorldUV(p.Body.pos);
                    int offset=0;
                    foreach(var other in Day.team)
                        if(Day.Here(other.slot) && other!=p && (p.Body.pos-other.Body.pos).sqrMagnitude<100*100)
                            offset+=other.slot<p.slot?1:-1;
                    icon.style.left=Length.Percent(Clamp(100*at.x+offset*3.5f,4,96));
                    icon.style.top=Length.Percent(100*at.y);
                });
                Live(frame,()=>p.Name+"   /   "+p.Status+"    ·    "+p.Total+" pts",p==Local?"gold bold":"bold");
                Live(frame,()=>$"Runs {p.completed}  ·  Wins {p.wins}  ·  Clean {p.Best:0} m  ·  Falls {p.falls+(p.run.finished?0:p.run.Falls)}","mini");
            }
            Live(frame,()=>Day.Tip,"mini mint day-hint");
            if(room.Host && !room.Practice && !room.Online)
            {
                var button=Button(frame,"Copy invite",CopyCode,"invert");
                reads.Add(()=>button.text=Time.unscaledTime<copyUntil?"Copied":"Copy invite");
            }
            if(room.Practice) Label(frame,"Practice   ·   Two computer riders","mini");
        }

        void DayTags()
        {
            if(Race==null || exitDay || Day.Lobby) return;
            var size=Root.contentRect.size;
            float lastX=-1000,lastY=-1000;
            foreach(var p in Day.team)
            {
                var tag=tags[p.slot];
                if(tag==null || !Day.Here(p.slot)) continue;
                float height=p.stop==null?2.35f:p.stop.Dancing?2.01f:1.07f;
                var at=world.Position(Game,p.Body)+Vector3.up*height;
                var screen=view.WorldToViewportPoint(at);
                float distance=Vector3.Distance(at,view.transform.position);
                bool visible=screen.z>0 && screen.x>0 && screen.x<1 && screen.y>0 && screen.y<1 && distance<260;
                tag.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                if(!visible) continue;
                tag.text=p.Name+(distance>12?$"   {distance:0} m":"");
                float x=Clamp(screen.x*size.x-45,5,size.x-96),y=(1-screen.y)*size.y-24;
                if(Abs(x-lastX)<96 && Abs(y-lastY)<26) y=lastY+26;
                tag.style.left=lastX=x;
                tag.style.top=lastY=y;
            }
        }
    }
}
