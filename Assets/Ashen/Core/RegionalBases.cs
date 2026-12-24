using System;
using UnityEngine;

namespace Ashen
{
    public sealed partial class CampaignState
    {
        // Keep the original home fields intact so v1 saves need no conversion.
        // Only founded regional bases have a record. Losing a region suspends it.
        [Serializable]
        sealed class RegionalBase
        {
            public int region;
            public int[] levels={1,1,0,1,0,0,0,0};
            public Vector2Int[] positions=StartingLayout();
            public int[] extensions=new int[4];
            public int Rank
            {
                get { int total=-2;foreach(int level in levels)total+=level;return total; }
            }
        }
        [SerializeField] RegionalBase[] bases=Array.Empty<RegionalBase>();
        [NonSerialized] RegionalBase currentBase;
        public int BaseRegion=>currentBase?.region??0;
        public int BaseAlloy=>currentBase==null?alloy:parts[BaseRegion];
        RegionalBase BaseAt(int id)
        {
            if(id>0 && bases!=null)
                foreach(var b in bases)if(b.region==id)return b;
            return null;
        }
        public bool HasBase(int id)=>Owns(id) && (id==0||BaseAt(id)!=null);
        public int BaseRank(int id)=>!Owns(id)?0:id==0?HomeRank:BaseAt(id)?.Rank??0;
        public bool FoundBase(int id)
        {
            if(!Owns(id)||HasBase(id)||PendingTruck>=0)return false;
            int n=bases?.Length??0;
            Array.Resize(ref bases,n+1);
            bases[n]=new RegionalBase{region=id};
            return true;
        }
        public bool SelectBase(int id)
        {
            if(!HasBase(id))return false;
            currentBase=BaseAt(id);
            return true;
        }

        bool SpendOnBase(int price)
        {
            if(!Owns(BaseRegion)||PendingTruck>=0||price<0||price>BaseAlloy)return false;
            if(currentBase==null)alloy-=price;
            else parts[BaseRegion]-=price;
            return true;
        }
        // Only the staging region contributes additional combat bonuses.
        public int LocalBonus(int region,int facility)
        {
            var b=BaseAt(region);
            if(b==null||!Owns(region))return 0;
            return b.levels[facility]-(facility==0||facility==1||facility==3?1:0);
        }
        public int CapacityAt(int region)=>Capacity+50*LocalBonus(region,7);

        internal bool ResearchFacility(Discovery node,bool includeLost=false)
        {
            if(HomeLevel(node.Facility)>=node.Level)return true;
            if(bases!=null)
                foreach(var b in bases)
                    if((includeLost||Owns(b.region))&&b.levels[node.Facility]>=node.Level)return true;
            return false;
        }
        void CheckBases()
        {
            if(bases==null)return;
            int seen=1;
            foreach(var b in bases)
            {
                if(b==null||b.region<=0||b.region>=Map.Length||(seen&(1<<b.region))!=0||
                   (claimed&(1<<b.region))==0||b.levels==null||b.levels.Length!=Facilities.Length||
                   b.extensions==null||b.extensions.Length!=4||b.positions==null||b.positions.Length!=Facilities.Length)
                    throw new InvalidOperationException("Повреждены данные региональной базы.");
                seen|=1<<b.region;
                for(int i=0;i<Facilities.Length;i++)
                {
                    int minimum=i==0||i==1||i==3?1:0;
                    if(b.levels[i]<minimum||b.levels[i]>FacilityMax(i))
                        throw new InvalidOperationException("Неверный уровень здания в регионе.");
                }
                CheckLayout(b);
            }
        }
    }
}
