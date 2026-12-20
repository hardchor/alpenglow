using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Never hydrate a resort save from a shared file. Construct a new day from
    // validated building inputs. A visitor's records and the host's ghosts stay separate.
    public sealed class Invitation
    {
        public const int Limit=1024*1024;
        public const string Format="alpenglow-visit-1";
        public string title;
        public int skipped;
        public readonly Dictionary<string,RaceRecord> ghosts=new();

        internal static void Require(bool ok,string reason)
        {
            if(!ok) throw new InvalidDataException(reason);
        }

        internal static string Label(string text,string fallback,int limit=64)
        {
            if(string.IsNullOrEmpty(text)) return fallback;
            var clean=new StringBuilder();
            foreach(char c in text)
            {
                if(clean.Length>=limit) break;
                if(c!='<' && c!='>' && !char.IsControl(c)) clean.Append(c);
            }
            if(clean.Length>0 && char.IsHighSurrogate(clean[^1])) clean.Length--;
            string value=clean.ToString().Trim();
            return value.Length==0?fallback:value;
        }
    }

    public sealed partial class Season
    {
        public Invitation Visiting {get; private set;}

        public RaceRecord RivalFor(Course course,bool board)
        {
            if(Visiting==null || !Visiting.ghosts.TryGetValue(course.Id(board),out var record)) return null;
            return record.line==course.Line?record:null;
        }

        static double Number(JToken value)
        {
            Invitation.Require(value!=null && (value.Type==JTokenType.Integer || value.Type==JTokenType.Float),
                "A number is missing");
            double n=(double)value;
            Invitation.Require(double.IsFinite(n),"A number is out of range");
            return n;
        }

        static int Whole(JToken value,int min,int max)
        {
            double n=Number(value);
            Invitation.Require(n>=min && n<=max && n==Math.Truncate(n),"A count or ID is out of range");
            return (int)n;
        }

        static JArray Entries(JToken token,int count)
        {
            Invitation.Require(token is JArray a && a.Count<=count,"Missing or oversized list");
            return (JArray)token;
        }

        static JObject Item(JToken token)=>token as JObject??throw new InvalidDataException("Expected a list entry");
        static string Text(JToken token)=>token?.Type==JTokenType.String?(string)token:null;

        // Web 49 constructs each shared layout with newValley(), whose winter
        // seed is 44. Guests use the separate starting stream in ResortData.
        public static Season OpenVisit(Valley map,string json,uint winterSeed=44)
        {
            Invitation.Require(!string.IsNullOrEmpty(json) && json.Length<=Invitation.Limit &&
                Encoding.UTF8.GetByteCount(json)<=Invitation.Limit,"Invitations must fit in 1 MiB");
            try
            {
                using var input=new StringReader(json);
                using var reader=new JsonTextReader(input){MaxDepth=12,DateParseHandling=DateParseHandling.None};
                var data=JObject.Load(reader,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                Invitation.Require(!reader.Read() && Text(data["format"])==Invitation.Format,"Choose an Alpenglow invitation");
                var items=Entries(data["items"],512);
                var tracks=Entries(data["tracks"],10);
                var bridges=Entries(data["bridges"],map.towns.Length);
                int buses=Whole(data["shuttles"],2,6);
                Invitation.Require(buses%2==0,"Choose 2, 4 or 6 buses");
                var g=new Season(map,winterSeed:winterSeed) {Visiting=new Invitation{title=Invitation.Label(Text(data["title"]),"Glemmtal")}};
                g.Shuttles(buses);
                Array.Clear(g.s.bridges,0,g.s.bridges.Length);
                foreach(var entry in bridges) g.s.bridges[Whole(entry,0,map.towns.Length-1)]=1;
                g.OpenLayout(items);
                if(data["tour"]!=null && data["tour"].Type!=JTokenType.Null) g.ReadItinerary(Item(data["tour"]));
                g.ReadReplays(tracks);
                return g;
            }
            catch(Exception e) when(e is JsonException or OverflowException or FormatException or InvalidCastException)
            {
                throw new InvalidDataException("Invalid invitation data",e);
            }
        }

        SurveyPin ReadPoint(JToken src)
        {
            var point=Item(src);
            var pin=new SurveyPin {east=Number(point["x"])-map.originX,south=Number(point["z"])};
            Invitation.Require(map.Inside(pin.Point),"Point outside Glemmtal");
            return pin;
        }

        void OpenLayout(JArray list)
        {
            int points=0;
            double distance=0;
            foreach(var value in list)
            {
                var item=Item(value);
                int id=Whole(item["id"],2,10000000);
                Invitation.Require(Get(id)==null,"Repeated building or route ID");
                int level=item["level"]==null?1:Whole(item["level"],1,3);
                var type=Text(item["type"]);
                var spec=map.FindProduct(type);
                Invitation.Require(spec!=null && type!="gate","Unknown construction type");
                int plan=item["planId"]==null?-1:Whole(item["planId"],0,map.routes.Length-1);
                var template=plan>=0?map.routes[plan]:null;
                Facility f;
                if(spec.IsLift)
                {
                    Invitation.Require(s.lifts.Count<64,"Too many lifts");
                    var a=ReadPoint(item["a"]).Point;
                    var b=ReadPoint(item["b"]).Point;
                    Invitation.Require(Dist(a,b)>=(Route.IsCarpet(type)?14:24),"Lift is too short");
                    if(template!=null) Invitation.Require(template.kind==type && Dist(template.bottom,a)<.01f &&
                        Dist(template.top,b)<.01f,"Stations do not match their plan");
                    var cable=template??Route.Cable(map,a,b,type);
                    string problem=CheckLift(cable);
                    Invitation.Require(problem==null,problem);
                    f=PlaceLift(cable,plan);
                }
                else if(spec.IsTrail)
                {
                    int width=Whole(item["width"],14,42);
                    var path=Entries(item["pts"],4096);
                    points+=path.Count;
                    Invitation.Require(s.runs.Count<96 && path.Count>=2 && points<=4096,"Too many pistes or invalid path");
                    var pins=new SurveyPin[path.Count];
                    var line=new Vector2[path.Count];
                    if(template!=null) Invitation.Require(template.grade==type && template.pins.Length==line.Length,
                        "Piste does not match the plan");
                    for(int i=0;i<line.Length;i++)
                    {
                        pins[i]=ReadPoint(path[i]);
                        line[i]=pins[i].Point;
                        if(i>0) distance+=Dist(line[i],line[i-1]);
                        if(template!=null) Invitation.Require(Dist(template.pins[i],line[i])<.01f,"Piste marker outside its plan");
                    }
                    Invitation.Require(distance<=24000,"More than 24 km of pistes");
                    var trail=template;
                    if(trail==null || trail.width!=width)
                    {
                        trail=Route.Draw(map,line,type,width);
                        Invitation.Require(trail!=null,"Missing piste");
                        trail.controls=pins;
                        plan=-1;
                    }
                    string problem=CheckPiste(trail);
                    Invitation.Require(problem==null,problem);
                    f=PlacePiste(trail,plan);
                }
                else
                {
                    Invitation.Require(plan<0,"A building cannot be a piste or a lift");
                    var b=OpenVenue(item,spec);
                    b.cost=spec.cost;
                    s.buildings.Add(b);
                    f=b;
                }
                f.id=id; f.level=level; f.spec=spec;
                f.name=Invitation.Label(Text(item["name"]),spec.name);
                index.Add(f.id,f);
                s.next=Max(id+1,s.next);
            }
            Invitation.Require(s.runs.Count>0 && s.lifts.Count>0,"A visit needs a lift and a piste");
            s.next=index.Keys.Max()+1;
            Rebuild();
            Invitation.Require(net.trips.Count>0,"Connect a lift and a return piste before inviting guests");
        }

        Building OpenVenue(JObject item,Product spec)
        {
            if(spec.key=="plaza")
            {
                var run=Trail(Whole(item["run"],2,10000000));
                var site=InspectPlaza(run,(float)Number(item["d"]),-Whole(item["side"],-1,1),
                    (float)Number(item["inset"]),out _);
                Invitation.Require(site!=null,"Invalid mountain plaza");
                return site;
            }
            var b=new Building{type=spec.key,plot=-1};
            if(item["plazaId"]!=null)
            {
                b.plaza=Whole(item["plazaId"],2,10000000);
                b.plot=Whole(item["plot"],0,2);
                var q=Shop(b.plaza);
                Invitation.Require(spec.Food && q?.type=="plaza" && Tenant(b.plaza,b.plot)==null,"Missing or occupied plaza lot");
                b.pos=q.Lot(b.plot);
                b.yaw=Valley.Yaw(q.pos-b.pos);
            }
            else
            {
                b.pos=ReadPoint(item).Point;
                double yaw=item["yaw"]==null?0:Number(item["yaw"]);
                b.yaw=180-(float)(yaw%(Math.PI*2))*Rad2Deg;
            }
            var problem=CheckSite(b.pos,spec.key,b.plaza,b.plot,allowIdleGun:true);
            Invitation.Require(problem==null,problem);
            return b;
        }

        void ReadItinerary(JObject tour)
        {
            s.tours.name=Invitation.Label(Text(tour["name"]),"Valley tour",32);
            foreach(var stage in Entries(tour["stages"],TourBook.Limit))
            {
                var item=Item(stage);
                string key=Text(item["key"]);
                var trip=net.trips.Find(o=>o.key==key);
                if(trip==null) { s.tours.stages.Clear(); return; }
                AddStage(trip);
                if(item["stop"]==null || item["stop"].Type==JTokenType.Null) continue;
                int stop=Whole(item["stop"],0,10000000);
                if(TourStops(trip).Exists(b=>b.id==stop)) s.tours.stages[^1].stop=stop;
            }
        }
    }
}
