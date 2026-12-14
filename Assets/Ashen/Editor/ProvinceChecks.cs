#if UNITY_EDITOR
using System;
using Unity.Mathematics;
using UnityEngine;

namespace Ashen
{
    static class ProvinceChecks
    {
        static void Verify(bool valid,string error)
        {
            if(!valid)throw new InvalidOperationException(error);
        }
        public static void Bonuses(BattleRules rules,int team)
        {
            var frontier=new CampaignState(team){held=1023,claimed=1023};
            var pass=CampaignState.NewCampaign(team);
            pass.held=pass.claimed=11;
            int[] line={1,3};
            Verify(pass.Risk(line)==14 && pass.Risk(new[]{1,0})==24,"Pass route bonus");
            pass.threat=3;pass.origin=2;pass.deadline=2;
            Verify(pass.Risk(line)==55,"Invasion must override pass discount");
            using var op=new Match(rules,team,0);
            using var quick=new Match(rules,team,0);
            op.Deploy(frontier,10);
            Verify(op.sides[1].Money==rules.opening+CampaignState.Map[10].Pressure-20,"Iney opening");
            void SetUp(Match m)
            {
                var f=m.sides[0];f.Money=3000;
                Verify(m.Order(f,1,5)&&m.Order(f,2,4),"Lab and factory order");
                f.Slots[1].Busy=f.Slots[2].Busy=false;
                Verify(m.Study(f,0,1),"Study");
                m.Tick();
            }
            SetUp(op);SetUp(quick);
            var a=op.sides[0];var b=quick.sides[0];
            Verify(Mathf.Approximately(a.StudyProgress,1.15f*b.StudyProgress),"Sulphur lab speed");
            Verify(Mathf.Approximately(a.Slots[2].Progress,1.1f*b.Slots[2].Progress),"Smelter vehicle output");
            float Speed(Match m)=>math.distance(m.trucks[0].origin,m.trucks[0].pos);
            Verify(math.abs(Speed(op)-1.1f*Speed(quick))<.0001f,"Hauler speed");
            for(int i=0;i<rules.ticksPerSecond*15 && a.TotalOre==0;i++)op.Tick();
            Verify(a.TotalOre==rules.load+6,"Ice mine delivery");
            foreach(var faction in op.sides)faction.Slots[0].Max=10000000;
            while(op.TimePlayed<44.99f&&op.Winner==-1)op.Tick();
            int elite=0;
            for(int i=0;i<rules.maxPerArmy;i++)if(op.army[i].kind==2&&op.army[i].hp>0)elite++;
            Verify(elite==2,"Kaskad reinforcement");
            frontier.threat=8;frontier.origin=10;frontier.deadline=2;
            using var defense=new Match(rules,team,0);
            defense.Deploy(frontier,8);
            Verify(Mathf.Approximately(defense.sides[0].Slots[0].Max,1.2f*rules.hp[0]),"Fort defensive bonus");
            // One identical vehicle attack near the centre with and without the region.
            float Damage(Match m)
            {
                int j=rules.maxPerArmy;
                var unit=m.army[0];unit.kind=3;unit.pos=new float2(0,-1);unit.power=10;unit.reload=0;unit.range=6;
                var enemy=m.army[j];enemy.pos=new float2(0,1);enemy.hp=enemy.maxHp=100;
                m.army[0]=unit;m.army[j]=enemy;m.Tick();
                return 100-m.army[j].hp;
            }
            Verify(Mathf.Approximately(Damage(defense),11)&&Mathf.Approximately(Damage(quick),10),"Gorn vehicle power");
        }
    }
}
#endif
