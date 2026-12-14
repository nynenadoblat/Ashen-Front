using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using System.Collections.Generic;

namespace Ashen
{
    public struct Soldier
    {
        public float2 pos, prev, aim;
        public float hp, maxHp, radius, speed, power, range, delay, reload, pace;
        public int side, kind, shot, id;
    }

    internal struct Structure
    {
        public float2 point;
        public float radius;
    }

    // One integration field per destination and clearance. Multi-source values keep the front broad.
    public static class Routes
    {
        public const int W=29, H=101, Area=W*H;
        public static readonly float3[] Rocks = {new float3(-7,-16,2.3f),new float3(8,-10,1.9f),new float3(7,16,2.3f),new float3(-8,10,1.9f)};
        public static int Cell(float2 p) => math.clamp((int)math.round(p.x)+14,0,28)+W*math.clamp((int)math.round(p.y)+50,0,100);
        public static void Fill(NativeArray<float2> field,int side,int large)
        {
            int offset=(side*2+large)*Area;
            var d=new int[Area];
            int forward=side==0?1:-1;
            var q=new Queue<int>();
            for(int i=0;i<Area;i++)
            {
                float2 p=new float2(i%W-14,i/W-50);
                bool blocked=math.abs(p.x)>12.9f;
                foreach(var rock in Rocks)
                    blocked |= math.distance(rock.xy,p)<rock.z+(large==1?1.55f:.67f);
                if (blocked) d[i]=-1;
                else if (p.y==forward*37 && math.abs(p.x)<=7) {d[i]=1;q.Enqueue(i);}
            }
            int[] delta={1,-1,W,-W};
            while(q.Count>0)
            {
                int i=q.Dequeue();
                foreach(var n in delta)
                {
                    int next=i+n;
                    if(next<0 || next>=Area || d[next]!=0) continue;
                    d[next]=d[i]+1; q.Enqueue(next);
                }
            }
            for(int i=0;i<Area;i++)
            {
                float2 v=new float2(0,forward);
                int x=i%W-14;
                if (d[i]>0)
                {
                    int best=d[i]; float score=-10;
                    for(int a=-1;a<=1;a++) for(int b=-1;b<=1;b++)
                    {
                        int j=i+a+b*W;
                        if(j<0 || j>=Area || d[j]<1 || d[j]>=d[i]) continue;
                        float desire=b*forward-.32f*math.abs(a)-.01f*math.abs(x+a);
                        if(d[j]<best || (d[j]==best && desire>score))
                        {
                            best=d[j]; score=desire; v=new float2(a,b);
                        }
                    }
                    if (math.abs(x)<=7 && v.y!=0 && v.x!=0 && i+forward*W>=0 && i+forward*W<Area && d[i+forward*W]==d[i]-1)
                        v=new float2(0,forward);
                }
                field[i+offset]=math.normalizesafe(v);
            }
        }
    }

    [BurstCompile]
    internal struct Partition : IJob
    {
        [ReadOnly] public NativeArray<Soldier> source;
        public NativeArray<int> first,next;
        public const int Width=12, Rows=36;
        public static int2 Bucket(float2 p) => math.clamp((int2)math.floor(p/3)+new int2(6,18), int2.zero,new int2(Width-1,Rows-1));
        public void Execute()
        {
            for(int j=0;j<first.Length;j++) first[j]=-1;
            for(int i=0;i<source.Length;i++)
            {
                var b=source[i]; if(b.hp<=0)continue;
                int2 cell=Bucket(b.pos);
                int k=cell.x+cell.y*Width;
                next[i]=first[k];first[k]=i;
            }
        }
    }

