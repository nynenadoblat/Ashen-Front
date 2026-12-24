using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    // A metre grid in local yard coordinates. All buffers and returned lists are reused
    // so a placement preview can replan whenever the cursor crosses a cell boundary.
    public sealed class CityRoads
    {
        const int Parking=8,Stride=57,Rows=75,Size=Stride*Rows;
        static readonly int[] Steps={Stride,-1,1,-Stride};
        readonly bool[] open=new bool[Size];
        readonly int[] parent=new int[Size],network=new int[Size],children=new int[Size];
        readonly int[] queue=new int[Size],distance=new int[Size],via=new int[Size],turns=new int[Size];
        readonly int[] doors=new int[Parking+1];
        readonly List<Vector2Int>[] paths=new List<Vector2Int>[Parking+1];
        int count,gate;
        Vector2Int origin;

        public List<Vector2Int> Nodes {get;}=new List<Vector2Int>(96);
        public List<Vector2Int> Parents {get;}=new List<Vector2Int>(96);
        public List<Vector2Int> Path(int id)=>paths[id];

        public CityRoads()
        {
            for(int i=0;i<paths.Length;i++)paths[i]=new List<Vector2Int>(160);
        }

        int Index(int x,int y)=>x-origin.x+(y-origin.y)*Stride;
        Vector2Int Point(int cell)=>new Vector2Int(cell%Stride+origin.x,cell/Stride+origin.y);

        public bool Plan(RectInt bounds,Vector2Int[] centers,int mask)
        {
            Nodes.Clear();Parents.Clear();
            foreach(var path in paths)path.Clear();
            if((mask&~255)!=0||centers==null||centers.Length<Parking||
                bounds.width>=Stride||bounds.height>=Rows||bounds.xMin> -18||bounds.xMax<4||
                bounds.yMin> -16||bounds.yMax<3)return false;

            origin=bounds.min;
            Array.Clear(open,0,Size);
            Array.Clear(parent,0,Size);
            Array.Clear(children,0,Size);
            count=0;
            // Two cells of clearance from the walls also form a blocked sentinel ring.
            for(int y=bounds.yMin+2;y<=bounds.yMax-2;y++)
            for(int x=bounds.xMin+2;x<=bounds.xMax-2;x++)
                open[Index(x,y)]=!(x>=-18&&x<=-8&&y>=-13&&y<=-7)
                                &&!(x>=4&&x<=10&&y>=-7&&y<=1);

            for(int id=0;id<Parking;id++)
            {
                if((mask&(1<<id))==0)continue;
                var p=centers[id];
                if(p.x<bounds.xMin+4||p.x>bounds.xMax-4||p.y<bounds.yMin+4||p.y>bounds.yMax-4)return false;
                for(int y=p.y-4;y<=p.y+4;y++)
                for(int x=p.x-4;x<=p.x+4;x++)open[Index(x,y)]=false;
            }

            gate=Index(2,bounds.yMin+2);
            int bay=Index(-13,-14);
            if(!open[gate])return false;
            for(int x=-3;x<=3;x++)if(!open[bay+x])return false;
            Link(gate,gate);
            Search();
            if(distance[bay]<0)return false;
            doors[Parking]=bay;
            Join(bay);
            // Keep a continuous lane behind the three trucks even when the approach
            // already follows part of the lane from one side.
            for(int i=1;i<=3;i++)
            {
                if(parent[bay+i]==0)Link(bay+i,bay+i-1);
                if(parent[bay-i]==0)Link(bay-i,bay-i+1);
            }

            int remaining=mask;
            while(remaining!=0)
            {
                Search();
                int best=int.MaxValue,chosen=-1,door=0;
                for(int id=0;id<Parking;id++)
                {
                    if((remaining&(1<<id))==0)continue;
                    var p=centers[id];
                    foreach(int normal in Steps)
                    for(int offset=-2;offset<=2;offset++)
                    {
                        // Stay off the corners. Prefer the middle of a facade, with
                        // the last leg perpendicular when space permits it.
                        int tangent=Math.Abs(normal)==1?Stride:1;
                        int cell=Index(p.x,p.y)+5*normal+offset*tangent;
                        if((uint)cell>=Size||distance[cell]<0)continue;
                        int score=distance[cell]*4+turns[cell]*3+Math.Abs(offset)*5;
                        if(via[cell]!=cell+normal)score+=5;
                        if(score>=best)continue;
                        best=score;chosen=id;door=cell;
                    }
                }
                if(chosen<0)return false;
                doors[chosen]=door;
                Join(door);
                remaining&=~(1<<chosen);
            }

            // Publish only complete plans. Vehicles need unit steps, rendering needs
            // unique straight segments split at bends and intersections.
            for(int i=0;i<=Parking;i++)
            {
                if(i!=Parking&&(mask&(1<<i))==0)continue;
                for(int n=doors[i];;n=parent[n])
                {
                    paths[i].Add(Point(n));
                    if(n==gate)break;
                }
                paths[i].Reverse();
            }
            for(int i=1;i<count;i++)
            {
                int n=network[i];
                if(Straight(n))continue;
                int p=parent[n];
                while(p!=gate&&Straight(p))p=parent[p];
                Nodes.Add(Point(n));Parents.Add(Point(p));
            }
            return true;
        }

        bool Straight(int n)
        {
            int child=n+(n-parent[n]);
            return children[n]==1&&parent[child]==n;
        }
        void Link(int n,int p)
        {
            network[count++]=n;
            parent[n]=p;
            if(p!=n)children[p]++;
        }
        void Join(int n)
        {
            while(parent[n]==0){Link(n,via[n]);n=via[n];}
        }

        // Search simultaneously from the entire existing tree. Distances measure new
        // road only. Equal-length alternatives with fewer bends win before expansion.
        void Search()
        {
            Array.Fill(distance,-1);
            int tail=0;
            for(int i=0;i<count;i++)
            {
                int n=network[i];
                queue[tail++]=n;
                distance[n]=turns[n]=0;
                via[n]=parent[n];
            }
            for(int head=0;head<tail;head++)
            {
                int n=queue[head];
                foreach(int step in Steps)
                {
                    int next=n+step;
                    if(!open[next])continue;
                    int length=distance[n]+1;
                    int bends=turns[n]+(n==gate||n-via[n]==step?0:1);
                    if(distance[next]<0)queue[tail++]=next;
                    else if(distance[next]<length||turns[next]<=bends)continue;
                    distance[next]=length;turns[next]=bends;via[next]=n;
                }
            }
        }
    }
}
