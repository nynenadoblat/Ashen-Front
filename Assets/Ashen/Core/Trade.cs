using System;

namespace Ashen
{
    public enum RaidOutcome { Auto, Won, Lost }

    [Serializable]
    public sealed class Freight
    {
        public static readonly string[] Titles={"Гончая","Тягач","Бастион"};
        public static readonly string[] Traits={"Скорость","Кузов","Атака","Защита"};
        static readonly int[,] Base={{2,25,3,2},{1,55,2,4},{1,35,8,8}};
        public int model;
        public int[] ranks=new int[4],path=Array.Empty<int>();
        public bool returning;
        // Old saves always transported the source's production.
        public bool alternateCargo;
        public bool Metal=>CampaignState.Foundry(From)!=alternateCargo;
        public bool TreasuryRun=>From==0 && Metal;
        public int step,load,delivered,lost,raids;
        // A saved interruption holds the cargo and the unused movement allowance.
        // All new fields have zero defaults so existing campaigns open unchanged.
        public bool pending,hasTrace,traceReturn,traceReloaded,traceResumed;
        public int remaining,traceStart;
        public int RepelChance=>Math.Min(95,Stat(2)*6);
        public int AtRisk=>Math.Min(load,Math.Max(1,(load*(48-2*Stat(3))+99)/100));
        internal void ClearTrace()
        {
            hasTrace=traceReturn=traceReloaded=traceResumed=false;
            traceStart=0;
        }
        public Freight(int index){model=index;}
        public int From=>path.Length==0?-1:path[0];
        public int To=>path.Length==0?-1:path[path.Length-1];
        public int Stat(int k)=>Base[model,k]+ranks[k]*(k==0?1:k==1?15:3);
        public int Price(int k)=>25+25*ranks[k];
        public bool Blocked(CampaignState state)=>From>=0 && !state.IsPath(path,true);
        public int Travel(int hops)=>(hops+Stat(0)-1)/Stat(0);
        public void Check(CampaignState state,int index)
        {
            if(index!=model || ranks==null || ranks.Length!=4 || path==null ||
                (path.Length>0 && !state.IsPath(path,false)) || step<0 || step>=Math.Max(1,path.Length) ||
                (path.Length==0 && (load>0||returning||alternateCargo)) || (TreasuryRun&&!returning&&load==0) || load<0 || load>Stat(1) || (returning&&(load!=0||step==0))
                || raids<0||raids>1||lost<0||delivered<0||lost+delivered>Stat(1))
                throw new InvalidOperationException("Повреждён маршрут транспорта.");
            foreach(int rank in ranks)if(rank<0||rank>3)throw new InvalidOperationException("Неверный уровень транспорта.");
            if((hasTrace&&(path.Length<2||traceStart<0||traceStart>=path.Length ||
                   (traceReturn?(!traceReloaded&&(pending||step>traceStart)):
                   step<traceStart||(traceResumed&&step<=traceStart)))) ||
               (traceReloaded&&!traceReturn) || (traceResumed&&traceReturn) ||
               (pending?(returning||load==0||step+1>=path.Length||Blocked(state)||state.turn<2||
                           remaining<1||remaining>Stat(0)||lost!=0||delivered!=0||raids!=1):remaining!=0))
                throw new InvalidOperationException("Неверное состояние каравана.");
        }
    }

