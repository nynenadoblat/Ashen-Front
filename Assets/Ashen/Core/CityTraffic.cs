using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    internal sealed partial class FieldView
    {
        const float EntryLength=17f; // The graph starts 2 m inside the gate.
        static readonly Color32 Asphalt=new Color32(72,68,72,255);
        static readonly Color32 RoadEdge=new Color32(59,47,44,255);
        static readonly Color32 RoadShoulder=new Color32(108,88,68,255);
        static readonly Color32 RoadGutter=new Color32(51,47,51,255);
        static readonly Color32 Curb=new Color32(189,140,76,255);
        static readonly Color32 Dashes=new Color32(243,205,139,206);

        static Vector3 RoadPoint(Vector2Int p)=>Yard(p.x,p.y);

        // The gate is two metres south of the first cell. Keep the last metre
        // unobstructed for a vehicle turning around at the door.
        void MarkAccess(List<Vector2Int> path,float time)
        {
            if(path.Count==0)return;
            var start=SampleRoad(path,-2);
            for(int i=0;i<path.Count;i++)
            {
                var next=RoadPoint(path[i]);
                Pave(start,next,.19f,new Color32(59,222,202,182));
                start=next;
            }
            for(float d=Mathf.Repeat(time*2.7f,4)-2;d<path.Count-1;d+=4)
                Disc(SampleRoad(path,d)+Vector3.up*.05f,.47f,new Color32(230,254,221,255));
        }

        void Pave(Vector3 a,Vector3 b,float halfWidth,Color32 tint)
        {
            var end=(b-a).normalized*halfWidth;
            var side=Vector3.Cross(Vector3.up,end);
            Quad(a-end-side,a-end+side,b+end+side,b+end-side,tint);
        }

        void LaneMarks(Vector3 a,Vector3 b,Color32 paint)
        {
            // Leave the middle of each junction free of paint.
            var delta=b-a;
            float range=delta.magnitude-2.35f;
            if(range<.5f)return;
            var dir=delta.normalized;
            var side=Vector3.Cross(Vector3.up,dir);
            int n=Mathf.Max(1,Mathf.RoundToInt(range/1.96f));
            var along=dir*Mathf.Min(.47f,.45f*range);
            var across=side*.069f;
            for(int i=-1;i<=1;i+=2)
            {
                var u=a+dir*1.175f+side*(i*.55f);
                var v=u+dir*range;
                var tire=side*.185f;
                Quad(u-tire,u+tire,v+tire,v-tire,new Color32(25,22,27,57));
            }
            for(int i=0;i<n;i++)
            {
                var p=a+dir*(1.175f+range*((i+.5f)/n));
                Quad(p-along-across,p-along+across,p+along+across,p+along-across,paint);
            }
        }

        void DrawStreets(CampaignState city,CityRoads roads,bool preview,float time)
        {
            var berth=roads.Path(8);
            if(berth.Count==0)return;
            var start=RoadPoint(berth[0]);
            var entrance=start-Yard(0,EntryLength,0);
            // Layer the whole network from outside in. Square caps meet exactly at
            // bends and the next layer erases internal kerbs at all intersections.
            for(int pass=0;pass<5;pass++)
            {
                float radius=pass switch {0=>1.32f,1=>1.24f,2=>1.15f,3=>1.07f,_=>.97f};
                Color32 paint=pass switch {
                    0=>RoadEdge,1=>RoadShoulder,2=>RoadGutter,3=>preview?cyan:Curb,
                    _=>preview?new Color32(35,78,83,255):Asphalt
                };
                Pave(entrance,start,radius,paint);
                for(int i=0;i<roads.Nodes.Count;i++)
                    Pave(RoadPoint(roads.Nodes[i]),RoadPoint(roads.Parents[i]),radius,paint);
            }
            Color32 stripe=preview?cyan:Dashes;
            LaneMarks(entrance,start,stripe);
            for(int i=0;i<roads.Nodes.Count;i++)
                LaneMarks(RoadPoint(roads.Nodes[i]),RoadPoint(roads.Parents[i]),stripe);
            if(preview)return;
            DrawStreetFurniture(city,roads,time);

            // Stagger the service fleet on one continuous schedule. Each round
            // trip starts and ends outside the gate, so changes of route are hidden.
            float cycle=0;
            int stops=0;
            for(int id=0;id<8;id++)
            {
                int cells=roads.Path(id).Count;
                if(cells==0)continue;
                cycle+=TripLength(cells);stops++;
            }
            int fleet=Mathf.Min(3,stops);
            for(int i=0;i<fleet;i++)
            {
                float d=Mathf.Repeat(time*2.75f+i*cycle/fleet,cycle);
                for(int id=0;id<8;id++)
                {
                    var route=roads.Path(id);
                    if(route.Count==0)continue;
                    float span=TripLength(route.Count);
                    if(d<span){Drive(city.team,route,d,time);break;}
                    d-=span;
                }
            }
        }

        const float ServiceLane=.54f,Loading=4.8f;
        static float TripLength(int cells)=>2*(EntryLength+cells-1-ServiceLane)+Loading;

        // One entry per metre makes sampling independent of route length. A negative
        // distance represents the continuation outside the gate.
        static Vector3 SampleRoad(List<Vector2Int> path,float distance)
        {
            if(distance<0)return RoadPoint(path[0])+Yard(0,distance,0);
            if(distance>=path.Count-1)return RoadPoint(path[path.Count-1]);
            int n=Mathf.FloorToInt(distance);
            return Vector3.Lerp(RoadPoint(path[n]),RoadPoint(path[n+1]),distance-n);
        }

        void Drive(int team,List<Vector2Int> route,float travel,float time)
        {
            float stop=route.Count-1-ServiceLane;
            float d=travel-EntryLength;
            bool returning=d>stop+Loading;
            float at=returning?2*stop+Loading-d:Mathf.Min(d,stop);
            var tangent=SampleRoad(route,at+.4f)-SampleRoad(route,at-.4f);
            // U-turn in the loading bay. Ease both steering and lateral displacement.
            float turn=Mathf.SmoothStep(0,1,(d-stop-1)/(Loading-2));
            var rotation=Quaternion.LookRotation(tangent)*Quaternion.Euler(0,-180*turn,0);
            var p=SampleRoad(route,at)+rotation*Vector3.right*ServiceLane+Vector3.up*.035f;
            Disc(p,1.28f,shadow);
            var forward=rotation*Vector3.forward;
            for(int side=-1;side<=1;side+=2)
            {
                var beam=p+forward*.85f+rotation*Vector3.right*(side*.32f);
                Disc(beam+forward*.4f,.58f,new Color32(255,215,136,77));
                Disc(beam+Vector3.up*.27f,.16f,new Color32(255,239,194,230));
            }
            batches[team*14+6].Add(p,rotation,Vector3.one*.42f,
                new Vector4(0,0,time,(d>=stop&&!returning)?.22f:0));
        }

        static Vector3 Arrival(CityRoads roads,int index,Vector3 bay,float travel)
        {
            var path=roads.Path(8);
            if(path.Count==0)return bay;
            // A lorry arriving along the parking lane should pull in at its own
            // berth instead of driving to the centre and reversing along the lane.
            int last=path.Count-1;
            int slot=-16+3*index;
            while(last>0&&path[last-1].y==-14&&
                  Mathf.Abs(path[last-1].x-slot)<Mathf.Abs(path[last].x-slot))last--;
            travel-=12;
            if(travel<=last)return SampleRoad(path,travel)+Vector3.up*.04f;
            var from=RoadPoint(path[last])+Vector3.up*.04f;
            var forward=Yard(0,1,0);
            var corner=bay-forward*Vector3.Dot(bay-from,forward);
            float lane=Vector3.Distance(from,corner);
            travel-=last;
            return travel<lane?Vector3.MoveTowards(from,corner,travel):
                Vector3.MoveTowards(corner,bay,travel-lane);
        }

        static Vector3 Patrol(CityRoads roads,float travel)
        {
            var path=roads.Path(0);
            if(path.Count==0)return Vector3.zero;
            float at=path.Count>1?Mathf.PingPong(travel,path.Count-1):0;
            return SampleRoad(path,at)+Vector3.up*.04f;
        }
    }
}
