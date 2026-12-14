#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class StrategyChecks
    {
        const int Capital = CampaignState.Capital;
        const int Turns = 512;

        [MenuItem("Ashen Front/Проверить стратегию противника и снабжение")]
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
                InvalidRecords();
                var supply = new Supply();
                supply.CheckMap();
                long mapMs = timer.ElapsedMilliseconds;
                var rules = ScriptableObject.CreateInstance<BattleRules>();
                int raids = 0;
                var series = new Stopwatch();
                try
                {
                    for (int team = 0; team < 2; team++)
                    {
                        var player = new Faction(0, team, rules);
                        BorderTrade(player);
                        ProvinceChecks.Bonuses(rules,team);
                        CutSupply(player);
                        Assets(rules, player);
                        series.Start();
                        string first = Campaign(supply, player, out int encounters);
                        string replay = Campaign(supply, player, out int repeated);
                        series.Stop();
                        Check(first == replay && encounters == repeated && encounters > 0, "Non-reproducible campaign");
                        raids += encounters + repeated;
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }
                return $"PASS | Strategy | {supply.Count} ownership masks and cut forecasts ({mapMs} ms), " +
                       $"2 factions, trade targeting, forts, isolation, capital | {4 * Turns} turns, " +
                       $"{raids} raids, budget and replay ({series.ElapsedMilliseconds} ms) | total {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception e) { return "FAIL | Strategy | " + e; }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static void InvalidRecords()
        {
            void Reject(Action<CampaignState> change)
            {
                var state = CampaignState.NewCampaign(0);
                change(state);
                try { state.Validate(); }
                catch (InvalidOperationException) { return; }
                throw new InvalidOperationException("Invalid strategy accepted: " + JsonUtility.ToJson(state));
            }
            Reject(s => s.enemyReserve = -1);
            Reject(s => s.enemyReserve = CampaignState.MaxReserve + 1);
            Reject(s => s.enemyForts = 1 << 1);
            Reject(s => s.enemyWorks = 1 << CampaignState.Map.Length);
            Reject(s => s.enemyFocus = CampaignState.Map.Length);
            Reject(s => s.enemyMove = (EnemyMove)(-1));
        }

        // Independent queue traversal. Bit 0 is always held, so each mask fits
        // in one table entry keyed by the other ten ownership bits.
        sealed class Supply
        {
            readonly int[] connected = new int[1 << (CampaignState.Map.Length - 1)];
            readonly int[] production = new int[CampaignState.Map.Length];
            public int Count => connected.Length;

            public Supply()
            {
                var map = CampaignState.Map;
                var queue = new int[map.Length];
                var baseline = new CampaignState(0);
                for (int i = 1; i < map.Length; i++)
                {
                    production[i] = baseline.EnemyIncomeAt(i);
                    Check(production[i] > 0, "Unproductive supply node");
                }
                for (int slot = 0; slot < Count; slot++)
                {
                    int held = (slot << 1) | 1;
                    if ((held & (1 << Capital)) != 0) continue;
                    int visited = 1 << Capital, end = 1;
                    queue[0] = Capital;
                    for (int i = 0; i < end; i++)
                    foreach (int next in map[queue[i]].Links)
                    {
                        int bit = 1 << next;
                        if (((visited | held) & bit) != 0) continue;
                        visited |= bit;
                        queue[end++] = next;
                    }
                    connected[slot] = visited;
                }
            }

            public int Revenue(int held, int works)
            {
                int total = 0, network = connected[held >> 1];
                for (int i = 1; i < production.Length; i++)
                    if ((network & (1 << i)) != 0)
                        total += production[i] + ((works & (1 << i)) != 0 ? CampaignState.FactoryIncome : 0);
                return total;
            }

            public void CheckMap()
            {
                var s = new CampaignState(0);
                for (int slot = 0; slot < Count; slot++)
                {
                    s.held = s.claimed = (slot << 1) | 1;
                    int network = connected[slot];
                    s.enemyWorks = network & 0x2aa;
                    s.Validate();
                    int total = Revenue(s.held, s.enemyWorks);
                    if (network != s.EnemyNetwork || total != s.EnemyIncome)
                        throw new InvalidOperationException($"Network or revenue, held={s.held}");
                    for (int i = 0; i < production.Length; i++)
                    {
                        int bit = 1 << i, after = s.held | bit;
                        int income = (network & bit) == 0 ? 0 : production[i] +
                                     ((s.enemyWorks & bit) == 0 ? 0 : CampaignState.FactoryIncome);
                        int cut = network & ~bit & ~connected[after >> 1];
                        if (s.EnemyIncomeAt(i) != income || s.CutOffBy(i) != cut ||
                            s.RevenueLostBy(i) != total - Revenue(after, s.enemyWorks))
                            throw new InvalidOperationException($"Province forecasts, held={s.held} region={i}");
                    }
                }
            }
        }

        static CampaignState Reload(CampaignState state)
        {
            state.Validate();
            string record = JsonUtility.ToJson(state);
            var copy = JsonUtility.FromJson<CampaignState>(record);
            copy.Validate();
            Check(record == JsonUtility.ToJson(copy) && state.ProjectedTarget == copy.ProjectedTarget, "Reload changed strategy");
            return copy;
        }

        static void BorderTrade(Faction player)
        {
            for (int id = 1; id <= 2; id++)
            {
                var s = new CampaignState(player.Race) { held = 7, claimed = 7, turn = 3, enemyReserve = CampaignState.MaxReserve };
                Check(s.Dispatch(0, id, 0) && s.ProjectedTarget == id, "Projected target ignored active route");
                s.Finish(3, false, player, false, out _);
                s = Reload(s);
                Check(s.threat == id && s.deadline == s.turn + 1 && s.enemyMove == EnemyMove.Attack &&
                      (s.EnemyNetwork & (1 << s.origin)) != 0, "Invasion target, supply or deadline");
                ResolveAll(s);
                int delay = s.origin == 4 ? 5 : 4;
                s.Finish(delay, false, player, false, out _);
                ResolveAll(s);
                Check(s.threat == id && s.deadline == s.turn && s.Owns(id), "Lost province before deadline");
                s.Finish(delay, false, player, false, out _);
                ResolveAll(s);
                Check(!s.Owns(id) && s.lines[0].Blocked(s), "Missed deadline did not sever trade");
            }
        }

        static void CutSupply(Faction player)
        {
            // With 1 and 3 already held, only 6 connects the invading province 4 to the capital.
            var s = new CampaignState(player.Race) { held = 15, claimed = 15, threat = 1, origin = 4, deadline = 1 };
            s.enemyWorks = s.enemyForts = 1 << 4;
            s.Validate();
            int supplied = s.EnemyOpening(4);
            Check(s.EnemyIncomeAt(4) > 0 && (s.CutOffBy(6) & (1 << 4)) != 0, "Cut forecast");
            s.Finish(6, true, player, false, out _);
            s = Reload(s);
            Check(s.Owns(1) && !s.Owns(4) && s.threat == -1 && s.origin == -1 && s.deadline == 0,
                "Cutting supply did not cancel a pending invasion on the deadline");
            Check(s.EnemyIncomeAt(4) == 0 && s.HasWorks(4) && s.HasFort(4) && s.EnemyOpening(4) < supplied,
                "Isolated assets were dismantled or remained active");
        }

        static void Assets(BattleRules rules, Faction player)
        {
            var s = CampaignState.NewCampaign(player.Race);
            int plain = s.EnemyOpening(2), revenue = s.EnemyIncome;
            s.enemyForts = s.enemyWorks = 1 << 2;
            Check(s.EnemyOpening(2) > plain && s.EnemyIncome > revenue, "Inactive fort or industry");
            using (var match = new Match(rules, s.team, 0))
            {
                match.Deploy(s, 2);
                Check(match.sides[1].Money == rules.opening + s.EnemyOpening(2), "Deployment differs from preview");
            }
            s.Finish(2, true, player, false, out _);
            Check(!s.HasFort(2) && !s.HasWorks(2), "Captured enemy assets survived");
            s = new CampaignState(player.Race) { held = 1 | (1 << 8), enemyReserve = CampaignState.MaxReserve };
            s.claimed = s.held;
            s.Finish(Capital, true, player, false, out _);
            for (int i = 0; i < 8; i++)
            {
                Check(s.ProjectedTarget == -1 && s.threat == -1 && s.EnemyNetwork == 0 && s.EnemyIncome == 0 &&
                      s.enemyReserve == 0 && s.enemyForts == 0 && s.enemyWorks == 0, "Enemy recovered after defeat");
                s.Finish(1, false, player, false, out _);
                s.Validate();
            }
        }

        static int ResolveAll(CampaignState s)
        {
            int count = 0, turn = s.turn, reserve = s.enemyReserve, deadline = s.deadline;
            while (s.PendingTruck >= 0)
            {
                Check(++count <= s.lines.Length, "Unbounded raid queue");
                s.ResolveRaid(s.PendingTruck, RaidOutcome.Auto);
            }
            Check(s.turn == turn && s.enemyReserve == reserve && s.deadline == deadline, "Extra enemy action on a raid");
            s.Validate();
            return count;
        }

        // Avoid taking the capital here. A long campaign must remain playable even
        // when the frontline has shrunk to the capital's two adjacent provinces.
        static string Campaign(Supply supply, Faction player, out int raids)
        {
            var s = CampaignState.NewCampaign(player.Race);
            Check(s.Dispatch(0, 1, 0), "Test route");
            raids = 0;
            int moves = 0;
            for (int step = 0; step < Turns; step++)
            {
                if (step == Turns / 2) s = Reload(s);
                int id = -1;
                if (s.threat >= 0 && step % 3 != 0) id = s.threat;
                for (int k = 0; k < Capital - 1 && id < 0; k++)
                {
                    int next = 1 + (step * 7 + k) % (Capital - 1);
                    if (s.CanAttack(next)) id = next;
                }
                if (id < 0) id = Capital;
                Check(s.CanPlay(id), "No legal operation");
                int turn = s.turn, forts = s.enemyForts, works = s.enemyWorks, wallet = s.enemyReserve;
                bool retreat = step % 17 == 16;
                s.Finish(id, id != Capital && !retreat && step % 5 != 4, player, retreat, out _);
                s.Validate();
                Check(s.turn == turn + 1, "Missing turn");
                int budget = Math.Min(CampaignState.MaxReserve, wallet + supply.Revenue(s.held, works));
                forts &= ~s.held;
                works &= ~s.held;
                int bit = 1 << s.enemyFocus;
                moves |= 1 << (int)s.enemyMove;
                switch (s.enemyMove)
                {
                    case EnemyMove.Attack:
                        Check(s.threat == s.enemyFocus && s.deadline == s.turn + 1 &&
                              (s.EnemyNetwork & (1 << s.origin)) != 0, "Unfunded or disconnected invasion");
                        budget -= CampaignState.InvasionCost;
                        break;
                    case EnemyMove.Industry:
                        Check((works & bit) == 0 && (s.EnemyNetwork & bit) != 0, "Invalid industry");
                        works |= bit;
                        budget -= CampaignState.FactoryCost;
                        break;
                    case EnemyMove.Fortify:
                        Check((forts & bit) == 0 && (s.EnemyNetwork & bit) != 0, "Invalid fort");
                        forts |= bit;
                        budget -= CampaignState.FortCost;
                        break;
                    case EnemyMove.Reserves: break;
                    default: throw new InvalidOperationException("Unexpected enemy action");
                }
                if (budget != s.enemyReserve || s.enemyForts != forts || s.enemyWorks != works)
                    throw new InvalidOperationException($"Budget or duplicate purchase on turn {turn}");
                raids += ResolveAll(s);
            }
            int required = (1 << (int)EnemyMove.Attack) | (1 << (int)EnemyMove.Industry) | (1 << (int)EnemyMove.Fortify);
            Check((moves & required) == required, "Campaign skipped strategic actions");
            return JsonUtility.ToJson(s);
        }
    }
}
#endif
