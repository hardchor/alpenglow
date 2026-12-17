using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Print
    {
        public string id,image,time,place;
        public int day;
    }
    public sealed partial class ResortData
    {
        public List<Print> album=new();
    }
    public sealed partial class Season
    {
        public static readonly string[] Assignments={"balloon","fox","bus","ski","bridge","cafe","groomer","tumble"};
        public Print FindPrint(string id) => s.album?.Find(p=>p.id==id);
        public int Prints
        {
            get {
                int count=0;
                foreach(var id in Assignments) if(FindPrint(id)!=null) count++;
                return count;
            }
        }
        public int KeepPrint(string id,byte[] jpg,float east)
        {
            if(id!="view" && id!="apres" && Array.IndexOf(Assignments,id)<0) throw new ArgumentException("Photo subject");
            if(jpg==null || jpg.Length==0 || jpg.Length>4*1024*1024) throw new ArgumentException("Photo size");
            s.album??=new List<Print>();
            int before=Prints;
            var shot=new Print{id=id,image=Convert.ToBase64String(jpg),time=Clock,day=s.day,place=map.towns[map.District(east)].name};
            s.album.RemoveAll(p=>p.id==id);
            s.album.Insert(0,shot);
            int after=Prints;
            int bonus=after==before?0:after==4?800:after==8?2200:0;
            if(bonus>0) Prize(bonus);
            return bonus;
        }
        public static float Toast(float seconds)=>SmoothStep(0,1,(Cos(seconds*2.05f)+.18f)*1.68f);
        public static float Sip(float seconds,int id)=>SmoothStep(0,1,(Sin((seconds*2+id*4.83f)*.91f)-.15f)*1.32f);
        public string Blocker(string id)
        {
            switch(id)
            {
                case "apres": return s.tick>=LastDance?"Terraces reopen at 08:00":null;
                case "balloon": return Weather.cm>0?"Wait for clear weather":null;
                case "groomer": return Busy>0?null:Teams==0?"Buy a snowcat and hire a driver":"Dispatch a snowcat";
                case "cafe":
                    if(!s.buildings.Exists(b=>b.spec.Food && b.Open)) return "Build a café, restaurant or bar";
                    goto case "ski";
                case "ski": case "bridge": case "tumble":
                    if(net.trips.Count==0 && s.people.Count==0) return "Open a circuit";
                    return null;
                default: return null;
            }
        }
        public bool Candidate(string id,Visitor p)
        {
            return id switch {
                "ski"=>p.mode==Activity.Ski && p.metres-p.Leg.start>23 && p.Leg.end-p.metres>11,
                "bridge"=>p.mode==Activity.Crossing && p.trip?.ski==true,
                "cafe"=>p.mode==Activity.Break && p.seat<8 && Shop(p.service)?.spec.Food==true,
                "tumble"=>p.mode==Activity.Fall, _=>false
            };
        }
        public bool Decisive(string id,Visitor p)
        {
            return Candidate(id,p) && id switch {
                "ski"=>Abs(p.bank)>.164f, "bridge"=>CrossingHeight(p)>5.85f,
                "cafe"=>Sip(Seconds,p.id)>.39f, "tumble"=>p.time>.31f && p.recovery-p.time>.59f,
                _=>false
            };
        }
    }
}
