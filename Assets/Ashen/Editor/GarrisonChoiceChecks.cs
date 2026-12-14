#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class GarrisonChoiceChecks
    {
        [MenuItem("Ashen Front/Проверить выбор гарнизона")]
        static void Menu()
        {
            string result=Run();
            if(result.StartsWith("PASS",StringComparison.Ordinal))UnityEngine.Debug.Log(result);
            else UnityEngine.Debug.LogError(result);
        }

        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return "FAIL | Run in Edit Mode.";
            var clock=Stopwatch.StartNew();
            var rules=ScriptableObject.CreateInstance<BattleRules>();
            try
            {
                for(int team=0;team<2;team++)Test(rules,team);
                return $"PASS | Garrison | both factions, 1024 masks each, cancel, reload, pending convoy, defense | {clock.ElapsedMilliseconds} ms";
            }
            catch(Exception ex){return "FAIL | Garrison | "+ex;}
            finally{UnityEngine.Object.DestroyImmediate(rules);}
        }

        static void Verify(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }

        static void Test(BattleRules rules,int team)
        {
            const int region=2;
            var state=CampaignState.NewCampaign(team);
            Verify(state.Dispatch(0,1,0),"Prepare ambush");
            using var attack=new Match(rules,team,0);
            attack.Deploy(state,region);
            var home=attack.sides[0];
            for(int i=1;i<=8;i++)
            {
                var b=home.Slots[i];
                b.Kind=i==8?6:(i%6)+1;
                b.Level=3;b.Health=1;b.Busy=false;
            }
            home.Slots[1].Busy=true;
            home.Slots[3].Health=0;
            home.Slots[6].Clear();
            attack.Winner=0;
            Verify(!state.CanChoosePair(region,attack),"Pre-settlement choice");
            int award=state.Finish(region,true,home,false,out _);
            Verify(state.PendingTruck==0&&state.CanChoosePair(region,attack),"Choice before convoy decision");
            Verify(state.garrison[region]==0x2345&&state.GarrisonSlots(region)==(1<<2|1<<4),"Automatic pair");
            Verify(!state.CanChoosePair(0,attack)&&!state.CanChoosePair(1,attack)&&!state.CanChoosePair(3,attack),"Other territory");
            var snapshot=JsonUtility.ToJson(state);
            int accepted=0;
            int[] surviving={2,4,5,7,8};
            for(int mask=0;mask<1024;mask++)
            {
                int expected=0,used=0;
                foreach(int i in surviving)
                {
                    if((mask&(1<<i))==0)continue;
                    expected=(expected<<8)|(i<<4)|home.Slots[i].Kind;
                    used++;
                }
                bool valid=used==2&&(mask&~0x1B4)==0;
                bool result=state.TryGarrisonPair(region,attack,mask,out int encoded);
                Verify(valid==result&&encoded==(valid?expected:0),"Invalid mask or encoding");
                if(result)accepted++;
            }
            Verify(accepted==10&&snapshot==JsonUtility.ToJson(state),"Selection altered the original save");
            home.Slots[5].Busy=home.Slots[7].Busy=home.Slots[8].Busy=true;
            Verify(!state.CanChoosePair(region,attack),"Exactly two candidates");
            home.Slots[5].Busy=home.Slots[7].Busy=home.Slots[8].Busy=false;
            attack.Winner=1;
            Verify(!state.CanChoosePair(region,attack),"Defeat");
            attack.Winner=0;
            using var quick=new Match(rules,team,0);
            quick.Winner=0;
            quick.sides[0].Slots=home.Slots;
            Verify(!state.CanChoosePair(region,quick),"Quick match");
            int chosen=(1<<8)|(1<<5);
            Verify(state.TryGarrisonPair(region,attack,chosen,out int pair)&&pair==0x5686,"Two factories in different plots");
            state.garrison[region]=pair;
            state=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            state.Validate();
            Verify(state.GarrisonSlots(region)==chosen&&state.turn==2&&state.alloy==60+award&&state.PendingTruck==0,
                "Reload or duplicate settlement");
            Verify(state.CanChoosePair(region,attack),"Reopen choice");
            state.ResolveRaid(0,RaidOutcome.Won);
            state.threat=region;state.origin=3;state.deadline=state.turn+1;
            state.Validate();
            using var defense=new Match(rules,team,0);
            int money=rules.opening+state.StockBonus(region);
            defense.Deploy(state,region);
            Verify(defense.sides[0].Money==money,"Garrison debit");
            for(int i=1;i<=8;i++)
            {
                var b=defense.sides[0].Slots[i];
                if(i==5||i==8)Verify(b.Kind==6&&b.Level==1&&!b.Busy&&defense.Refund(b)==0,"Selected building not restored at level I");
                else Verify(b.Kind<0,"Unexpected building");
            }
            defense.Winner=0;
            defense.sides[0].Slots=home.Slots;
            Verify(!state.CanChoosePair(region,defense),"Defense exposed choice");
        }
    }
}
#endif
