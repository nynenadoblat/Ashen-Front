using System;

namespace Ashen
{
    // Numeric ids are part of the save format. Starter buildings cost no levels
    // in pre-city saves. The original four upgrade counters remain authoritative.
    public sealed class Discovery
    {
        public readonly string Name,Effect;
        public readonly int Price,Facility,Level,Region;
        public Discovery(string name,string effect,int price,int facility,int level,int region=-1)
        {
            Name=name;Effect=effect;Price=price;Facility=facility;Level=level;Region=region;
        }
    }

    public sealed partial class CampaignState
    {
        public const int Refining=0, Convoys=1, Excavation=2, Training=3, Reinforcement=4,
            Vanguard=5, Assembly=6, MotorPool=7, Flagship=8;
        public static readonly string[] Facilities={
            "Цитадель","Лаборатория","Комбинат","Казармы","Ангар","Снабжение","Космопорт","Склады"
        };
        public static readonly Discovery[] Tree={
            new Discovery("Очистка","+8 феррита в каждом рейсе добытчика в бою",35,1,1),
            new Discovery("Резерв","До 120 феррита со склада перед боем",55,5,1,2),
            new Discovery("Разработка","Готовый рудник в начале наступления",90,2,1,6),
            new Discovery("Подготовка","+10% базового здоровья всей пехоте",35,3,1),
            new Discovery("Укрепления","+20% прочности полевым зданиям, кроме штаба",55,0,2,3),
            new Discovery("Авангард","Два элитных пехотинца в начале операции",90,3,2,8),
            new Discovery("Сборка","Строительство и улучшение зданий на 20% короче",35,4,1,1),
            new Discovery("Автопарк","Лёгкая машина в начале каждой операции",60,1,2,5),
            new Discovery("Флагман","Уникальная тяжёлая машина на 30-й секунде",110,6,1,9)
        };
        static readonly int[] OldIndex={1,-1,3,-1,2,0,-1,-1};
        public int labRank,drills,orbital,storage,technologies;
        public int Capacity=>DepotLimit+storage*50;
        public int MaxOre=>Learned(Convoys)?120:80;
        public int FacilityLevel(int id)=>currentBase==null?HomeLevel(id):currentBase.levels[id];
        int HomeLevel(int id)=>id switch {
            0=>1+upgrades[1],1=>1+labRank,2=>upgrades[3],3=>1+drills,
            4=>upgrades[2],5=>upgrades[0],6=>orbital,7=>storage,
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        public int FacilityMax(int id)=>id==0?4:3;
        // Credit already paid in campaigns that used fixed districts.
        public int clearedSites;
        const int OuterSites = (1 << 4) | (1 << 6);
        int LandCredit(int id)=>currentBase!=null || (clearedSites & (1<<id))==0 ? 0 : id==4?15:20;
        public int BuildCost(int id)
        {
            int level=FacilityLevel(id);
            if(level>=FacilityMax(id))return 0;
            if(OldIndex[id]>=0)return Cost(OldIndex[id]);
            return id switch {
                1 or 3=>45+35*(level-1),
                6=>70+35*level-(level==0?LandCredit(id):0),
                7=>30+25*level,_=>throw new ArgumentOutOfRangeException(nameof(id))
            };
        }
        public bool Build(int id)
        {
            if((uint)id>=Facilities.Length || PendingTruck>=0)return false;
            return FacilityLevel(id)>0 ? BuyFacility(id) : PlaceBuilding(id,SuggestSite(id));
        }
        bool BuyFacility(int id)
        {
            int cost=BuildCost(id);
            if(cost<=0||!SpendOnBase(cost))return false;
            if(currentBase!=null){currentBase.levels[id]++;return true;}
            switch(id)
            {
                case 1:labRank++;break;
                case 3:drills++;break;
                case 6:orbital++;break;
                case 7:storage++;break;
                default:upgrades[OldIndex[id]]++;break;
            }
            return true;
        }

        public bool Learned(int id)=>(uint)id<Tree.Length && (technologies&(1<<id))!=0;
        public string TechName(int id)=>id==Flagship?FlagshipUnit(team).role:Tree[id].Name;
        public static Profile FlagshipUnit(int faction)=>faction==0?
            new Profile("Аврора",940,86,7.4f,1.8f,2.15f,1.44f):
            new Profile("Громовержец",865,74,6.5f,1.5f,2.5f,1.44f);
        public string ResearchLock(int id)
        {
            if((uint)id>=Tree.Length)return "Неизвестная технология";
            if(Learned(id))return "Изучено";
            if(PendingTruck>=0)return "Завершите оборону каравана";
            if(id%3!=0&&!Learned(id-1))return "Сначала изучите «"+TechName(id-1)+"»";
            var node=Tree[id];
            if(node.Region>=0&&!Owns(node.Region))return "Захватите регион «"+Map[node.Region].Name+"»";
            if(!ResearchFacility(node,false))
                return "Требуется «"+Facilities[node.Facility]+"» ур. "+node.Level;
            if(alloy<node.Price)return "Не хватает сплава · "+(node.Price-alloy);
            return null;
        }
        public bool Research(int id)
        {
            if(ResearchLock(id)!=null)return false;
            alloy-=Tree[id].Price;technologies|=1<<id;
            return true;
        }
        void CheckCity()
        {
            CheckGear();
            CheckLayout(null);
            CheckBases();
            if((clearedSites & ~OuterSites)!=0)throw new InvalidOperationException("Ошибка в данных территории Причала.");
            if((uint)labRank>2||(uint)drills>2||(uint)orbital>3||(uint)storage>3||
               (uint)technologies>=(1u<<Tree.Length))throw new InvalidOperationException("Ошибка в данных главной базы.");
            for(int i=0;i<Tree.Length;i++)if(Learned(i))
            {
                var d=Tree[i];
                if(i%3!=0&&!Learned(i-1) || !ResearchFacility(d,true) ||
                   d.Region>=0 && (claimed & (1<<d.Region))==0)
                    throw new InvalidOperationException("Неверное состояние исследований.");
            }
        }
    }
}
