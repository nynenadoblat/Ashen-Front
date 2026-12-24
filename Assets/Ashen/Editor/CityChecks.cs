#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class CityChecks
    {
        [MenuItem("Ashen Front/Проверить главную базу и исследования")]
        static void Menu()
        {
            string result = Run();
            if (result.StartsWith("PASS", StringComparison.Ordinal)) UnityEngine.Debug.Log(result);
            else UnityEngine.Debug.LogError(result);
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "FAIL | Run in Edit Mode.";
            var timer = Stopwatch.StartNew();
            try
            {
                var rules = ScriptableObject.CreateInstance<BattleRules>();
                try
                {
                    rules.maxPerArmy = 96;
                    rules.ticksPerSecond = 10;
                    rules.Validate();
                    InvalidStates();
                    for (int team = 0; team < 2; team++)
                    {
                        RegionalBases(rules,team);
                        Purchases(team);
                        LandAndGear(rules,team);
                        LegacySave(team);
                        Campaign(rules, team);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }
                return $"PASS | City | 2 factions, 11 bases, inter-base freight, land, gear, 8 facilities, 9 technologies, locks, legacy saves, regional loss, flagship on attack and defense, quick match | {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception e) { return $"FAIL | City | {e}"; }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static void RegionalBases(BattleRules rules,int team)
        {
            var s=CampaignChecks.WithRift(team);
            Check(!s.FoundBase(0)&&!s.FoundBase(2)&&!s.SelectBase(1)&&s.CanAdvanceSupply,"Unavailable base");
            Check(s.FoundBase(1)&&!s.FoundBase(1)&&s.SelectBase(1),"Found base in Rift");
            Check(s.Build(7)&&s.ExpandCity(3)&&s.BaseAlloy==0&&s.alloy==60,"Local spending");
            var site=new Vector2Int(-22,8);
            Check(s.PlaceBuilding(7,site)&&!s.Build(2)&&s.CapacityAt(1)==250,"Regional layout");
            Check(s.SelectBase(0)&&s.CityBounds.width==38&&s.Rank==1&&s.FacilityLevel(7)==0,"Independent home");
            s.Finish(2,true,new Faction(team,0,rules),false,out _);
            Check(s.FoundBase(2)&&s.SelectBase(2)&&s.BaseAlloy==0,"New conquest");
            int funds=s.alloy;
            Check(s.Dispatch(1,0,2,true)&&s.alloy==funds-55,"One treasury load");
            s.Recall(1);
            Check(s.alloy==funds&&s.Dispatch(1,0,2,true),"Refund before departure");
            s=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            s.Validate();
            Check(s.lines[1].TreasuryRun&&s.lines[1].load==55&&s.SelectBase(2),"Saved manifest");
            Check(s.AdvanceSupply(),"Advance freight without attacking");
            if(s.PendingTruck>=0)s.ResolveRaid(1,RaidOutcome.Won);
            Check(s.BaseAlloy==55&&s.Build(2)&&s.Yield(2)==30&&s.Yield(0)==25,"Build from shipment");
            Check(s.AdvanceSupply(),"Advance freight without attacking");
            Check(s.lines[1].From<0&&s.alloy==funds-55,"No repeat debit");
            s.threat=1;s.origin=4;s.deadline=s.turn+1;
            Check(s.SelectBase(1),"Select threatened base");
            s.Finish(1,false,null,false,out _);
            Check(!s.HasBase(1)&&s.BaseRegion==0&&!s.SelectBase(1)&&!s.FoundBase(1),"Lost base");
            s.Validate();
            s.Finish(1,true,new Faction(team,0,rules),false,out _);
            Check(s.SelectBase(1)&&s.CityPosition(7)==site&&s.CityBounds.width==47,"Recover base");
            s.Validate();

            int all=(1<<CampaignState.Map.Length)-1;
            s=new CampaignState(team){held=all,claimed=all};
            for(int r=1;r<CampaignState.Map.Length;r++)
            {
                Check(s.FoundBase(r)&&s.SelectBase(r)&&s.Rank==1,"Regional start "+r);
                for(int id=0;id<8;id++)
                    while(s.FacilityLevel(id)<s.FacilityMax(id))
                    {
                        s.parts[r]=s.BuildCost(id);
                        Check(s.Build(id)&&s.parts[r]==0,"Regional upgrade "+id);
                    }
                Check(s.Rank==23&&s.CapacityAt(r)==350,"All facilities "+r);
            }
            s.ore[1]=55;s.parts[2]=25;
            Check(s.Dispatch(0,2,1,true)&&s.Dispatch(1,1,2,false),"Re-export both cargo types");
            Check(s.AdvanceSupply()&&s.AdvanceSupply(),"Post-conquest logistics");
            Check(s.lines[1].delivered==55&&s.parts[1]==85&&s.ore[2]==135,"Inter-base settlement");
            s=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));s.Validate();
            Check(s.Rank==1&&s.BaseRank(10)==23&&s.BaseRank(1)==23,"Save eleven bases");
        }

        static void LandAndGear(BattleRules rules,int team)
        {
            var s=CampaignState.NewCampaign(team);
            s.alloy=1000;
            foreach(int id in new[]{4,6})
            {
                int price=s.BuildCost(id),before=s.alloy;
                s.clearedSites|=1<<id;
                s.alloy-=id==4?15:20;
                s=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
                s.Validate();
                Check(s.Build(id)&&s.alloy==before-price,"Clearing credit after reload");
            }
            Check(!s.ExpandCity(-1)&&!s.BuyGear(3,1)&&!s.SetGear(1,0,1),"Invalid purchase");
            for(int group=0;group<3;group++)
            for(int slot=0;slot<2;slot++)
            {
                int before=s.alloy;
                Check(s.BuyGear(group,slot)&&!s.BuyGear(group,slot)&&s.Gear(group,slot)==1,"Duplicate gear");
                Check(s.SetGear(group,slot,0)&&s.SetGear(group,slot,1)&&
                      s.alloy==before-s.GearPrice(group,slot),"Re-equipping charged twice");
            }
            s=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            s.Validate();
            Check(s.turn==1,"Spent a turn managing the base");
            using var battle=new Match(rules,team,0);
            var start=battle.army[0];
            var enemy=battle.army[rules.maxPerArmy];
            battle.Deploy(s,2);
            var soldier=battle.army[0];
            Check(Mathf.Approximately(soldier.maxHp,start.maxHp*1.08f)&&
                  Mathf.Approximately(soldier.power,start.power*1.06f)&&
                  battle.army[rules.maxPerArmy].maxHp==enemy.maxHp,"Loadout applied to the wrong side");
        }

        static void InvalidStates()
        {
            void Reject(Action<CampaignState> damage)
            {
                var s = CampaignState.NewCampaign(0);
                damage(s);
                try { s.Validate(); }
                catch (InvalidOperationException) { return; }
                throw new InvalidOperationException("Corrupt city accepted: " + JsonUtility.ToJson(s));
            }
            Reject(s => s.labRank = 3);
            Reject(s => s.clearedSites = 1);
            Reject(s => s.drills = -1);
            Reject(s => s.storage = 4);
            Reject(s => s.orbital = 4);
            Reject(s => s.technologies = 1 << 9);
            Reject(s => s.technologies = 1 << CampaignState.Assembly); // Missing hangar.
            Reject(s => { s.held = s.claimed = 7; s.upgrades[0] = 1; s.technologies = 2; }); // Missing parent.
            Reject(s => { s.upgrades[0] = 1; s.technologies = 3; }); // Never controlled the required region.
        }

        static void Locked(CampaignState s, int id)
        {
            string before = JsonUtility.ToJson(s);
            Check(!string.IsNullOrEmpty(s.ResearchLock(id)) && !s.Research(id) &&
                  before == JsonUtility.ToJson(s), $"Research {id} bypassed lock or changed state");
        }

        static void Purchases(int team)
        {
            var s = CampaignState.NewCampaign(team);
            Check(s.Rank == 1 && s.technologies == 0 && CampaignState.Facilities.Length == 8 &&
                  CampaignState.Tree.Length == 9, "New campaign");
            s.alloy = 34;
            Locked(s, 0);
            s.alloy++;
            Check(s.ResearchLock(0) == null && s.Research(0) && s.alloy == 0 && s.Learned(0), "First discovery");
            s = CampaignChecks.WithRift(team);
            s.alloy = 500;
            Locked(s, -1);
            Locked(s, 9);
            Locked(s, CampaignState.Assembly);
            Check(!s.Build(-1) && !s.Build(8) && s.alloy == 500, "Invalid facility");
            Check(s.Dispatch(0, 1, 0), "Raid route");
            s.Finish(2, false, null, false, out _);
            Check(s.PendingTruck == 0, "Starting ambush fixture");
            string before = JsonUtility.ToJson(s);
            Check(!s.ExpandCity(1)&&!s.BuyGear(0,0),"Invested during raid");
            for (int i = 0; i < 8; i++) Check(!s.Build(i), $"Built {i} during ambush");
            Locked(s, 0);
            Check(before == JsonUtility.ToJson(s), "Locked city lost progress");
            s.ResolveRaid(0, RaidOutcome.Won);
            Check(s.Build(4) && s.Research(CampaignState.Assembly), "City remained locked after convoy rescue");
            s.Validate();
        }

        // Serialize precisely the v1.2 fields. No city counters or technology mask exist in this record.
        [Serializable]
        sealed class OldState
        {
            public int team, turn = 7, alloy = 470, held = 3, claimed = 3;
            public int threat = -1, origin = -1, deadline = 0, peaceUntil = 8;
            public int[] upgrades = { 2, 3, 1, 2 }, garrison = new int[11], ore = new int[11], parts = new int[11];
            public Freight[] lines = { new Freight(0), new Freight(1), new Freight(2) };
        }

        static void LegacySave(int team)
        {
            string prefix = "AshenFront.CityChecks." + Guid.NewGuid().ToString("N");
            try
            {
                var old = new OldState { team = team };
                old.ore[0] = 108;
                old.parts[1] = 57;
                old.lines[1].path = new[] { 1, 0 };
                old.lines[1].ranks[0] = 2;
                string body = "{\"revision\":12,\"state\":" + JsonUtility.ToJson(old) + "}";
                string record = Hash128.Compute(body).ToString() + "\n" + body;
                for (int slot = 0; slot < 2; slot++) PlayerPrefs.SetString($"{prefix}.{team}.{slot}", record);
                PlayerPrefs.Save();
                var store = new CampaignStore(prefix);
                var s = store.Load(team);
                int[] levels = { 4, 1, 2, 1, 1, 2, 0, 0 };
                for (int id = 0; id < levels.Length; id++)
                    Check(s.FacilityLevel(id) == levels[id], $"Legacy facility {id}");
                Check(s.alloy == 470 && s.turn == 7 && s.Rank == 9 && s.technologies == 0 &&
                      s.ore[0] == 108 && s.parts[1] == 57 && s.lines[1].From == 1 &&
                      s.lines[1].To == 0 && s.lines[1].ranks[0] == 2, "Legacy data lost");
                Check(s.Build(1) && s.Build(3) && s.Build(6) && s.Build(7) && s.Research(0), "Legacy progression");
                store.Save(s);
                var reload = new CampaignStore(prefix).Load(team);
                Check(JsonUtility.ToJson(s) == JsonUtility.ToJson(reload) && store.Load(1 - team) == null,
                    "Upgrade round trip or faction isolation");
            }
            finally
            {
                for (int slot = 0; slot < 2; slot++) PlayerPrefs.DeleteKey($"{prefix}.{team}.{slot}");
                PlayerPrefs.Save();
            }
        }

        static void Campaign(BattleRules rules, int team)
        {
            var s = CampaignState.NewCampaign(team);
            for (int id = 0; id < 8; id++)
            {
                int initial = id == 0 || id == 1 || id == 3 ? 1 : 0;
                int cap = id == 0 ? 4 : 3;
                Check(s.FacilityLevel(id) == initial && s.FacilityMax(id) == cap, $"Facility limits {id}");
                for (int level = initial; level < cap; level++)
                {
                    int price = s.BuildCost(id), rank = s.Rank;
                    s.alloy = price - 1;
                    Check(price > 0 && !s.Build(id) && s.alloy == price - 1, $"Insufficient funds {id}/{level}");
                    s.alloy++;
                    Check(s.Build(id) && s.alloy == 0 && s.FacilityLevel(id) == level + 1 && s.Rank == rank + 1,
                        $"Purchase {id}/{level}");
                }
                s.alloy = 5000;
                Check(!s.Build(id) && s.alloy == 5000 && s.FacilityLevel(id) == cap, $"Overbuilt {id}");
                s.Validate();
            }
            Check(s.Capacity == 350 && s.Reward(2) == CampaignState.Map[2].Reward + 30, "Warehouse or spaceport");
            s.held = s.claimed = (1 << CampaignState.Capital) - 1;
            for (int id = 0; id < 9; id++) if (id % 3 != 0) Locked(s, id);
            for (int id = 0; id < 9; id++)
            {
                var node = CampaignState.Tree[id];
                if (node.Region >= 0)
                {
                    s.held &= ~(1 << node.Region);
                    Locked(s, id);
                    s.held |= 1 << node.Region;
                }
                int before = s.alloy;
                Check(node.Price > 0 && s.ResearchLock(id) == null && s.Research(id) && s.Learned(id) &&
                      s.alloy == before - node.Price, $"Technology {id}");
                Locked(s, id);
                s.Validate();
            }
            Check(s.technologies == 511 && s.MaxOre == 120 && s.turn == 1, "Technology mask or spent turn");
            s.threat = 9;
            s.origin = CampaignState.Capital;
            s.deadline = s.turn + 1;
            s.Validate();
            Mission(rules, team, s, 9);
            s.Finish(9, false, null, false, out _);
            s = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            s.Validate();
            Check(!s.Owns(9) && s.Learned(CampaignState.Flagship) && s.technologies == 511, "Lost permanent discovery");
            Mission(rules, team, s, 9);
            Mission(rules, team, null, -1);
        }

        static void Mission(BattleRules rules, int team, CampaignState s, int id)
        {
            bool campaign = s != null, defense = campaign && id == s.threat;
            using var fight = new Match(rules, team, 0);
            if (campaign) fight.Deploy(s, id);
            var home = fight.sides[0];
            Check((fight.DefenseTime > 0) == defense && (home.Slots[1].Kind == 1) == (campaign && !defense),
                "Attack-only mine or defense timer");
            Check(Mathf.Approximately(fight.army[0].maxHp, rules.units[team * 6].health * (campaign ? 1.1f : 1f)),
                "Initial guard training leaked");
            Check(home.Alive == (team == 0 ? rules.sisterCounts[0] : rules.orkCounts[0]) + (campaign ? 5 : 0),
                "Incorrect reinforcements");
            home.Money = 500;
            Check(fight.Order(home, 2, 2) && Mathf.Approximately(home.Slots[2].Max, rules.hp[2] * (campaign ? 1.2f : 1)) &&
                  Mathf.Approximately(home.Slots[2].Duration, rules.build[2] * (campaign ? .8f : 1)), "Field construction");
            foreach (var side in fight.sides) side.Slots[0].Max = 100000000;
            int arrival = 30 * rules.ticksPerSecond, serial = -1;
            for (int step = 1; step <= 2 * arrival + 1; step++)
            {
                fight.Tick();
                if (fight.Winner >= 0 || fight.FlagshipDeployed != (campaign && step >= arrival))
                    throw new InvalidOperationException($"Flagship timing team {team}, step {step}, mission {id}");
                for (int i = 0; i < fight.army.Length; i++)
                {
                    var unit = fight.army[i];
                    if (unit.hp <= 0 || unit.kind != 7) continue;
                    if (!campaign || unit.side != 0 || step < arrival || (serial >= 0 && serial != unit.id))
                        throw new InvalidOperationException("Extra, enemy or early flagship");
                    serial = unit.id;
                    if (step == arrival)
                        Check(Mathf.Approximately(unit.maxHp, CampaignState.FlagshipUnit(team).health), "Wrong flagship");
                }
                if (campaign && step == arrival) Check(serial >= 0, "Missing flagship on field");
            }
        }
    }
}
#endif
