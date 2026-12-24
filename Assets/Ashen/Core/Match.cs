using System;
using Unity.Mathematics;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Ashen
{
    public sealed class Building
    {
        public int Kind=-1, Level, Unit=-1, Paid, Batch;
        public float Health, Progress, Max, Duration;
        public bool Busy;
        public float2 Pos;
        public void Clear()
        {
            Kind=-1;Level=Paid=Batch=0;Unit=-1;Health=Progress=0;Busy=false;
        }
    }
    public sealed class Faction
    {
        public int Money, Income, TotalOre, Produced, Kills, Alive, Demolished, Studying=-1, Race,Side;
        public int[] Research=new int[5];
        public Building[] Slots=new Building[9];
        public float StudyProgress;
        internal int Lab=-1;
        readonly int[] earnings=new int[30];
        int second;
        public void Record(int sum,int sec)
        {
            while(second<sec)
            {
                int index=++second%30;
                Income-=earnings[index]; earnings[index]=0;
            }
            earnings[second%30]+=sum; Income+=sum;TotalOre+=sum;Money+=sum;
        }
        public Faction(int side,int race,BattleRules rules)
        {
            Race=race; Side=side; Money=rules.opening;
            for(int i=0;i<9;i++)
            {
                int k=i==0?4:i<5?i-1:i;
                var pos=new float2((k%3-1)*7,-38+(k/3-1)*7);
                Slots[i]=new Building{Pos=side==0?pos:-pos};
            }
            var h=Slots[0];
            h.Kind=0;h.Level=1;h.Unit=0;h.Max=rules.hp[0];h.Health=h.Progress=1;
        }
    }

    public struct Hauler
    {
        public float2 pos, origin, destination;
        public float loading;
        public int state;
        public bool visible;
    }

    public sealed partial class Match : IDisposable
    {
        public readonly BattleRules rules;
        public readonly Faction[] sides;
        public float Capture,TimePlayed;
        public int Owner, Winner=-1;
        public bool Contested;
        public int Tactic;
        public readonly float dt;
        public readonly Hauler[] trucks=new Hauler[20];
        public NativeArray<Soldier> army;
        NativeArray<Soldier> scratch;
        NativeArray<Structure> sites;
        NativeArray<int> first,next;
        NativeArray<float2> field;
        NativeArray<float3> obstacles;
        public Action<Soldier,float2> OnShot;
        public Action<Soldier> OnLoss;
        public Action<float2,int> OnEvent;
        int serial,frame;
        readonly float[] nextDecision={3.4f,3.4f};
        readonly float[] pressure=new float[2];
        public readonly int[] strategy=new int[2];
        public bool AutoPlayer;
        float factoryRate=1,academyRate=1,truckRate=1,vehiclePower=1;
        int haulBonus,cascadeGuard,companyGear;
        bool drillHealth,strongSites,fastAssembly,flagshipReady;
        public bool FlagshipDeployed {get;private set;}
        public const int FlagshipKind=7,FlagshipTime=30;
        bool deployed;
        public int DeployedRegion {get;private set;}=-1;
        public int DefenseTime {get; private set;}
        public void Deploy(CampaignState state,int id)
        {
            if(deployed || frame!=0 || !state.CanPlay(id))throw new InvalidOperationException("Операция недоступна.");
            deployed=true;
            DeployedRegion=id;
            var home=sides[0];var enemy=sides[1];
            home.Money+=state.StockBonus(id);
            home.Slots[0].Max*=1+state.DefenseArmor(id)*.01f;
            int staging=state.Staging(id);
            factoryRate+=.08f*(state.upgrades[2]+state.LocalBonus(staging,4))+(state.Owns(5)?.1f:0);
            academyRate+=.15f*(state.labRank+state.LocalBonus(staging,1))+(state.Owns(4)?.15f:0);
            haulBonus=(state.Learned(CampaignState.Refining)?8:0)+(state.Owns(2)?6:0);
            if(state.Owns(1))truckRate=1.1f;
            if(state.Owns(9))vehiclePower=1.1f;
            if(state.Owns(8))cascadeGuard=2;
            strongSites=state.Learned(CampaignState.Reinforcement);
            fastAssembly=state.Learned(CampaignState.Assembly);
            flagshipReady=state.Learned(CampaignState.Flagship);
            drillHealth=state.Learned(CampaignState.Training);
            companyGear=state.ActiveGear;
            if(drillHealth || companyGear!=0)
            {
                // The first HQ batch is already on the field when a campaign is attached.
                for(int i=0;i<rules.maxPerArmy;i++)
                {
                    var unit=army[i];
                    if(unit.hp<=0)continue;
                    var profile=CampaignState.Equipped(rules.units[home.Race*6+unit.kind],unit.kind,companyGear,drillHealth);
                    unit.hp=unit.maxHp=profile.health;
                    unit.power=profile.power;
                    army[i]=unit;
                }
            }
            int troops=state.drills+state.LocalBonus(staging,3);
            if(troops>0)SpawnGroup(home,1,troops,new float2(-4,-34));
            if(state.Learned(CampaignState.Vanguard))SpawnGroup(home,2,2,new float2(4,-34));
            if(state.Learned(CampaignState.MotorPool))SpawnGroup(home,3,1,new float2(0,-32));
            enemy.Money=math.max(0,enemy.Money+RegionPressure(state,id));
            if(state.Reinforced(id))
            {
                // A functioning second line. These sites can be destroyed like any
                // other producer and the defender still pays for its later orders.
                DeployBuilding(enemy,1,1);
                DeployBuilding(enemy,7,2,2);
                DeployBuilding(enemy,6,2,2);
                if(enemy.Race==1)DeployBuilding(enemy,8,2);
                // Sisters rely on the Oath damage bonus, Orks on the extra camp.
                enemy.Research[4]=enemy.Race==0?3:2;
            }
            bool defending=state.threat==id;
            if(defending)DefenseTime=CampaignState.DefenseSeconds;
            int kept=defending?state.garrison[id]:state.Learned(CampaignState.Excavation)?0x11:0;
            while(kept!=0)
            {
                DeployBuilding(home,(kept>>4)&15,kept&15);
                kept>>=8;
            }
        }
        void DeployBuilding(Faction side,int slot,int kind,int level=1)
        {
            var building=side.Slots[slot];
            for(int i=0;i<level;i++)
            {
                side.Money+=i==0?Price(side,kind):UpgradePrice(side,building);
                if(!Order(side,slot,kind))throw new InvalidOperationException("Некорректный гарнизон");
                building.Busy=false;
            }
            building.Paid=0;
            building.Progress=0;
        }

        public static int RegionPressure(CampaignState state,int id)=>state.EnemyOpening(id);
        public Match(BattleRules rules,int team,int tactic,Freight convoy=null)
        {
            rules.Validate();
            this.rules=rules;Tactic=tactic;strategy[1]=tactic;
            dt=1f/rules.ticksPerSecond;
            sides=new[]{new Faction(0,team,rules),new Faction(1,1-team,rules)};
            try
            {
                int n=2*rules.maxPerArmy;
                army=new NativeArray<Soldier>(n,Allocator.Persistent);
                scratch=new NativeArray<Soldier>(n,Allocator.Persistent);
                next=new NativeArray<int>(n,Allocator.Persistent);
                first=new NativeArray<int>(Partition.Width*Partition.Rows,Allocator.Persistent);
                field=new NativeArray<float2>(4*Routes.Area,Allocator.Persistent);
                obstacles=new NativeArray<float3>(Routes.Rocks,Allocator.Persistent);
                sites=new NativeArray<Structure>(18,Allocator.Persistent);
                if(convoy!=null)DeployEscort(convoy);
                else
                {
                    for(int i=0;i<2;i++)for(int j=0;j<2;j++)Routes.Fill(field,i,j);
                    for(int k=0;k<2;k++)Spawn(sides[k],sides[k].Slots[0]);
                }
            }
            catch {Dispose();throw;}
        }
        public void Dispose()
        {
            if(army.IsCreated)army.Dispose();
            if(scratch.IsCreated)scratch.Dispose();
            if(first.IsCreated)first.Dispose();
            if(next.IsCreated)next.Dispose();
            if(field.IsCreated)field.Dispose();
            if(obstacles.IsCreated)obstacles.Dispose();
            if(sites.IsCreated)sites.Dispose();
        }
        public int Price(Faction f,int kind) => (int)math.round(rules.costs[kind]*(f.Race==1 && kind!=1 && kind!=5?.92f:1));
        public int UpgradePrice(Faction f,Building b)=>b.Kind<0 || b.Level>=3?0:(int)math.round(Price(f,b.Kind)*rules.upgradePrice*b.Level);
        public int TechPrice(Faction f,int k)=>rules.research[k]*(1+f.Research[k]);
        public int Refund(Building b)=>(int)(rules.refund*b.Paid);
        public bool Order(Faction f,int slot,int kind)
        {
            if(Escorting||slot<0||slot>=9||kind<0||kind>6)return false;
            var b=f.Slots[slot];bool fresh=b.Kind<0;
            if(b.Busy || b.Level>=3 || (!fresh && b.Kind!=kind) || fresh && kind==0 || f.Lab==slot)return false;
            int cost=fresh?Price(f,kind):UpgradePrice(f,b);
            if(f.Money<cost)return false;
            f.Money-=cost;b.Paid+=cost;
            if(fresh){b.Kind=kind;b.Level=1;b.Max=rules.hp[kind]*(strongSites&&f.Side==0?1.2f:1);b.Health=1;}
            else
            {
                b.Level++;b.Max*=1.36f;
                b.Health=math.min(1,b.Health+.12f);
            }
            b.Progress=0;b.Busy=true;
            b.Duration=rules.build[kind]*(fresh?1:.85f)/(1+.25f*f.Research[3]);
            if(fastAssembly&&f.Side==0)b.Duration*=.8f;
            b.Unit=kind switch {0=>0,1=>6,2=>1,3=>2,4=>3,6=>b.Level==3?5:4,_=>-1};
            b.Batch=0;
            return true;
        }
        public void Sell(Faction f,int slot)
        {
            if(slot<1||slot>8||f.Lab==slot)return;
            var b=f.Slots[slot];if(b.Kind<0)return;
            f.Money+=Refund(b);b.Clear();
        }
        public bool Study(Faction f,int k,int selectedLab=-1)
        {
            if(k<0 || k>=5 || f.Studying>=0 || f.Research[k]>=3 || f.Money<TechPrice(f,k))return false;
            int lab=-1;
            for(int j=1;j<9;j++)
            {
                var b=f.Slots[j];
                if(b.Kind!=5 || b.Busy || (selectedLab!=-1 && j!=selectedLab))continue;
                if(lab<0 || b.Level>f.Slots[lab].Level)lab=j;
            }
            if(lab<0)return false;
            f.Lab=lab;f.Money-=TechPrice(f,k);f.StudyProgress=0;f.Studying=k;return true;
        }
        public void Tick()
        {
            if(Winner!=-1)return;
            TimePlayed=(++frame)*dt;
            if(flagshipReady && TimePlayed>=FlagshipTime && sides[0].Alive<rules.maxPerArmy)
            {
                SpawnGroup(sides[0],FlagshipKind,1,new float2(0,-31.5f));
                flagshipReady=false;
                FlagshipDeployed=true;
                OnEvent?.Invoke(new float2(0,-31.5f),1);
            }
            if(cascadeGuard>0 && TimePlayed>=45 && sides[0].Alive<rules.maxPerArmy)
            {
                int count=math.min(cascadeGuard,rules.maxPerArmy-sides[0].Alive);
                SpawnGroup(sides[0],2,count,new float2(0,-34));
                cascadeGuard-=count;
                OnEvent?.Invoke(new float2(0,-34),1);
            }
            if(Escorting)TickEscort();
            else for(int i=0;i<2;i++)
            {
                var f=sides[i]; f.Record(0,(int)TimePlayed);
                if((i==1||AutoPlayer) && TimePlayed>=nextDecision[i])
                {
                    Decide(f);nextDecision[i]=TimePlayed+2.5f;
                }
                Produce(f);
                for(int j=0;j<10;j++)Haul(f,j);
            }
            var index=new Partition{source=army,first=first,next=next}.Schedule();
            var jobs=new MoveLine{source=army,first=first,next=next,dt=dt,output=scratch,
                directions=field,structures=sites,obstacles=obstacles,escort=Escorting?1:0}.Schedule(army.Length,32,index);
            jobs.Complete();
            var old=army;army=scratch;scratch=old;
            Resolve();
        }
        void Produce(Faction f)
        {
            if(f.Studying>=0)
            {
                var lab=f.Slots[f.Lab];
                f.StudyProgress+=dt*(1+.4f*(lab.Level-1))*(f.Side==0?academyRate:1)/rules.studySeconds;
                if(f.StudyProgress>=1)
                {
                    int t=f.Studying;
                    f.Research[t]++;
                    if(t==0)for(int i=f.Side*rules.maxPerArmy;i<(f.Side+1)*rules.maxPerArmy;i++)
                    {
                        var unit=army[i]; if(unit.hp<=0||unit.kind>2)continue;
                        float bonus=rules.units[6*f.Race+unit.kind].health*.15f;
                        unit.hp+=bonus;unit.maxHp+=bonus;army[i]=unit;
                    }
                    f.Lab=f.Studying=-1;f.StudyProgress=0;
                    if(f.Side==0)OnEvent?.Invoke(lab.Pos,7);
                }
            }
            for(int j=0;j<9;j++)
            {
                var b=f.Slots[j];
                sites[9*f.Side+j]=new Structure{point=b.Pos,radius=b.Kind<0?0:(j==0?3:2)};
                if(b.Kind<0)continue;
                if(b.Busy)
                {
                    b.Progress+=dt/b.Duration;
                    if(b.Progress<1)continue;
                    b.Busy=false;b.Progress=0;
                    if(f.Side==0) OnEvent?.Invoke(b.Pos,1);
                    if(b.Kind!=5&&b.Kind!=1)Spawn(f,b);
                    continue;
                }
                if(b.Kind==5 || b.Kind==1)continue;
                float rate=(1+.19f*(b.Level-1))*(f.Race==1?1.07f:1);
                if(f.Race==1 && b.Unit<3)rate*=1+.1f*f.Research[4];
                if(f.Side==0 && b.Unit>=3)rate*=factoryRate;
                b.Progress=math.min(1,b.Progress+dt*rate/rules.cycles[b.Kind]);
                if(b.Progress>=1 && f.Alive<rules.maxPerArmy)Spawn(f,b);
            }
        }
        void Spawn(Faction f, Building b)
        {
            int kind=b.Unit;
            int n=(f.Race==0?rules.sisterCounts:rules.orkCounts)[b.Kind];
            if(b.Level>=2 && kind<3)n++;
            if(kind==3 && b.Level==3)n++;
            b.Progress=0;b.Batch++;
            float offset=(b.Kind==0?3:2)+rules.units[f.Race*6+kind].radius+.35f;
            SpawnGroup(f,kind,n,b.Pos+new float2(0,f.Side==0?offset:-offset));
        }
        void SpawnGroup(Faction f,int kind,int n,float2 center)
        {
            var profile=kind==FlagshipKind?CampaignState.FlagshipUnit(f.Race):rules.units[f.Race*6+kind];
            if(f.Side==0 && DeployedRegion>=0)
                profile=CampaignState.Equipped(profile,kind,companyGear,drillHealth,f.Research[0]);
            else if(kind<3)profile.health*=1+.15f*f.Research[0];
            float life=profile.health;
            int index=f.Side*rules.maxPerArmy, end=index+rules.maxPerArmy;
            float sign=f.Side==0?1:-1;
            for(int j=0;j<n;j++)
            {
                while(index<end && army[index].hp>0)index++;
                if(index>=end)break;
                float2 p=center+new float2((j-(n-1)*.5f)*(profile.radius*2+.25f),0);
                if(math.abs(p.x)<1.8f && math.abs(p.y)>40)p.x+=(j%2==0?1:-1)*3.6f;
                army[index++]=new Soldier{pos=p,prev=p,aim=new float2(0,sign),hp=life,maxHp=life,
                    power=profile.power,range=profile.range,delay=profile.period,speed=profile.speed,
                    radius=profile.radius,side=f.Side,kind=kind,shot=-1,id=++serial,reload=.04f*j};
                f.Produced++;f.Alive++;
            }
        }
        public static float2 MineAt(int side)=>new float2(-12.5f,-32)*(side==0?1:-1);
        void Haul(Faction f,int j)
        {
            int n=f.Side*10+j;
            ref var c=ref trucks[n];
            bool center=j==9;
            int sign=f.Side==0?1:-1;
            var b=f.Slots[center?0:j];
            bool active=center?Owner==sign:j==0 || b.Kind==1&&!b.Busy;
            if(!active && (!center||!c.visible)){c=default;return;}
            if(!c.visible)
            {
                c.visible=true;
                c.origin=b.Pos+new float2(-sign*2.4f,sign*1.1f);
                c.destination=center?new float2(-1.8f*sign,-2.2f*sign):MineAt(f.Side);
                c.pos=c.origin;
            }
            if(!active && c.state<2) {c.state=2;c.loading=0;}
            float rate=(1+.10f*f.Research[2])*(j==0||center?1:1+.15f*(b.Level-1));
            if(c.state==1)
            {
                c.loading=math.min(1,c.loading+dt*rate/rules.collectionTime);
                if(c.loading>=1)c.state=2;
            }
            else
            {
                var target=c.state==0?c.destination:c.origin;
                var dir=target-c.pos;
                float step=dt*rules.truckSpeed*rate*(f.Side==0?truckRate:1);
                if(math.lengthsq(dir)>step*step)c.pos+=math.normalize(dir)*step;
                else
                {
                    c.pos=target;
                    if(c.state==0)c.state=1;
                    else
                    {
                        if(c.loading>=1)
                        {
                            int qty=center?rules.bonusLoad:rules.load;
                            if(j>0&&!center)qty=(int)(qty*(1+.2f*(b.Level-1)));
                            qty=(int)math.round(qty*(1+.15f*f.Research[2]));
                            if(f.Side==0)qty+=haulBonus;
                            f.Record(qty,(int)TimePlayed);
                            if(f.Side==0)OnEvent?.Invoke(c.pos,2);
                        }
                        c.state=0;c.loading=0;
                        if(!active)c=default;
                    }
                }
            }
            if(j!=0&&!center)b.Progress=c.loading;
        }
        void Resolve()
        {
            int mask=0;pressure[0]=pressure[1]=0;
            // Both armies act on the same snapshot. A lethal hit never cancels an already issued shot.
            for(int i=0;i<army.Length;i++)
            {
                if(scratch[i].hp<=0)continue;
                var s=army[i];
                int side=s.side;
                var f=sides[side];var other=sides[1-side];
                if(math.lengthsq(s.pos)<rules.captureRadius*rules.captureRadius)mask|=1<<side;
                pressure[side]+=s.kind<3?1:3;
                int j=s.shot;if(j<0)continue;
                float dmg=s.power*(s.kind>=3?1+.2f*f.Research[1]:1+(f.Race==0?.08f*f.Research[4]:0));
                if(side==0&&s.kind>=3)dmg*=vehiclePower;
                // Both armies can regroup on their own half. The central mine stays neutral.
                if(Escorting)
                {
                    if(side==0)dmg*=escortPower;
                    else if(ShieldSeconds>0)dmg*=.22f;
                }
                else if(s.kind<3)dmg*=1+rules.homeAdvantage*math.saturate((-s.pos.y*(side==0?1:-1)-5f)/22f);
                if(j<army.Length)
                {
                    var victim=army[j];
                    OnShot?.Invoke(s,victim.pos);
                    if(victim.hp<=0)continue;
                    victim.hp-=dmg;
                    if(victim.hp<=0)
                    {
                        other.Alive--;f.Kills++;OnLoss?.Invoke(victim);
                    }
                    army[j]=victim;
                }
                else
                {
                    int slot=(j-army.Length)%9;
                    var target=other.Slots[slot];
                    if(target.Kind<0||target.Health<=0)continue;
                    OnShot?.Invoke(s,target.Pos);
                    target.Health=math.max(0,target.Health-dmg*(f.Race==0?1+.15f*f.Research[4]:1)/target.Max);
                    if(target.Health<=0)
                    {
                        f.Demolished++;OnEvent?.Invoke(target.Pos,4);
                        if(slot==0)continue;
                        if(slot==other.Lab){other.Studying=other.Lab=-1;other.StudyProgress=0;}
                        target.Clear();
                    }
                }
            }
            bool dead0=sides[0].Slots[0].Health<=0,dead1=sides[1].Slots[0].Health<=0;
            if(dead0 || dead1)Winner=dead0&&dead1?2:dead0?1:0;
            else if(DefenseTime>0 && TimePlayed>=DefenseTime)Winner=0;
            if(Escorting)return;
            Contested=mask==3;
            if(mask!=1 && mask!=2)return;
            Capture=math.clamp(Capture+(mask==1?1:-1)*dt/rules.captureTime,-1,1);
            int old=Owner;
            if(Capture*Owner<=0)Owner=0;
            if(math.abs(Capture)>=1)Owner=Capture>0?1:-1;
            if(old!=Owner)OnEvent?.Invoke(float2.zero,8);
        }

        static readonly int[,] plans={{2,1,3,4,5,6,2,1},{1,2,1,4,5,6,3,6},{5,2,1,4,6,3,1,6}};
        static readonly int[] order={7,1,6,2,5,3,8,4};
        readonly int[] counts=new int[7];
        void Decide(Faction f)
        {
            int side=f.Side, mode=strategy[side], used=0, empty=-1;
            Array.Clear(counts,0,counts.Length);
            foreach(int j in order)
            {
                int kind=f.Slots[j].Kind;
                if(kind<0){if(empty<0)empty=j;continue;}
                counts[kind]++;used++;
            }
            bool losing=pressure[1-side]>pressure[side]*1.4f+7 || Capture*(side==0?1:-1)<-.85f;
            int tech=losing?0:(mode==1?2:4);
            if(mode==2 && counts[5]>0 && f.Research[4]==0 && !losing && Study(f,4))return;
            if(used>=3 && f.Studying<0 && f.Research[tech]<1 && Study(f,tech))return;
            if(used>=5 && counts[6]>0)
            {
                for(int j=1;j<9;j++)
                {
                    var works=f.Slots[j];
                    if(works.Kind!=6 || works.Level>=3 || works.Busy)continue;
                    Order(f,j,6);return;
                }
            }
            if(empty>0)
            {
                int desired=plans[mode,used];
                if(losing && counts[2]+counts[3]==0)desired=2;
                if(counts[1]==0&&used>=2)desired=1;
                if(counts[5]==0&&used>=5)desired=5;
                if(counts[6]==0&&used>=6)desired=6;
                if(desired==5 && counts[5]>0)desired=3;
                Order(f,empty,desired);
                return;
            }
            int candidate=-1,rank=-1;
            for(int j=0;j<9;j++)
            {
                var b=f.Slots[j];
                if(b.Busy||b.Level>=3||j==f.Lab)continue;
                int score=(b.Kind==6?10:b.Kind==0?8:b.Kind==4?6:b.Kind==5?1:4)-b.Level;
                if(score>rank){rank=score; candidate=j;}
            }
            if(candidate>=0 && Order(f,candidate,f.Slots[candidate].Kind))return;
            for(int j=0;j<5;j++)if(Study(f,(tech+j)%5))break;
        }
    }
}
