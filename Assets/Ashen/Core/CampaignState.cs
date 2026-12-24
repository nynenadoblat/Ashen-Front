using System;
using UnityEngine;

namespace Ashen
{
    // IDs, rather than names or positions, are persisted. Both factions play the same geography.
    public sealed class Region
    {
        public readonly string Name, Terrain;
        public readonly Vector2 Point;
        public readonly int Biome, Tactic, Reward, Pressure, Seed;
        public readonly int[] Links;
        public Region(string name,string terrain,float x,float y,int climate,int plan,int bounty,int pressure,int seed,params int[] links)
        {
            Name=name; Terrain=terrain; Point=new Vector2(x,y); Biome=climate;
            Tactic=plan;Reward=bounty;Pressure=pressure;Seed=seed;Links=links;
        }
        public bool Borders(int index)=>Array.IndexOf(Links,index)>=0;
    }

    [Serializable]
    public sealed partial class CampaignState
    {
        public const int Capital=10, DefenseSeconds=105;
        public static readonly Region[] Map={
            new Region("Причал","Главная база",.50f,.095f,0,0,0,0,0,1,2),
            new Region("Разлом","Литейный комбинат",.235f,.218f,0,1,65,0,13,0,3,4),
            new Region("Полюс","Ледяная шахта",.77f,.23f,1,2,65,0,27,0,3,5),
            new Region("Перевал","Транзитная станция",.5f,.345f,2,0,75,20,51,1,2,4,5,6),
            new Region("Факел","Серные высоты",.17f,.45f,2,1,80,40,64,1,3,6),
            new Region("Шлак","Плавильные печи",.82f,.46f,3,0,80,40,79,2,3,7),
            new Region("Рубеж","Заброшенный форт",.38f,.583f,0,2,95,65,91,3,4,7,8),
            new Region("Иней","Полярный порт",.67f,.63f,1,1,95,65,113,5,6,9),
            new Region("Каскад","Ледяные террасы",.205f,.755f,1,0,110,95,125,6,10),
            new Region("Горн","Вулканическое плато",.78f,.79f,3,2,110,95,146,7,10),
            new Region("Венец","Вражеская столица",.49f,.91f,3,0,180,135,170,8,9)
        };
        public int team,turn=1,alloy,held=1,claimed=1,threat=-1,origin=-1,deadline,peaceUntil=3;
        public int[] upgrades=new int[4],garrison=new int[11];
        public CampaignState(int team){this.team=team;}
        public static CampaignState NewCampaign(int team)
        {
            var state=new CampaignState(team){alloy=60,locations=StartingLayout()};
            state.ore[0]=60;
            return state;
        }
        public bool Owns(int id)=>id>=0 && id<Map.Length && (held&(1<<id))!=0;
        public int Count
        {
            get {int total=0;for(int n=held;n!=0;n&=n-1)total++;return total;}
        }
        public int Rank=>currentBase?.Rank??HomeRank;
        int HomeRank=>1+upgrades[0]+upgrades[1]+upgrades[2]+upgrades[3]+labRank+drills+orbital+storage;
        public int MaxLevel(int i)=>3;
        public int Cost(int i)
        {
            int level=currentBase==null?upgrades[i]:LocalBonus(BaseRegion,Array.IndexOf(OldIndex,i));
            return 55+40*level-(i==2 && level==0?LandCredit(4):0);
        }
        public bool Improve(int i)
        {
            int id=Array.IndexOf(OldIndex,i);
            return i>=0 && id>=0 && Build(id);
        }
        public bool CanAttack(int id)
        {
            if(id<1||id>=Map.Length||Owns(id))return false;
            foreach(int near in Map[id].Links)if(Owns(near))return true;
            return false;
        }
        public bool CanPlay(int id)=>PendingTruck<0&&((id>0&&id==threat)||CanAttack(id));
        public int Reward(int id)=>(id==threat?45:(claimed&(1<<id))==0?Map[id].Reward:30)+10*(orbital+(CanAttack(id)||Owns(id)?LocalBonus(Staging(id),6):0));
        public int KeyRegion
        {
            get
            {
                if(threat>=0)return threat;
                for(int i=Capital;i>0;i--)if(CanAttack(i))return i;
                return 0;
            }
        }

