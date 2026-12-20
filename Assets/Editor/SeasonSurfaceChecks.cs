using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        static void CheckSnowMargins()
        {
            var snow=new Snowpack(v);
            Piste Strip(int id,Vector2 axis)=>new Piste {
                id=id,width=18,path=Route.Draw(v,new[]{-axis*45,axis*45},"easy",18)
            };
            var main=Strip(1,Vector2.up);
            var branch=Strip(2,Vector2.right);
            var runs=new System.Collections.Generic.List<Piste>{main};
            snow.LayOut(runs);
            var edge=snow.At(new Vector2(9,0));
            var shoulder=snow.At(new Vector2(6,0));
            Check(edge.inset<.001f && Abs(shoulder.inset-3)<.001f && shoulder.edge==1,
                "grooming remains effective throughout the visual fade");
            Check(snow.At(main.Start).inset<.001f && snow.At(main.Finish).inset<.001f,
                "prepared snow fades at both ends");
            snow.Carve(shoulder.p,88,.5f,0,false,1,1);
            var wear=snow.Pack();
            runs.Add(branch);
            snow.LayOut(runs);
            Check(edge.inset>8 && shoulder.inset>8,"no side seam across a junction");
            runs.Reverse();
            snow.LayOut(runs,true);
            Check(edge.inset>8 && shoulder.inset>8,"junction coverage independent of build order");
            runs.Remove(branch);
            snow.LayOut(runs);
            Check(edge.inset<.001f && Abs(shoulder.inset-3)<.001f && snow.Pack()==wear,
                "removing a branch restores the shoulder and preserves saved wear");
        }

        static void PlotsAndSnow()
        {
            CheckSnowMargins();
            var g=Resort(0,200000);
            var r=g.s.runs[0];
            Check(g.snow.Count>8000,"ground grid");
            var fresh=g.snow.Inspect(r);
            Check(fresh.cord==100 && fresh.ice==0 && fresh.moguls==0,"Snow inspector reads the fresh strip");
            Check(Abs(fresh.worst-r.path.distance*.5f)<.01f,"Intact snow has no damage at the tapered boundary: "+fresh.worst);
            var margin=g.snow.At(r.path.Point(r.path.distance*.61f,r.width*.32f));
            float depth=margin.depth;
            margin.depth=0; margin.Update();
            var worn=g.snow.Inspect(r);
            Check(worn.point==margin.p && g.snow.At(worn.point).bare==1 &&
                Vector2.Distance(r.path.Centre(worn.worst),margin.p)>r.width*.27f,"inspection finds the actual off-centre cell");
            margin.depth=depth; margin.Update();
            Check(g.snow.Inspect(r).point==r.Point,"fresh snowfall clears the worn patch");
            var p=r.Point;
            var cell=g.snow.At(p);
            for(int i=0;i<75;i++) g.snow.Carve(p,(float)r.snow,.5f,.5f,false,1,1);
            Check(cell.churn>.9f && cell.polish>.9f && cell.fresh==0,"wear");
            var dump=g.snow.Pack();
            var restored=Resort();
            restored.snow.Unpack(dump);
            Check(restored.snow.Pack()==dump,"lossless tracks");
            var forward=r.path.Direction(r.path.distance/2);
            var dummy=p+forward*Snowpack.CombOffset;
            g.snow.Till(p,p,forward);
            Check(cell.churn>.9f,"stationary implement");
            g.snow.Till(dummy-forward*.2f,dummy,forward);
            Check(cell.churn>.9f,"cab ahead leaves surface unchanged");
            g.snow.Till(p-forward*.2f,p,forward);
            Check(cell.churn==0 && cell.fresh==1,"comb passes");
            var b=g.Plots("school",r.Finish);
            Check(b.Count>0 && g.Reach(b[0].pos)==1,"recommended site");
            var site=g.Construct(b[0]);
            Check(site!=null && site.Price(v)==26 && site.Seats==7,"school");
            double cash=g.s.cash;
            Check(g.Construct(b[0])==null && g.s.cash==cash,"stale plot");
            Check(g.Upgrade(site) && site.Seats==11 && site.Price(v)==34,"school expansion");
            Check(g.SellFacility(site),"sell school");
            var proposals=g.Plazas(r);
            Check(proposals.Count>0,"plaza survey");
            var plaza=g.Construct(proposals[0]);
            Check(plaza!=null && g.Connected(plaza),"mountain frontage "+g.Message);
            Check(!g.SellFacility(r),"plaza protects piste");
            var cafe=g.RentLot(plaza,0,"cafe");
            Check(cafe!=null && cafe.Price(v)==14,"build café "+g.Message);
            Check(g.RentLot(plaza,0,"restaurant")==null,"occupied");
            var occupied=new System.Collections.Generic.HashSet<Vector2>();
            for(int i=0;i<8;i++)
            {
                var place=Terraces.Seat(v,cafe,i);
                var pos=cafe.Seat(i);
                Check(occupied.Add(pos) && Abs(place.y-Terraces.Seat(v,cafe,i%2).y)<.001f,"One flat bench per side");
                Check(place.y>v.Height(cafe.Table(i))+.71f,"Seat above raised deck");
            }
            var bar=g.RentLot(plaza,1,"bar");
            var hut=g.RentLot(plaza,2,"restaurant");
            Check(bar!=null && hut!=null && !g.SellFacility(plaza),"full plaza");
            Check(g.SellFacility(cafe) && g.SellFacility(bar) && g.SellFacility(hut) && g.SellFacility(plaza),"clear plaza");
            int previous=0,n=0;
            while(r.coverage<r.Sections && n<10)
            {
                var options=g.SnowSites(r);
                float metres=g.NewCoverage(options[0].pos);
                Check(options.Count>0 && g.Construct(options[0])!=null,"snowmaking site");
                Check(Abs(metres-(r.coverage-previous)*r.path.distance/r.Sections)<.01f,"Cannon survey matches installed coverage");
                Check(g.NewCoverage(options[0].pos)==0,"No double counting an existing cannon");
                Check(r.coverage>previous,"unique additional coverage");
                previous=r.coverage; n++;
            }
            Check(r.coverage==r.Sections && n>=2,"skiable coverage");
        }
    }
}
