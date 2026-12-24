using System;
using UnityEngine;

namespace Ashen
{
    public sealed partial class CampaignState
    {
        // Older saves only stored tiers. These positions approximate the old yard
        // on the metre grid and do not reserve ground for buildings still unbuilt.
        static readonly Vector2Int[] OriginalSites = {
            new(-2,3), new(-13,7), new(11,-13), new(11,7),
            new(14,-3), new(-3,-11), new(1,14), new(-14,-2)
        };
        // Give new commanders a central parade avenue. A loaded campaign keeps
        // its saved positions, including the previous implicit layout above.
        static Vector2Int[] StartingLayout()=>new Vector2Int[] {
            new(-5,6), new(5,14), new(11,-14), new(8,5),
            new(14,-4), new(-3,-10), new(-14,13), new(-14,-3)
        };
        [SerializeField] Vector2Int[] locations;
        [SerializeField] int north, east, south, west;
        public const int LandPrice=15, LandStep=9;
        RectInt BoundsOf(RegionalBase b)
        {
            int n=b?.extensions[0]??north,e=b?.extensions[1]??east;
            int s=b?.extensions[2]??south,w=b?.extensions[3]??west;
            return new RectInt(-19-w*LandStep,-19-s*LandStep,38+(e+w)*LandStep,38+(n+s)*LandStep);
        }
        public RectInt CityBounds=>BoundsOf(currentBase);
        public int BuiltMask
        {
            get
            {
                int mask=0;
                for(int i=0;i<Facilities.Length;i++)if(FacilityLevel(i)>0)mask|=1<<i;
                return mask;
            }
        }
        Vector2Int[] Positions(RegionalBase b)=>b?.positions??(locations!=null && locations.Length>0?locations:OriginalSites);
        public Vector2Int CityPosition(int id)=>Positions(currentBase)[id];
        public bool HasLand(int direction) => direction switch {
            0=>CityBounds.yMax<37, 1=>CityBounds.xMax<28, 2=>CityBounds.yMin>-37, 3=>CityBounds.xMin>-28, _=>false
        };
        public RectInt ExpandedBounds(int direction)
        {
            var bounds=CityBounds;
            if(!HasLand(direction))return bounds;
            switch(direction)
            {
                case 0: bounds.yMax+=LandStep;break;
                case 1: bounds.xMax+=LandStep;break;
                case 2: bounds.yMin-=LandStep;break;
                case 3: bounds.xMin-=LandStep;break;
            }
            return bounds;
        }
        public bool ExpandCity(int direction)
        {
            if(!HasLand(direction)||!SpendOnBase(LandPrice))return false;
            if(currentBase!=null){currentBase.extensions[direction]++;return true;}
            switch(direction)
            {
                case 0:north++;break;
                case 1:east++;break;
                case 2:south++;break;
                case 3:west++;break;
            }
            return true;
        }

        // Keep room for the walls, muster yard, caravan bays and their access
        // lane. Other roads may be replaced as long as all destinations remain reachable.
        static string Obstruction(RectInt bounds,Vector2Int[] positions,int mask,int id)
        {
            var p=positions[id];
            if(p.x<bounds.xMin+5||p.x>bounds.xMax-5||p.y<bounds.yMin+5||p.y>bounds.yMax-5)
                return "За стеной. Расширьте территорию или сдвиньте здание";
            if(p.x<=-5 && p.x>=-21 && p.y<=-4 && p.y>=-18)
                return "Здесь стоянка и подъезд караванов";
            if(p.x>=1 && p.x<=13 && p.y>=-10 && p.y<=4)
                return "Здесь построение отряда";
            if(p.x>=-3 && p.x<=7 && p.y<bounds.yMin+7)
                return "Оставьте свободным въезд в ворота";
            for(int i=0;i<positions.Length;i++)
            {
                if(i==id||(mask&(1<<i))==0)continue;
                var d=p-positions[i];
                if(d.x>-9 && d.x<9 && d.y>-9 && d.y<9)return "Занято зданием «"+Facilities[i]+"»";
            }
            return null;
        }
        // Shared only by synchronous validation and transactions. The view owns
        // separate live and preview networks so inspecting a save never alters traffic.
        [ThreadStatic] static CityRoads checkRoads;
        [ThreadStatic] static Vector2Int[] checkPoints;
        static CityRoads CheckRoads => checkRoads??=new CityRoads();
        internal string PreviewSite(int id,Vector2Int point,CityRoads roads,Vector2Int[] positions)
        {
            for(int i=0;i<positions.Length;i++)positions[i]=CityPosition(i);
            positions[id]=point;
            int mask=BuiltMask|(1<<id);
            var problem=Obstruction(CityBounds,positions,mask,id);
            if(problem!=null)return problem;
            return roads.Plan(CityBounds,positions,mask)?null:"Нет проезда. Оставьте место для дороги";
        }
        string CheckSite(int id,Vector2Int point)=>PreviewSite(id,point,CheckRoads,checkPoints??=new Vector2Int[8]);
        internal Vector2Int SuggestSite(int id)
        {
            var origin=CityPosition(id);
            if(FacilityLevel(id)>0 || CheckSite(id,origin)==null)return origin;
            var bounds=CityBounds;
            for(int r=0;r<=37;r++)
            for(int z=Math.Max(-r,bounds.yMin+5);z<=Math.Min(r,bounds.yMax-5);z++)
            for(int x=Math.Max(-r,bounds.xMin+5);x<=Math.Min(r,bounds.xMax-5);x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
                var p=new Vector2Int(x,z);
                if(CheckSite(id,p)==null)return p;
            }
            return origin;
        }
        public bool PlaceBuilding(int id,Vector2Int point)
        {
            if((uint)id>=Facilities.Length||PendingTruck>=0)return false;
            bool move=FacilityLevel(id)>0;
            if(move && point==CityPosition(id))return false;
            if(CheckSite(id,point)!=null)return false;
            if(!move&&!BuyFacility(id))return false;
            if(currentBase==null&&(locations==null||locations.Length==0))locations=(Vector2Int[])OriginalSites.Clone();
            Positions(currentBase)[id]=point;
            return true;
        }

        void CheckLayout(RegionalBase b)
        {
            if((uint)(b?.extensions[0]??north)>2||(uint)(b?.extensions[2]??south)>2||
               (uint)(b?.extensions[1]??east)>1||(uint)(b?.extensions[3]??west)>1||
               b==null&&locations!=null&&locations.Length!=0&&locations.Length!=8)
                throw new InvalidOperationException("Повреждён план базы.");
            var p=Positions(b);
            var bounds=BoundsOf(b);
            int mask=0;
            for(int i=0;i<Facilities.Length;i++)if((b?.levels[i]??HomeLevel(i))>0)mask|=1<<i;
            for(int i=0;i<p.Length;i++)
            {
                if((mask&(1<<i))==0)continue;
                string problem=Obstruction(bounds,p,mask,i);
                if(problem!=null)throw new InvalidOperationException(problem);
            }
            if(!CheckRoads.Plan(bounds,p,mask))throw new InvalidOperationException("На базе нет проезда.");
        }
    }
}