    public sealed partial class CampaignState
    {
        public int[] ore=new int[11],parts=new int[11];
        public Freight[] lines={new Freight(0),new Freight(1),new Freight(2)};
        // Once unlocked, a cut route must still be accessible for recall.
        public bool CaravansUnlocked=>(claimed&~1)!=0;
        public int PendingTruck
        {
            get
            {
                for(int i=0;i<lines.Length;i++)if(lines[i].pending)return i;
                return -1;
            }
        }
        public const int DepotLimit=200;
        public static bool Foundry(int id)=>id==1||id==3||id==5||id==7||id==9;
        public static string Goods(int id)=>Foundry(id)?"сплав":"феррит";
        public int Yield(int id)=>(Foundry(id)?15:25)+5*(upgrades[3]+LocalBonus(id,2));
        public int Stock(int id,bool metal)=>metal?(id==0?alloy:parts[id]):ore[id];
        public int FreeSpace(int id,bool metal)=>metal&&id==0?int.MaxValue:CapacityAt(id)-Stock(id,metal);
        public int Staging(int id)
        {
            if(Owns(id))return id;
            int best=-1,score=-1;
            foreach(int n in Map[id].Links)
            {
                if(!Owns(n))continue;
                int value=Math.Min(ore[n],MaxOre)+Math.Min(parts[n],35);
                if(value>score){best=n;score=value;}
            }
            if(best<0)throw new InvalidOperationException("Нет плацдарма.");
            return best;
        }
        public int OreSpent(int id)=>Math.Min(MaxOre,ore[Staging(id)]);
        public int ArmorSpent(int id)=>Math.Min(35,parts[Staging(id)]);
        public int StockBonus(int id)=>25*(upgrades[0]+LocalBonus(Staging(id),5))+OreSpent(id);
        void CheckLogistics()
        {
            if(ore==null||parts==null||ore.Length!=Map.Length||parts.Length!=Map.Length||lines==null||lines.Length!=3)
                throw new InvalidOperationException("Неверное число складов или машин.");
            for(int i=0;i<Map.Length;i++)
                if(ore[i]<0||ore[i]>CapacityAt(i)||parts[i]<0||parts[i]>CapacityAt(i))
                    throw new InvalidOperationException("Ошибка остатков на складе.");
            for(int i=0;i<3;i++)
            {
                if(lines[i]==null)throw new InvalidOperationException("Нет данных транспорта.");
                lines[i].Check(this,i);
            }
        }
        public int[] FindRoute(int from,int to)
        {
            if(from==to||!Owns(from)||!Owns(to))return null;
            var prev=new int[Map.Length];
            Array.Fill(prev,-1);
            var queue=new int[Map.Length];
            int head=0,tail=1;queue[0]=from;prev[from]=from;
            while(head<tail)
            {
                int node=queue[head++];
                foreach(int n in Map[node].Links)
                {
                    if(!Owns(n)||prev[n]!=-1)continue;
                    prev[n]=node;queue[tail++]=n;
                    if(n!=to)continue;
                    int length=1;
                    for(int i=to;i!=from;i=prev[i])length++;
                    var path=new int[length];
                    for(int i=to;length>0;i=prev[i])path[--length]=i;
                    return path;
                }
            }
            return null;
        }
        public bool Dispatch(int vehicle,int from,int to)=>Dispatch(vehicle,from,to,Foundry(from));
        public bool Dispatch(int vehicle,int from,int to,bool metal)
        {
            if(!CaravansUnlocked||PendingTruck>=0||vehicle<0||vehicle>=lines.Length)return false;
            var route=FindRoute(from,to);
            if(route==null || lines[vehicle].From>=0)return false;
            var truck=lines[vehicle];
            // Sending treasury metal is always a single prepaid trip, never a standing withdrawal.
            if(from==0 && metal)
            {
                int amount=Math.Min(Math.Min(alloy,truck.Stat(1)),FreeSpace(to,true));
                if(amount<=0)return false;
                truck.load=amount;
                alloy-=amount;
            }
            truck.alternateCargo=Foundry(from)!=metal;
            truck.path=route;truck.delivered=truck.lost=truck.raids=0;
            return true;
        }
        public void Recall(int vehicle)
        {
            if(PendingTruck>=0)throw new InvalidOperationException("Сначала завершите оборону каравана.");
            var c=lines[vehicle];
            if(c.From<0)return;
            if(c.TreasuryRun)alloy+=c.load;
            else if(Owns(c.From))
            {
                var source=c.Metal?parts:ore;
                source[c.From]=Math.Min(CapacityAt(c.From),source[c.From]+c.load);
            }
            Release(c);
        }
        static void Release(Freight c)
        {
            c.alternateCargo=false;
            c.load=c.step=c.lost=c.delivered=c.raids=0;
            c.returning=false;c.ClearTrace();
            c.path=Array.Empty<int>();
        }
        public bool UpgradeTruck(int vehicle,int stat)
        {
            if(!CaravansUnlocked||PendingTruck>=0||vehicle<0||vehicle>=lines.Length||stat<0||stat>3)return false;
            var truck=lines[vehicle];
            if(truck.ranks[stat]>=3||truck.Price(stat)>alloy)return false;
            alloy-=truck.Price(stat);truck.ranks[stat]++;return true;
        }
        public int Risk(int[] route)
        {
            if(route==null || route.Length==0)return 0;
            int risk=0;
            foreach(int node in route)
            {
                if(node==threat)return 55;
                foreach(int next in Map[node].Links)
                    if(!Owns(next)){risk+=12;break;}
            }
            int reduction=Owns(3)&&Array.IndexOf(route,3)>=0?10:0;
            return Math.Max(0,Math.Min(45,risk)-reduction);
        }
        // One encounter roll per loaded turn. Automatic resolution uses the original turn,
        // even if play was interrupted at the choice screen.
        static uint Encounter(int day,Freight c)
        {
            uint hash=unchecked((uint)(day*73856093 ^ c.From*19349663 ^ c.To*83492791 ^ (c.model+1)*911));
            return hash^(hash>>16);
        }
        int Move(Freight c)
        {
            c.delivered=c.lost=c.raids=0;
            c.ClearTrace();
            if(c.From<0 || c.Blocked(this))return 0;
            c.traceStart=c.step;c.traceReturn=c.returning;
            var stock=c.Metal?parts:ore;
            int budget=c.Stat(0);
            if(c.returning)
            {
                int n=Math.Min(c.step,budget);
                c.step-=n;budget-=n;
                c.hasTrace=n>0;
                if(c.step>0)return 0;
                if(c.TreasuryRun){Release(c);return 0;}
                c.returning=false;
            }
            if(budget==0)return 0;
            if(c.step==0 && c.load==0)
            {
                c.load=Math.Min(stock[c.From],c.Stat(1));
                stock[c.From]-=c.load;
                if(c.load==0)return 0;
                c.traceReloaded=c.traceReturn;
            }
            if(c.step<c.path.Length-1)
            {
                c.hasTrace=true;
                if(Encounter(turn,c)%100<Risk(c.path))
                {
                    c.raids=1;c.pending=true;c.remaining=budget;
                    return 0;
                }
            }
            return Advance(c,budget);
        }
        public int ResolveRaid(int vehicle,RaidOutcome outcome)
        {
            if(vehicle<0||vehicle!=PendingTruck || (uint)outcome>(uint)RaidOutcome.Lost)
                throw new InvalidOperationException("Этот налёт уже завершён или ещё не выбран.");
            var c=lines[vehicle];
            bool won=outcome==RaidOutcome.Won ||
                (outcome==RaidOutcome.Auto && (Encounter(turn-1,c)/100)%100<c.RepelChance);
            foreach(var line in lines)line.ClearTrace();
            c.lost=won?0:c.AtRisk;
            c.load-=c.lost;
            c.pending=false;
            c.hasTrace=c.traceResumed=true;
            c.traceStart=c.step;
            int budget=c.remaining;c.remaining=0;
            int credit=Advance(c,budget);
            alloy+=credit;
            return credit;
        }
        int Advance(Freight c,int budget)
        {
            if(c.load==0)
            {
                // Losing the last item ends this delivery at the next stop.
                c.step++;c.returning=true;
                return 0;
            }
            c.step=Math.Min(c.path.Length-1,c.step+budget);
            if(c.step<c.path.Length-1)return 0;
            var stock=c.Metal?parts:ore;
            bool capital=c.To==0 && c.Metal;
            c.delivered=capital?c.load:Math.Min(FreeSpace(c.To,c.Metal),c.load);
            if(!capital)stock[c.To]+=c.delivered;
            c.load-=c.delivered;
            if(c.load==0)c.returning=true;
            return capital?c.delivered:0;
        }
        public const int ExchangeOre=50,ExchangeAlloy=10;
        public bool CanAdvanceSupply=>PendingTruck<0&&turn<10000000;
        public bool AdvanceSupply(bool exchange=false)
        {
            if(!CanAdvanceSupply||exchange&&ore[0]<ExchangeOre)return false;
            if(exchange)
            {
                ore[0]-=ExchangeOre;
                alloy+=ExchangeAlloy;
            }
            string news="";
            CompleteTurn(-1,false,false,0,ref news);
            return true;
        }

        public int DepotOutput(int id,int spentOre=0)
        {
            if(!Owns(id)||id==threat&&deadline==turn)return 0;
            int space=FreeSpace(id,Foundry(id))+(id==0?spentOre:0);
            return Math.Min(space,Yield(id));
        }
        int Trade()
        {
            for(int id=0;id<Map.Length;id++)
            {
                if(!Owns(id))continue;
                var stock=Foundry(id)?parts:ore;
                stock[id]+=DepotOutput(id);
            }
            int income=0;
            foreach(var c in lines)income+=Move(c);
            return income;
        }
    }
}
