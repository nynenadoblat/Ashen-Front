#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class CampaignChecks
    {
        [MenuItem("Ashen Front/Проверить кампанию и сохранения")]
        static void RunMenu()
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
                Graph();
                var rules = ScriptableObject.CreateInstance<BattleRules>();
                try
                {
                    rules.maxPerArmy = 40;
                    rules.ticksPerSecond = 10;
                    rules.Validate();
                    for (int team = 0; team < 2; team++)
                    {
                        Opening(rules, team);
                        Preparation(rules, team);
                        Capital(rules, team);
                        Improvements(rules, team);
                        Invasion(rules, team);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }
                string storage = CampaignStoreChecks.Run();
                Check(storage.StartsWith("PASS", StringComparison.Ordinal), storage);
                return $"PASS | Campaign | {CampaignState.Map.Length} regions, both starts, enemy reinforcements, economy turns, caravan unlock, HQ, garrison, defense, recapture, capital | {timer.ElapsedMilliseconds} ms\n" + storage;
            }
            catch (Exception ex) { return $"FAIL | Campaign | {ex}"; }
        }

        static void Check(bool valid, string label)
        {
            if (!valid) throw new InvalidOperationException(label);
        }

        // Legacy two-region fixture for checks that rely on a particular turn-one raid roll.
        internal static CampaignState WithRift(int team)
        {
            var s=CampaignState.NewCampaign(team);
            s.held=s.claimed=3;
            s.parts[1]=45;
            return s;
        }

        static void Opening(BattleRules rules,int team)
        {
            foreach(int first in new[]{1,2})
            {
                var s=CampaignState.NewCampaign(team);
                Check(s.held==1&&s.claimed==1&&s.BaseRegion==0&&s.HasBase(0)&&s.Count==1,"Only the home base");
                Check(s.ore[0]==60&&s.alloy==60&&s.parts[1]==0&&s.CanAttack(1)&&s.CanAttack(2),"Landing resources and targets");
                Check(!s.CaravansUnlocked&&!s.Dispatch(0,0,first)&&!s.UpgradeTruck(0,0)&&s.alloy==60,"Transport before capture");
                s.Finish(first,false,null,true,out _);
                s.Finish(first,false,null,false,out _);
                Check(!s.CaravansUnlocked&&s.Count==1&&!s.HasBase(first),"Loss or retreat unlocked freight");
                int amount=s.Finish(first,true,new Faction(0,team,rules),false,out string message);
                Check(s.Count==2&&s.CaravansUnlocked&&s.Owns(first)&&!s.HasBase(first)&&
                      amount==CampaignState.Map[first].Reward&&message.Contains("караваны"),"First conquest");
                Check(s.Stock(first,CampaignState.Foundry(first))==s.Yield(first),"No inherited stock");
                s=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
                s.Validate();
                Check(s.CaravansUnlocked&&s.Dispatch(0,first,0)&&s.UpgradeTruck(0,0),"Freight after reload");
                s.threat=first;s.origin=3;s.deadline=s.turn+1;
                s.Finish(first,false,null,false,out _);
                s.Validate();
                Check(s.Count==1&&s.CaravansUnlocked&&s.lines[0].Blocked(s),"Keep access to stranded truck");
                s.Recall(0);
                Check(s.lines[0].From<0&&!s.Dispatch(0,0,first),"Recall after loss");
            }
        }

        static void Preparation(BattleRules rules,int team)
        {
            var player=new Faction(0,team,rules);
            foreach(int first in new[]{1,2})
            foreach(int second in CampaignState.Map[first].Links)
            {
                if(second==0)continue;
                CheckFront(first,second);
            }
            CheckFront(1,2);
            CheckFront(2,1);

            void CheckFront(int first,int second)
            {
                var war=CampaignState.NewCampaign(team);
                Check(!war.Reinforced(first),"Early garrison");
                war.Finish(first,true,player,false,out _);
                Check(!war.Reinforced(second),"Second conquest already reinforced");
                war.Finish(second,true,player,false,out _);
                Check(war.threat>0&&war.CanPlay(war.threat)&&!war.Reinforced(war.threat),"Defense changed");
                for(int target=1;target<CampaignState.Map.Length;target++)
                {
                    if(!war.CanAttack(target))continue;
                    Check(war.CanPlay(target)&&war.Reinforced(target),"Offensive unavailable "+target);
                    using var battle=new Match(rules,team,war.EnemyPlan(target));
                    battle.Deploy(war,target);
                    var enemy=battle.sides[1];
                    Check(enemy.Slots[1].Kind==1&&!enemy.Slots[1].Busy&&enemy.Research[4]==(enemy.Race==0?3:2),"Missing mine or doctrine");
                    Check((enemy.Slots[8].Kind==2)==(enemy.Race==1),"Wrong faction garrison");
                    for(int slot=6;slot<=7;slot++)
                    {
                        var guard=enemy.Slots[slot];
                        Check(guard.Kind==2&&guard.Level==2&&!guard.Busy&&guard.Health==1,"Missing barracks II");
                    }
                    Check(enemy.Money==rules.opening+war.EnemyOpening(target),"Wrong starting supply");
                }
                using(var defense=new Match(rules,team,0))
                {
                    defense.Deploy(war,war.threat);
                    Check(defense.sides[1].Slots[7].Kind<0&&defense.sides[1].Research[4]==0,"Invasion gained a garrison");
                }
                var prepared=JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(war));
                Check(prepared.Research(CampaignState.Training)&&prepared.BuyGear(0,0)&&prepared.Build(3),"Prepare army");
                using(var assault=new Match(rules,team,prepared.EnemyPlan(prepared.origin)))
                {
                    assault.Deploy(prepared,prepared.origin);
                    Check(assault.sides[1].Slots[7].Level==2&&assault.sides[1].Research[4]==(team==0?2:3),"Enemy weakened by upgrades");
                }
                int origin=war.origin;
                war.Finish(origin,true,player,false,out _);
                Check(war.Owns(origin),"Unupgraded victory not credited");
                war.Validate();
            }

            var s=CampaignState.NewCampaign(team);
            s.Finish(1,true,player,false,out _);
            int before=s.alloy;
            Check(s.Dispatch(0,1,0)&&s.AdvanceSupply(),"Independent freight");
            Check(s.turn==3&&s.ore[0]==50&&s.parts[1]==5,"Production or staging debit");
            Check(s.PendingTruck==0,"Expected raid on the first supply trip");
            {
                string pending=JsonUtility.ToJson(s);
                Check(!s.AdvanceSupply(true)&&pending==JsonUtility.ToJson(s),"Double turn on raid");
                s=JsonUtility.FromJson<CampaignState>(pending);
                s.ResolveRaid(0,RaidOutcome.Won);
            }
            Check(s.alloy==before+25&&s.turn==3&&s.lines[0].delivered==25,"Shipment settlement");
            s.Validate();

            s=new CampaignState(team){claimed=7,held=1};
            Check(s.CanPlay(1)&&s.Reinforced(1)&&!s.AdvanceSupply(true)&&s.turn==1,"Lost territory reset / free exchange");
            for(int i=0;i<9;i++)Check(s.AdvanceSupply(s.ore[0]>=CampaignState.ExchangeOre),"Recovery turn");
            Check(s.alloy==40&&s.Research(CampaignState.Training)&&s.CanPlay(1),"Zero-alloy recovery");
            s.Validate();

            s=new CampaignState(team){held=7,claimed=7,threat=1,origin=4,deadline=2};
            Check(s.FoundBase(1)&&s.SelectBase(1)&&s.AdvanceSupply()&&s.Owns(1),"Early loss");
            Check(s.AdvanceSupply()&&!s.Owns(1)&&s.parts[1]==0&&s.BaseRegion==0,"Expired invasion");
            s.Validate();
        }

        static void Graph()
        {
            var map = CampaignState.Map;
            var queue = new Queue<int>();
            var seen = new HashSet<int> { 0 };
            queue.Enqueue(0);
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                var region = map[id];
                Check(region.Tactic >= 0 && region.Tactic < 3 && region.Biome >= 0 && region.Biome < 4, $"Scenario {id}");
                var links = new HashSet<int>();
                foreach (int next in region.Links)
                {
                    Check(next >= 0 && next < map.Length && next != id && links.Add(next) && map[next].Borders(id),
                        $"Invalid border {id} -> {next}");
                    if (seen.Add(next)) queue.Enqueue(next);
                }
            }
            Check(seen.Count == map.Length && seen.Contains(CampaignState.Capital), "Unreachable region");
        }

        static int Finish(CampaignState game, int region, bool won, Faction player, bool retreat = false)
        {
            int turn = game.turn, alloy = game.alloy;
            Check(game.CanPlay(region), $"Unavailable operation {region} on turn {turn}");
            int paid = game.Finish(region, won, player, retreat, out _);
            game.Validate();
            Check(game.turn == turn + 1 && game.alloy == alloy + paid, $"Settlement on turn {turn}");
            return paid;
        }

        static void Capital(BattleRules rules, int team)
        {
            var player = new Faction(0, team, rules);
            var game = new CampaignState(team);
            Check(game.Count == 1 && game.Owns(0) && game.CanAttack(1) && game.CanAttack(2), "Landing");
            Check(!game.CanPlay(0) && !game.CanPlay(CampaignState.Capital), "Remote attack");
            int[] route = team == 0 ? new[] { 1, 4, 6, 8 } : new[] { 2, 5, 7, 9 };
            foreach (int id in route)
            {
                Check(game.CanAttack(id) && Finish(game, id, true, player) == CampaignState.Map[id].Reward, $"Capture {id}");
                Check(game.Owns(id) && !game.CanAttack(id), $"Repeat attack {id}");
            }
            int capital = CampaignState.Capital;
            Check(Finish(game, capital, true, player) == CampaignState.Map[capital].Reward, "Capital bonus");
            Check(game.Owns(capital) && !game.CanPlay(capital) && game.threat == -1, "Capital secured");
        }

        static void Improvements(BattleRules rules, int team)
        {
            var game = new CampaignState(team);
            Check(!game.Improve(0) && game.Rank == 1 && game.alloy == 0, "Upgrade without funds");
            game.alloy = 2000;
            for (int i = 0; i < 3; i++)
            {
                int cap = game.MaxLevel(i);
                for (int level = 1; level <= cap; level++)
                {
                    int balance = game.alloy - game.Cost(i);
                    Check(game.Improve(i) && game.upgrades[i] == level && game.alloy == balance, $"Upgrade {i}/{level}");
                }
                int before = game.alloy;
                Check(!game.Improve(i) && game.alloy == before, $"Exceeded cap {i}");
            }
            game.Validate();
            float baseHp = rules.hp[0];
            int opening = rules.opening;
            using var campaign = new Match(rules, team, 0);
            campaign.Deploy(game, 1);
            bool rejected = false;
            try { campaign.Deploy(game, 1); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "Duplicate deployment");
            var home = campaign.sides[0];
            Check(home.Money > opening && home.Slots[0].Max > baseHp, "Missing HQ upgrades");
            Check(campaign.sides[1].Slots[0].Max == baseHp && campaign.DefenseTime == 0, "Attack setup");
            using var quick = new Match(rules, team, 0);
            var normal = quick.sides[0];
            Check(normal.Money == opening && normal.Slots[0].Max == baseHp && quick.DefenseTime == 0, "Quick match inherited upgrades");
            Check(FactoryStep(campaign) > FactoryStep(quick), "Factory bonus missing or leaked");
        }

        static float FactoryStep(Match match)
        {
            var home = match.sides[0];
            home.Money = match.Price(home, 4);
            Check(match.Order(home, 1, 4), "Factory fixture");
            home.Slots[1].Busy = false;
            match.Tick();
            return home.Slots[1].Progress;
        }

        static void Invasion(BattleRules rules, int team)
        {
            var player = new Faction(0, team, rules);
            for (int slot = 1; slot <= 5; slot++)
            {
                var b = player.Slots[slot];
                b.Kind = slot == 3 ? 4 : slot == 4 ? 6 : slot;
                b.Busy = slot == 1;
                b.Health = slot == 2 ? 0 : 1;
            }
            var game = new CampaignState(team);
            Finish(game, 1, true, player);
            Finish(game, 2, true, player);
            int id = game.threat, origin = game.origin;
            Check(id > 0 && game.KeyRegion == id && game.CanAttack(origin) && game.deadline == game.turn + 1, "Invasion warning");
            string snapshot = JsonUtility.ToJson(game);
            CampaignState Restore() => JsonUtility.FromJson<CampaignState>(snapshot);

            var delay = Restore();
            int diversion = origin == 4 ? 5 : 4;
            Check(Finish(delay, diversion, false, player) == 0 && delay.threat == id && delay.turn == delay.deadline, "Early loss of territory");
            var intercept = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(delay));
            Finish(intercept, origin, true, player);
            Check(intercept.threat == -1 && intercept.Owns(id), "Counterattack on deadline");
            Check(Finish(delay, diversion, false, player, true) == 0 && !delay.Owns(id) && delay.garrison[id] == 0, "Missed deadline");

            var defense = Restore();
            defense.Validate();
            using var battle = new Match(rules, team, 0);
            battle.Deploy(defense, id);
            var home = battle.sides[0];
            Check(battle.DefenseTime == CampaignState.DefenseSeconds && battle.DefenseTime > 0, "Defense timer");
            Check(home.Money == rules.opening + defense.StockBonus(id) && battle.sides[1].Money > rules.opening,
                "Garrison cost or attack pressure");
            for (int slot = 1; slot < home.Slots.Length; slot++)
            {
                var b = home.Slots[slot];
                if (slot == 3 || slot == 4)
                    Check(b.Kind == player.Slots[slot].Kind && b.Level == 1 && !b.Busy && b.Health > 0 && battle.Refund(b) == 0, $"Garrison {slot}");
                else Check(b.Kind == -1, $"Unexpected garrison {slot}");
            }
            if (team == 0)
            {
                HoldUntilDeadline(battle);
                Check(Finish(defense, id, true, home) == 45 && defense.Owns(id) && defense.threat == -1, "Defense victory");
            }
            else
            {
                home.Slots[0].Health = 0;
                battle.Tick();
                Check(battle.Winner == 1 && Finish(defense, id, false, home) == 0, "Failed defense");
                Check(!defense.Owns(id) && defense.garrison[id] == 0 && defense.threat == -1, "Lost garrison");
                int claimed = defense.claimed;
                int paid = Finish(defense, id, true, player);
                Check(defense.Owns(id) && paid == 30 && paid < CampaignState.Map[id].Reward && defense.claimed == claimed, "Duplicate first capture reward");
            }
        }

        static void HoldUntilDeadline(Match battle)
        {
            // Keep both HQs alive to isolate the timer from combat balance.
            foreach (var side in battle.sides) side.Slots[0].Max = 100000000;
            int ticks = battle.DefenseTime * battle.rules.ticksPerSecond;
            var timer = Stopwatch.StartNew();
            for (int i = 1; i < ticks; i++)
            {
                battle.Tick();
                if ((i & 63) == 0 && timer.ElapsedMilliseconds > 6500)
                    throw new TimeoutException("Defense simulation exceeded the Editor time budget.");
            }
            Check(battle.Winner == -1 && battle.TimePlayed < battle.DefenseTime, "Premature victory");
            battle.Tick();
            Check(battle.Winner == 0 && battle.TimePlayed >= battle.DefenseTime, "Defense timeout");
        }
    }
}
#endif
