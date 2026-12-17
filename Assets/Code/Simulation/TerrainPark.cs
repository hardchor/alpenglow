using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        public const int ParkCost=7600,ParkDaily=310,ParkDepth=45,ParkShare=6;
        public static bool SupportsPark(Piste r)=>r?.path!=null && r.Grade>0 && r.width>=16 && r.path.distance>=155;
        public static int ParkJumps(Piste r)=>Max(0,FloorToInt((r.path.distance-94)/72)+1);
        public string ParkIssue(Piste run)
        {
            if(!SupportsPark(run) || Trail(run.id)!=run) return "Choose a red or black piste at least 155 m long and 16 m wide.";
            if(run.grooming) return "Wait for the snowcat to finish.";
            if(Remaining(run)>0) return "Close the piste and let the last skiers finish first.";
            if(run.park) return null;
            if(run.minimum<ParkDepth) return "Need "+ParkDepth+" cm of snow to shape jumps.";
            if(s.cash<ParkCost) return "Insufficient funds.";
            return null;
        }
        public bool SetPark(Piste run,bool build)
        {
            if(run==null || run.park==build || ParkIssue(run)!=null || build && !Spend(ParkCost)) return false;
            run.park=build;
            snow.LayOut(s.runs,true);
            Revision++;
            Notify(run.name+(build?"    Terrain park built":"    Racing line restored"));
            return true;
        }
    }
}
