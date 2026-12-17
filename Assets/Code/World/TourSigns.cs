using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        PisteEdges edges;
        Network signedNetwork;
        readonly List<(int run,int exit,string model,Vector3 position,Quaternion rotation)> signs=new();

        void BuildSigns(Season g)
        {
            signedNetwork=g.net;
            signs.Clear();
            var seen=new HashSet<(int,int,int)>();
            foreach(var trip in g.net.trips)
            for(int i=1;i<trip.legs.Length;i++)
            {
                var approach=trip.legs[i-1];
                var branch=trip.legs[i];
                if(approach.run<=0 || branch.run<=0 || branch.run==approach.run) continue;
                var piste=g.Trail(approach.run);
                var path=piste.path;
                float at=approach.end;
                int junction=RoundToInt(at*5);
                if(!seen.Add((piste.id,junction,branch.run))) continue;
                var dir=path.Direction(Max(0,at-5));
                var turn=g.Trail(branch.run).path.Direction(branch.start+4);
                float lateral=Vector2.Dot(Right(dir),turn);
                void Mark(int exit,float side,string id)
                {
                    for(int offset=5;offset<=25 && at>=offset;offset+=4)
                    for(int s=1;s>=-1;s-=2)
                    {
                        var point=path.Point(at-offset,s*side*(piste.width*.5f+1.55f));
                        if(!edges.Clear(point,piste)) continue;
                        var basePos=map.Ground(point);
                        if(signs.Exists(a=>(a.position-basePos).sqrMagnitude<10)) continue;
                        signs.Add((piste.id,exit,id,basePos,Face(path.Direction(at-offset))));
                        return;
                    }
                }
                Mark(branch.run,Sign(lateral),Abs(lateral)<.15f?"PisteSignStraight":lateral>0?"PisteSignRight":"PisteSignLeft");
                // Merged legs in a through trip retain a single run ID. Never
                // advertise a straight continuation unless it really is usable.
                bool through=g.net.trips.Exists(t=>System.Array.Exists(t.legs,
                    l=>l.run==piste.id && l.start<at-.1f && l.end>at+.1f));
                if(through && seen.Add((piste.id,junction,piste.id))) Mark(piste.id,-Sign(lateral),"PisteSignStraight");
            }
        }

        void Fingerpost(Season g,Visitor p,TourFork fork)
        {
            if(signedNetwork!=g.net) BuildSigns(g);
            foreach(var sign in signs)
            {
                float distance=Vector3.Distance(eye,sign.position);
                if(distance>240 || !models.Visible(sign.position,4)) continue;
                var post=Prop(sign.model,sign.position,sign.rotation,distance/24,"Ground");
                if(fork.trip!=null && p?.Leg.run==sign.run && fork.id==sign.exit)
                    Particle(post.Node("RouteBadge").position,.34f,.78f,new Color(1,.66f,.11f));
            }
        }
    }
}
