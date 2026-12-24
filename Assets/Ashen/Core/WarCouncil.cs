using System;

namespace Ashen
{
    public enum EnemyMove { Waiting, Industry, Fortify, Attack, Reserves, Defeated }

    public sealed partial class CampaignState
    {
        // The capital pays for a single strategic action per turn. Masks have
        // the same stable bit numbering as held, including in old saves.
        public const int MaxReserve=150, InvasionCost=55, FactoryCost=30, FortCost=40;
        public const int FactoryIncome=5, FortSupply=45, IsolationPenalty=35;
        public int enemyReserve,enemyWorks,enemyForts,enemyFocus;
        public EnemyMove enemyMove;
        static readonly int[] Production={0,7,5,6,6,8,5,6,5,8,12};
        public static readonly string[] Advantages={
            "Сплав из других регионов поступает в казну",
            "Добытчики в бою движутся на 10% быстрее",
            "+6 феррита за каждую доставку в бою",
            "Риск налёта на этом пути ниже на 10 п. п.",
            "Полевые исследования быстрее на 15%",
            "Выпуск техники быстрее на 10%",
            "+20% прочности штаба при обороне региона",
            "У врага на старте на 20 феррита меньше",
            "Два бойца элиты на 45-й секунде операции",
            "Техника наносит на 10% больше урона",
            "Прекращает вторжения и развитие противника"
        };
        static int Flood(int start,int available)
        {
            int reached=(1<<start)&available;
            int todo=reached;
            while(todo!=0)
                for(int i=0;i<Map.Length;i++)
                {
                    int bit=1<<i;
                    if((todo&bit)==0)continue;
                    todo^=bit;
                    foreach(int neighbor in Map[i].Links)
                    {
                        int next=1<<neighbor;
                        if((next&available)!=0 && (reached&next)==0){todo|=next;reached|=next;}
                    }
                }
            return reached;
        }
        static int SizeOf(int mask)
        {
            int count=0;
            for(;mask!=0;mask&=mask-1)count++;
            return count;
        }
        public int EnemyNetwork=>Flood(Capital,~held);
        public bool HasFort(int id)=>(enemyForts&(1<<id))!=0;
        public bool HasWorks(int id)=>(enemyWorks&(1<<id))!=0;
        public int EnemyIncomeAt(int id)=>(uint)id<Map.Length&&(EnemyNetwork&(1<<id))!=0?
            Production[id]+(HasWorks(id)?FactoryIncome:0):0;
        int IncomeFrom(int network)
        {
            int output=0;
            for(int i=1;i<Map.Length;i++)if((network&(1<<i))!=0)
                output+=Production[i]+(HasWorks(i)?FactoryIncome:0);
            return output;
        }
        public int EnemyIncome=>IncomeFrom(EnemyNetwork);
        public int CutOffBy(int id)
        {
            int without=EnemyNetwork&~(1<<id);
            return without & ~Flood(Capital,without);
        }
        public int RevenueLostBy(int id)=>EnemyIncome-IncomeFrom(Flood(Capital,~(held|(1<<id))));
        public int DefenseArmor(int id)=>15*(upgrades[1]+LocalBonus(Staging(id),0))+ArmorSpent(id)+(threat==id&&Owns(6)?20:0);
        // The enemy mobilizes after two distinct conquests. Equipment, research
        // and losing or retaking a province never change this deployment.
        public bool Reinforced(int id)
        {
            int conquered=claimed&~1;
            return (conquered&(conquered-1))!=0 && CanAttack(id);
        }
        public int EnemyOpening(int id)
        {
            int pressure=Map[id].Pressure-(Owns(7)?20:0);
            if(id==threat)return pressure+180+(HasFort(origin)?FortSupply:0);
            if((EnemyNetwork&(1<<id))==0)return pressure-IsolationPenalty;
            return pressure+(HasFort(id)?FortSupply:0);
        }
        public int EnemyPlan(int id)
        {
            if(id==threat)return 0;
            if((EnemyNetwork&(1<<id))==0)return 1;
            return HasFort(id)?2:Map[id].Tactic;
        }
        public int RouteCount(int id)
        {
            int count=0;
            foreach(var c in lines)if(!c.Blocked(this)&&Array.IndexOf(c.path,id)>=0)count++;
            return count;
        }
        public int Retained(int id)=>garrison[id]==0?0:garrison[id]>255?2:1;
        int ValueOf(int id,int linked)
        {
            int cut=SizeOf(linked&~(1<<id)&~Flood(0,held&~(1<<id)));
            int value=3*Map[id].Pressure/10+Math.Min(20,(ore[id]+parts[id])/10);
            return value+120*RouteCount(id)+Math.Min(45,cut*15)-Retained(id)*9;
        }
        // Select a legal pair of connected staging area and player target.
        // Iterate in stable region order to preserve the choice across a reload.
        int Priority(int network,out int source)
        {
            int target=-1,best=int.MinValue,linked=Flood(0,held);
            source=-1;
            for(int id=1;id<Capital;id++)
            {
                if(!Owns(id))continue;
                int score=ValueOf(id,linked);
                foreach(int neighbor in Map[id].Links)
                {
                    if((network&(1<<neighbor))==0)continue;
                    int total=score+(HasFort(neighbor)?8:0)+Production[neighbor];
                    if(total<=best)continue;
                    target=id;source=neighbor;best=total;
                }
            }
            return target;
        }
        public int ProjectedTarget=>threat>=0?threat:Priority(EnemyNetwork,out _);
        public bool AttacksAllowed=>!Owns(Capital)&&Count>=3&&threat<0&&turn>=peaceUntil;
        public string EnemyReport()
        {
            string place="«"+Map[enemyFocus].Name+"»";
            return enemyMove switch {
                EnemyMove.Industry=>"Цех врага · "+place+"  /  +"+FactoryIncome+" за ход",
                EnemyMove.Fortify=>"Враг укрепил регион "+place,
                EnemyMove.Attack=>"Враг наступает на "+place,
                EnemyMove.Reserves=>"Противник пополняет резерв",
                EnemyMove.Defeated=>"Венец взят. Вторжений больше не будет.",
                _=>"Цель · захватите столицу «Венец»"
            };
        }
        void EnemyTurn()
        {
            // Occupying a factory or a fort dismantles it. Disconnection only
            // suspends its effect, which can return when a link is restored.
            enemyForts&=~held;enemyWorks&=~held;enemyFocus=0;
            int network=EnemyNetwork;
            if(network==0)
            {
                enemyReserve=enemyForts=enemyWorks=0;enemyMove=EnemyMove.Defeated;
                return;
            }
            int income=IncomeFrom(network);
            enemyReserve=Math.Min(MaxReserve,enemyReserve+income);
            enemyMove=EnemyMove.Reserves;
            if(AttacksAllowed)
            {
                int target=Priority(network,out int staging);
                if(target>=0)
                {
                    if(enemyReserve<InvasionCost)return;
                    enemyReserve-=InvasionCost;
                    threat=enemyFocus=target;origin=staging;deadline=turn+1;
                    enemyMove=EnemyMove.Attack;
                    return;
                }
            }
            int works=-1,fort=-1,industryScore=int.MinValue,defenseScore=int.MinValue;
            for(int i=1;i<=Capital;i++)
            {
                if((network&(1<<i))==0)continue;
                int border=0,roads=0;
                foreach(int adjacent in Map[i].Links)
                    if(Owns(adjacent)){border++;roads+=RouteCount(adjacent);}
                int value=Production[i]*3-12*border+(i==Capital?-20:0);
                if(!HasWorks(i)&&value>industryScore){works=i;industryScore=value;}
                if(border==0||HasFort(i))continue;
                int score=15*border+roads*6+SizeOf(CutOffBy(i))*18+Map[i].Pressure/3;
                if(score>defenseScore){fort=i;defenseScore=score;}
            }
            // Preserve next turn's invasion budget when an opportunity is near.
            int free=enemyReserve;
            if(threat<0&&Count>=3&&turn+1>=peaceUntil)free-=Math.Max(0,InvasionCost-income);
            bool invest=works>0&&free>=FactoryCost;
            if(fort>0&&free>=FortCost && (!invest||SizeOf(enemyWorks&network)>0||defenseScore>=55))
            {
                enemyReserve-=FortCost;enemyForts|=1<<fort;
                enemyMove=EnemyMove.Fortify;enemyFocus=fort;
            }
            else if(invest)
            {
                enemyReserve-=FactoryCost;enemyWorks|=1<<works;
                enemyMove=EnemyMove.Industry;enemyFocus=works;
            }
        }
        void CheckEnemy()
        {
            int assets=enemyForts|enemyWorks;
            if((uint)enemyReserve>MaxReserve || (uint)enemyFocus>=Map.Length ||
               (uint)enemyMove>(uint)EnemyMove.Defeated || (assets&held)!=0||
               (uint)assets>=(1u<<Map.Length))
                throw new InvalidOperationException("Повреждена запись о силах противника.");
        }
    }
}