    [BurstCompile]
    internal struct MoveLine : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Soldier> source;
        [ReadOnly] public NativeArray<int> first,next;
        [ReadOnly] public NativeArray<float2> directions;
        [ReadOnly] public NativeArray<float3> obstacles;
        [ReadOnly] public NativeArray<Structure> structures;
        [WriteOnly] public NativeArray<Soldier> output;
        public float dt;
        public int escort;
        public void Execute(int i)
        {
            var s=source[i];
            if(s.hp<=0){output[i]=s;return;}
            s.shot=-1;s.reload=math.max(0,s.reload-dt);
            float2 repel=0;
            float nearest=math.max(8,s.range+2.2f);
            nearest*=nearest;
            int target=-1;
            int2 mid=Partition.Bucket(s.pos);
            int span=math.max(3,(int)math.ceil((s.range+2.2f)/3));
            for(int y=math.max(0,mid.y-span);y<=math.min(Partition.Rows-1,mid.y+span);y++)
            for(int x=math.max(0,mid.x-span);x<=math.min(Partition.Width-1,mid.x+span);x++)
            for(int j=first[x+y*Partition.Width];j!=-1;j=next[j])
            {
                if(i==j)continue;
                var other=source[j];
                var delta=s.pos-other.pos;
                float sq=math.lengthsq(delta);
                float sep=s.radius+other.radius+.13f;
                if(sq<sep*sep)
                {
                    float r=math.sqrt(sq);
                    var away=r>.0001f?delta/r:new float2(j>i?1:-1,0);
                    repel+=away*(sep-r)*(other.radius/sep);
                }
                if(s.side!=other.side && sq<nearest)
                {
                    target=j;nearest=sq;
                }
            }
            int sign=s.side==0?1:-1;
            float2 nav=directions[Routes.Cell(s.pos)+(s.side*2+(s.radius>.7f?1:0))*Routes.Area];
            float2 goal=new float2(0,sign*38);
            float reach=s.range;
            if(escort!=0)
            {
                // Stay close to the stranded vehicle. The ordinary flow field leads to a distant HQ.
                goal=structures[0].point+new float2(s.side==0?(s.id%5-2)*1.35f:0,s.side==0?4.8f:0);
                nav=math.distancesq(goal,s.pos)>.55f?math.normalizesafe(goal-s.pos):float2.zero;
                if(target<0 && s.side!=0)
                {
                    target=source.Length;
                    reach+=structures[0].radius;
                }
            }
            if(target>=0 && target<source.Length)
            {
                var t=source[target];goal=t.pos;reach+=t.radius;
            }
            else if (escort==0 && s.pos.y*sign>17)
            {
                float best=10000;
                int from=(1-s.side)*9;
                for(int n=from;n<from+9;n++)
                {
                    var building=structures[n];if(building.radius==0) continue;
                    float dist=math.distance(s.pos,building.point)-building.radius;
                    if(dist>=best)continue;
                    best=dist;goal=building.point;target=source.Length+n;
                    reach=s.range+building.radius;
                }
            }
            float2 aim=goal-s.pos;
            bool canHit=target>=0 && math.lengthsq(aim)<=reach*reach;
            if (target>=0)
            {
                s.aim=math.normalizesafe(aim,nav);
                if(canHit && s.reload<=0){ s.shot=target;s.reload=s.delay; }
                if(escort!=0 || !canHit && math.dot(s.aim,nav)>.3f || s.pos.y*sign>20 || math.lengthsq(aim)<10)nav=s.aim;
            }
            else s.aim=nav;
            float2 move=canHit?float2.zero:nav*s.speed;
            float push=math.length(repel);
            move+=repel*(16/math.max(1,push*2));
            s.prev=s.pos;
            s.pos+=move*dt;
            if(escort!=0)
            {
                var offset=s.pos-structures[0].point;
                float2 extent=new float2(1.45f,2.6f)+s.radius;
                float2 penetration=extent-math.abs(offset);
                if(math.all(penetration>0))
                {
                    if(penetration.x<penetration.y)s.pos.x+=(offset.x<0?-1:1)*penetration.x;
                    else s.pos.y+=(offset.y<0?-1:1)*penetration.y;
                }
            }
            for(int n=0;n<obstacles.Length;n++)
            {
                var rock=obstacles[n];
                var delta=s.pos-rock.xy;
                float gap=rock.z+s.radius;
                if(math.lengthsq(delta)<gap*gap)
                {
                    var normal=math.normalizesafe(delta,new float2(1,0));
                    float2 tangent=new float2(normal.y,-normal.x);
                    s.pos=rock.xy+normal*gap+tangent*(math.dot(nav,tangent)>0?1:-1)*dt*s.speed*.7f;
                }
            }
            s.pos=math.clamp(s.pos,new float2(-13,-48),new float2(13,48));
            s.pace=math.length(s.pos-s.prev)/dt;
            output[i]=s;
        }
    }
}