        public bool IsPath(int[] path,bool owned)
        {
            if(path==null||path.Length<2||path.Length>Map.Length)return false;
            int visited=0;
            for(int i=0;i<path.Length;i++)
            {
                int id=path[i];
                if(id<0||id>=Map.Length||(visited&(1<<id))!=0 || (owned&&!Owns(id)))return false;
                if(i>0&&!Map[id].Borders(path[i-1]))return false;
                visited|=1<<id;
            }
            return true;
        }
        public void Validate()
        {
            if(team<0||team>1||turn<1||turn>10000000||alloy<0||alloy>10000000||
                held<1||!Owns(0)||(held&~claimed)!=0||claimed<1||claimed>=(1<<Map.Length)||
                upgrades==null||upgrades.Length!=4||garrison==null||garrison.Length!=Map.Length||
                peaceUntil<1||peaceUntil>turn+4)
                throw new InvalidOperationException("Не удалось проверить состояние кампании.");
            if(threat!=-1 ? threat<1||!Owns(threat)||!CanAttack(origin)||!Map[threat].Borders(origin)||deadline<turn||deadline>turn+1
                : origin!=-1 || deadline!=0)
                throw new InvalidOperationException("Повреждены данные о вторжении.");
            for(int i=0;i<4;i++)if(upgrades[i]<0||upgrades[i]>MaxLevel(i))throw new InvalidOperationException("Неверный уровень штаба.");
            for(int i=0;i<garrison.Length;i++)
            {
                int n=garrison[i];
                if(n<0||n>65535 || (n!=0&&(!Owns(i)||(n&255)==0)) || (n>=256 && (n>>12)==((n>>4)&15)))throw new InvalidOperationException("Ошибка гарнизона.");
                for(int k=0;k<2;k++,n>>=8)
                {
                    int b=n&255;
                    if(b!=0&&((b>>4)<1||(b>>4)>8||(b&15)<1||(b&15)>6))
                        throw new InvalidOperationException("Неверный тип здания в гарнизоне.");
                }
            }
            CheckCity();
            CheckLogistics();
            CheckEnemy();
        }

        // One byte per retained structure: high nibble = site, low nibble = blueprint.
        static int Keep(Faction f)=>PackedGarrison(f,GarrisonCandidates(f));
        void EndThreat()
        {
            origin=threat=-1;deadline=0;peaceUntil=turn+3;
        }
        public int Finish(int id,bool won,Faction player,bool withdrawal,out string news)
        {
            if(!CanPlay(id))throw new InvalidOperationException("Операция недоступна.");
            int payment=won?Reward(id):0;
            news="";
            int staging=Staging(id);
            ore[staging]-=OreSpent(id);
            parts[staging]-=Math.Min(parts[staging],35);
            if(won)
            {
                if(!CaravansUnlocked)news="Регион захвачен. Открыты караваны.";
                held|=1<<id;claimed|=1<<id;
                if(id!=threat)garrison[id]=Keep(player);
            }
            return CompleteTurn(id,won,withdrawal,payment,ref news);
        }

        // A supply turn shares deadlines, production, freight and the enemy action
        // with a battle, without consuming staging stock or paying victory rewards.
        int CompleteTurn(int id,bool won,bool withdrawal,int payment,ref string news)
        {
            if(threat!=-1)
            {
                if(won && (id==threat || id==origin || id==Capital || (EnemyNetwork&(1<<origin))==0))
                {
                    news=id==threat?"Гарнизон удержал рубеж.":id==origin||id==Capital?"Вторжение сорвано.":"Снабжение прервано. Вторжение сорвано.";
                    EndThreat();
                }
                else if(id==threat || deadline==turn)
                {
                    if(BaseRegion==threat)currentBase=null;
                    held&=~(1<<threat);garrison[threat]=ore[threat]=parts[threat]=0;
                    news="Потерян регион «"+Map[threat].Name+"».";
                    EndThreat();
                }
            }
            // Retreat uses a turn but never pays for a shipment.
            if(!withdrawal)payment+=Trade();
            else foreach(var line in lines){line.raids=line.delivered=line.lost=0;line.ClearTrace();}
            alloy+=payment;turn++;
            EnemyTurn();
            if(threat>0 && news.Length==0)news="Под угрозой «"+Map[threat].Name+"» · "+(deadline-turn+1)+" х.";
            return payment;
        }
    }
}
