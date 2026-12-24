#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    // Disposable states only. No access to FrontGame, CampaignStore or PlayerPrefs.
    public static class RouteChecks
    {
        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "FAIL | Run in Edit Mode.";
            var timer = Stopwatch.StartNew();
            try
            {
                int pairs = Geography();
                FreightCycle();
                Upgrades();
                int raids = Raids();
                var rules = ScriptableObject.CreateInstance<BattleRules>();
                try
                {
                    CutAndRecover(new Faction(0, 0, rules));
                    Deployment(rules);
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }
                return $"PASS | Routes | {pairs} directions, 3 vehicles, depots, treasury, " +
                       $"interruption, upgrades, staging, {raids} raids | {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception ex) { return $"FAIL | Routes | {ex}"; }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        // Every province except the enemy capital. Keep an operation available
        // so tests advance through the real turn settlement, never private Move().
        static CampaignState Frontier()
        {
            int held = (1 << CampaignState.Capital) - 1;
            return new CampaignState(0) { held = held, claimed = held, peaceUntil = 5 };
        }

        static int Finish(CampaignState s, int id = CampaignState.Capital, bool retreat = false, Faction victor = null)
        {
            int turn = s.turn, before = s.alloy;
            int paid = s.Finish(id, victor != null, victor, retreat, out _);
            while (s.PendingTruck >= 0) paid += s.ResolveRaid(s.PendingTruck, RaidOutcome.Auto);
            s.Validate();
            Check(s.turn == turn + 1 && s.alloy == before + paid, $"Settlement at turn {turn}");
            return paid;
        }

        static int Geography()
        {
            var map = CampaignState.Map;
            int n = map.Length, all = (1 << n) - 1;
            var s = new CampaignState(1) { held = all, claimed = all };
            // Compute shortest distances independently of the route planner's BFS.
            var d = new int[n, n];
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) d[i,j] = i == j ? 0 : map[i].Borders(j) ? 1 : n;
            for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) d[i,j] = Math.Min(d[i,j], d[i,k] + d[k,j]);
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (i == j) { Check(!s.Dispatch(0, i, i), "Self route"); continue; }
                var c = s.lines[0];
                Check(s.Dispatch(0, i, j) && !s.Dispatch(0, j, i) && c.From == i && c.To == j &&
                      c.path.Length == d[i,j] + 1 && s.IsPath(c.path, true) && s.Risk(c.path) == 0, $"Route {i}->{j}");
                s.Recall(0);
            }
            var start = CampaignState.NewCampaign(0);
            Check(start.ore[0] == 60 && start.parts[1] == 0 && !start.CaravansUnlocked && !start.Dispatch(0, 0, 2) &&
                  !start.Dispatch(0, 2, 0) && !start.Dispatch(3, 0, 1), "Starting depots or invalid dispatch");
            return n * (n - 1);
        }

        static void FreightCycle()
        {
            var s = Frontier();
            s.parts[1] = 55; s.ore[2] = 70; s.parts[3] = 37; s.parts[2] = 188;
            Check(s.Dispatch(0, 1, 0) && s.Dispatch(1, 2, 1) && s.Dispatch(2, 3, 2), "Three simultaneous routes");
            Check(Finish(s) == 25 && s.parts[0] == 0 && s.parts[1] == 45 && s.lines[0].returning, "Treasury delivery");
            Check(s.ore[2] == 40 && s.lines[1].load == 55 && s.lines[1].step == 1 && s.ore[1] == 0, "Cargo in transit");
            Check(s.parts[3] == 17 && s.parts[2] == 200 && s.lines[2].delivered == 12 && s.lines[2].load == 23, "Partial unload");
            s = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            s.Validate();
            var hauler = s.lines[1];
            var waiting = s.lines[2];
            Check(Finish(s) == 25 && s.ore[1] == 55 && hauler.returning && hauler.load == 0, "Local ore delivery after reload");
            Check(waiting.load == 23 && waiting.delivered == 0 && !waiting.returning, "Full depot discarded cargo");
            s.parts[2] -= 25; // Open enough space for the waiting shipment.
            Check(Finish(s) == 25 && s.parts[2] == 198 && waiting.load == 0 && waiting.returning, "Resume unloading");
            Check(hauler.step == 1 && hauler.returning && Finish(s) == 25 && !hauler.returning && hauler.step == 0, "Empty return");
            Check(Finish(s) == 25 && s.alloy == 125 && hauler.step == 1 && hauler.load == 55, "Automatic second trip");
        }

        static void Upgrades()
        {
            var s = Frontier();
            var c = s.lines[1];
            Check(!s.UpgradeTruck(1, 0) && c.Travel(3) == 3, "Free speed upgrade");
            s.alloy = 175;
            Check(s.UpgradeTruck(1, 0) && c.Travel(3) == 2, "Travel time rounding");
            for (int rank = 1; rank <= 3; rank++)
                Check(c.Price(1) == 25 * rank && s.UpgradeTruck(1, 1) && c.Stat(1) == 55 + rank * 15, $"Capacity {rank}");
            Check(s.alloy == 0, "Upgrade charges");
            s.alloy = 200;
            Check(!s.UpgradeTruck(1, 1) && !s.UpgradeTruck(1, 4) && s.alloy == 200, "Invalid upgrades");
            Check(s.Dispatch(1, 0, 7) && c.path.Length == 4, "Three-hop fixture");
            Check(Finish(s) == 0 && c.step == 2 && c.load == 25 && s.ore[0] == 0, "Speed and limited source");
            Check(Finish(s) == 0 && c.delivered == 25 && s.ore[7] == 25, "Arrival on second turn");
        }

        static void CutAndRecover(Faction player)
        {
            const int owned = (1 << 0) | (1 << 1) | (1 << 4) | (1 << 6) | (1 << 8);
            var s = new CampaignState(0) { held = owned, claimed = owned, threat = 4, origin = 3, deadline = 2 };
            s.ore[8] = 40;
            var c = s.lines[1];
            Check(s.Dispatch(1, 8, 0) && s.Risk(c.path) == 55, "Threatened road");
            Finish(s, 2);
            int load = c.load;
            Check(load > 0 && c.step == 1 && !s.Dispatch(1, 0, 1), "Busy vehicle reassigned");
            Finish(s, 4);
            Check(!s.Owns(4) && c.Blocked(s) && !s.Dispatch(0, 8, 0) && c.step == 1 && c.load == load, "Road cut");
            Check(Finish(s, 4, victor: player) == 30 && !c.Blocked(s) && c.step == 2, "Recapture resumed route");
            int total = s.ore[8] + c.load;
            s.Recall(1);
            Check(s.ore[8] == total && c.load == 0 && c.From < 0 && s.Dispatch(1, 1, 0), "Recall and reuse");
        }

        static int Raids()
        {
            // Same turn, route and model in each trial. Only the purchased stat changes.
            Freight Trial(int turn, int stat)
            {
                var s = CampaignChecks.WithRift(0);
                s.turn = turn; s.alloy = 150;
                if (stat >= 0) for (int i = 0; i < 3; i++) Check(s.UpgradeTruck(1, stat), "Guard upgrade");
                Check(s.Dispatch(1, 1, 0), "Raid fixture");
                var c = s.lines[1];
                int paid = Finish(s, 2);
                Check(paid == c.delivered && paid + c.lost == 55 && s.parts[1] == 5 &&
                      c.load == 0 && (c.lost == 0 || c.raids == 1), $"Cargo balance on turn {turn}");
                return c;
            }
            int raids = 0, repelled = 0, reduced = 0;
            for (int turn = 1; turn <= 64; turn++)
            {
                var plain = Trial(turn, -1);
                var armed = Trial(turn, 2);
                var armored = Trial(turn, 3);
                Check(plain.raids == armed.raids && plain.raids == armored.raids &&
                      armed.lost <= plain.lost && armored.lost <= plain.lost, $"Raid consistency on turn {turn}");
                raids += plain.raids;
                if (plain.lost > 0 && armed.lost == 0) repelled++;
                if (armored.lost > 0 && armored.lost < plain.lost) reduced++;
            }
            Check(raids > 0 && raids < 64 && repelled > 0 && reduced > 0, "Attack or armor has no measurable effect");
            return raids;
        }

        static void Deployment(BattleRules rules)
        {
            var s = Frontier();
            s.upgrades[0] = s.upgrades[1] = 1;
            s.ore[8] = 95; s.parts[8] = 50; s.ore[9] = 74; s.parts[9] = 35;
            using var battle = new Match(rules, s.team, 0);
            battle.Deploy(s, CampaignState.Capital);
            var home = battle.sides[0];
            Check(s.Staging(CampaignState.Capital) == 8 && home.Money == rules.opening + 105 &&
                  Mathf.Approximately(home.Slots[0].Max, rules.hp[0] * 1.5f), "Local deployment bonuses");
            Check(s.ore[8] == 95 && s.parts[8] == 50 && Finish(s) == 0, "Early or duplicate charge");
            Check(s.ore[8] == 40 && s.parts[8] == 15 && s.ore[9] == 74 && s.parts[9] == 50, "Wrong staging debit");
            Check(s.Dispatch(0, 1, 0) && Finish(s, retreat: true) == 0 && s.parts[1] == 15 &&
                  s.lines[0].step == 0 && s.ore[9] == 0 && s.parts[9] == 15, "Retreat shipment or free supplies");
        }
    }
}
#endif
