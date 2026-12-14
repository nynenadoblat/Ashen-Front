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
                        Capital(rules, team);
                        Improvements(rules, team);
                        Invasion(rules, team);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }
                string storage = CampaignStoreChecks.Run();
                Check(storage.StartsWith("PASS", StringComparison.Ordinal), storage);
                return $"PASS | Campaign | {CampaignState.Map.Length} regions, both factions, HQ, garrison, defense, recapture, capital | {timer.ElapsedMilliseconds} ms\n" + storage;
            }
            catch (Exception ex) { return $"FAIL | Campaign | {ex}"; }
        }

        static void Check(bool valid, string label)
        {
            if (!valid) throw new InvalidOperationException(label);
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
