using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unity.Burst;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    /// <summary>Editor-only checks. No scene objects, assets or project settings are mutated.</summary>
    public static class AshenDiagnostics
    {
        [MenuItem("Ashen Front/Диагностика матча и нагрузки")]
        static void RunMenu()
        {
            string result = Run();
            if (result.StartsWith("PASS", StringComparison.Ordinal)) UnityEngine.Debug.Log(result);
            else UnityEngine.Debug.LogError(result);
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "FAIL | Run the simulation checks in Edit Mode.";
            var report = new StringBuilder(640);
            var budget = Stopwatch.StartNew();
            try
            {
                var rules = ScriptableObject.CreateInstance<BattleRules>();
                try
                {
                    rules.Validate();
                    // Only these functional fixtures use short timers. No time
                    // multipliers or altered combat profiles in the benchmark.
                    rules.ticksPerSecond = 20;
                    rules.maxPerArmy = 40;
                    rules.opening = 4000;
                    rules.sisterCounts[0] = rules.orkCounts[0] = 1;
                    rules.cycles[0] = 999;
                    rules.truckSpeed = 120;
                    rules.collectionTime = .1f;
                    rules.captureTime = .2f;
                    rules.studySeconds = .12f;
                    rules.load = 37;
                    rules.bonusLoad = 11;
                    for (int i = 0; i < rules.build.Length; i++) rules.build[i] = .12f;
                    for (int race = 0; race < 2; race++)
                    {
                        Economy(rules, race);
                        Construction(rules, race);
                        ChooseLab(rules, race);
                        Combat(rules, race);
                        report.AppendLine($"race={race}: haul, contest, capture, retreat, order, upgrade, tech, sale, kill, HQ PASS");
                        TimeLimit(budget);
                    }
                    Mutual(rules);
                    report.AppendLine("Simultaneous HQ loss PASS");
                }
                finally { UnityEngine.Object.DestroyImmediate(rules); }

                var standard = ScriptableObject.CreateInstance<BattleRules>();
                try
                {
                    standard.Validate();
                    report.AppendLine($"Match.Tick + jobs + sync | {standard.ticksPerSecond} Hz | Burst enabled={BurstCompiler.IsEnabled}");
                    foreach (int population in new[] {100, 150, 200})
                        Measure(standard, population, budget, report);
                }
                finally { UnityEngine.Object.DestroyImmediate(standard); }
                return $"PASS | {budget.ElapsedMilliseconds} ms incl. setup\n" + report;
            }
            catch (Exception ex)
            {
                return $"FAIL | {budget.ElapsedMilliseconds} ms | {ex.GetType().Name}: {ex.Message}\n" + report + ex.StackTrace;
            }
        }

        static void TimeLimit(Stopwatch t)
        {
            if (t.ElapsedMilliseconds > 6500) throw new TimeoutException("Stopped at the editor time budget. Retry after Burst warm-up.");
        }

        static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
        }

        static void Steps(Match m, int count)
        {
            for (int i = 0; i < count; i++) m.Tick();
        }

        // Isolate a controlled encounter without mocking production, movement,
        // spatial indexing or target selection.
        static void Place(Match m, int side, float x, float z, bool passive)
        {
            int index = side * m.rules.maxPerArmy;
            var s = m.army[index];
            s.prev = s.pos = new float2(x, z);
            s.speed = 0;
            s.reload = passive ? 120 : 0;
            if (!passive) s.power = 100000;
            m.army[index] = s;
        }

        static void Economy(BattleRules r, int race)
        {
            using var m = new Match(r, race, race);
            int sign = race == 0 ? 1 : -1;
            Faction f = m.sides[race], opponent = m.sides[1 - race];
            Check(m.sides[0].Race == race && m.sides[1].Race == 1-race, "faction assignment");
            Place(m, 0, -1, 0, true);
            Place(m, 1, 1, 0, true);
            m.Tick();
            Check(m.Contested && m.Owner == 0 && m.Capture == 0, "contested mine gained progress");
            Check(m.trucks[0].visible && m.trucks[10].visible && f.TotalOre == 0 && opponent.TotalOre == 0,
                "ore granted before first delivery");
            Place(m, 1-race, 2, sign * 20, true);
            Steps(m, 5);
            Check(!m.Contested && m.Owner == sign && m.trucks[race*10+9].visible, "exclusive control and bonus hauler");
            Check(f.TotalOre == r.load && opponent.TotalOre == r.load, "initial load from each safe mine");
            Steps(m, 15);
            Check(f.TotalOre == opponent.TotalOre + r.bonusLoad && f.Money == r.opening + f.TotalOre,
                "central delivery did not grant exactly one additional load");
            Place(m, 1-race, race == 0 ? 1 : -1, 0, true);
            float held = m.Capture;
            m.Tick();
            Check(m.Contested && m.Capture == held && m.Owner == sign, "contesting must freeze progress");
            Place(m, race, -1, -20 * sign, true);
            Steps(m, 13);
            Check(m.Owner == -sign && !m.trucks[race*10+9].visible && m.trucks[(1-race)*10+9].visible,
                "owner reversal did not return hauler");
        }

        static void ChooseLab(BattleRules r, int race)
        {
            using var m = new Match(r, race, 0);
            var f = m.sides[0];
            Check(m.Order(f, 1, 5) && m.Order(f, 2, 5), "build two labs");
            Steps(m, 3);
            Check(m.Order(f, 2, 5) && !m.Study(f, 1, 2), "busy selected lab must not redirect");
            Steps(m, 3);
            Check(!m.Study(f, 1, 3) && m.Study(f, 1, 2), "research must use selected lab");
            m.Sell(f, 1);
            m.Sell(f, 2);
            Check(f.Slots[1].Kind == -1 && f.Slots[2].Kind == 5, "lock only the selected lab");
            Steps(m, 2);
            Check(f.Research[1] == 1, "selected level II lab should finish first");
        }

        static void Construction(BattleRules r, int race)
        {
            using var m = new Match(r, race, race + 1);
            var f = m.sides[0];
            int opening = f.Money;
            Check(!m.Order(f, 2, 0) && !m.Study(f, 0), "extra HQ or research without a lab accepted");
            Check(m.Order(f, 1, 5) && !m.Order(f, 1, 5), "lab order or duplicate order");
            Check(f.Money == opening - m.Price(f, 5) && !m.Study(f, 0), "busy lab or price");
            Steps(m, 3);
            int wallet = f.Money;
            int cost = m.TechPrice(f, 0);
            float oldHp = m.army[0].maxHp;
            Check(m.Study(f, 0) && f.Money == wallet - cost && !m.Study(f, 1), "concurrent research or price");
            m.Sell(f, 1);
            Check(f.Slots[1].Kind == 5 && !m.Order(f, 1, 5), "active lab was sold or upgraded");
            Steps(m, 3);
            Check(f.Research[0] == 1 && f.Studying == -1 && m.army[0].maxHp > oldHp,
                "research did not affect living infantry");
            int refund = m.Refund(f.Slots[1]);
            wallet = f.Money;
            m.Sell(f, 1);
            m.Sell(f, 1);
            m.Sell(f, 0);
            Check(f.Money == wallet + refund && f.Slots[1].Kind == -1 && f.Slots[0].Kind == 0, "refund or HQ removal");
            int before = f.Produced;
            Check(m.Order(f, 1, 2), "slot reuse");
            Steps(m, 3);
            Check(f.Produced > before && f.Slots[1].Unit == 1, "barracks failed to supply infantry");
            Check(m.Order(f, 2, 6), "heavy plant");
            for (int level = 1; level <= 3; level++)
            {
                Steps(m, 3);
                var b = f.Slots[2];
                Check(!b.Busy && b.Level == level && b.Unit == (level == 3 ? 5 : 4), "heavy plant progression");
                Check(m.Order(f, 2, 6) == (level < 3), "upgrade limit");
            }
            f.Money = 0;
            Check(!m.Order(f, 3, 2), "unfunded building");
        }

        static void Combat(BattleRules r, int winner)
        {
            using var m = new Match(r, 1 - winner, 2);
            int losses = 0;
            m.OnLoss = _ => losses++;
            Place(m, winner, -1, 0, false);
            Place(m, 1 - winner, 1, 0, true);
            Steps(m, 2);
            Check(m.sides[winner].Kills == 1 && losses == 1 && m.sides[1-winner].Alive == 0, "lethal hit accounting");
            Place(m, winner, 0, winner == 0 ? 34 : -34, false);
            m.Tick();
            float finish = m.TimePlayed;
            m.Tick();
            Check(m.Winner == winner && m.sides[1-winner].Slots[0].Health == 0 && finish == m.TimePlayed,
                "HQ destruction or match freeze");
        }

        static void Mutual(BattleRules r)
        {
            using var m = new Match(r, 0, 0);
            Place(m, 0, 0, 34, false);
            Place(m, 1, 0, -34, false);
            m.Tick();
            Check(m.Winner == 2, "simultaneous HQ destruction lost one side's attack");
        }

        static void Measure(BattleRules r, int total, Stopwatch budget, StringBuilder text)
        {
            using var m = new Match(r, 0, 0);
            int count = total / 2;
            Check(count <= r.maxPerArmy, "default army capacity too small");
            for (int side = 0; side < 2; side++)
            {
                m.sides[side].Alive = count;
                for (int i = 0; i < count; i++)
                {
                    int j = side*r.maxPerArmy + i;
                    int kind = i % 19 == 0 ? 5 : i % 7 == 1 ? 3 : i % 3;
                    var p = r.units[side*6 + kind];
                    var pos = new float2((i%10 - 4.5f) * 1.69f, (side == 0 ? -1 : 1) * (2 + i/10 * 1.32f));
                    // Include exact centre/depenetration cases, in both directions.
                    if (i < 2) pos = Routes.Rocks[side*2+i].xy;
                    m.army[j] = new Soldier
                    {
                        side = side, kind = kind, id = j+1, pos = pos, prev = pos,
                        hp = 100000, maxHp = 100000, speed = p.speed, power = p.power, range = p.range,
                        radius = p.radius, delay = p.period, shot = -1
                    };
                }
            }
            const int warm = 8;
            m.Tick();
            VerifyUnits(m, total);
            Steps(m, warm-1);
            TimeLimit(budget);
            // Finish before the first AI purchase and first reinforcements.
            int sampleCount = Math.Min(48, r.ticksPerSecond * 3 - warm);
            var ticks = new long[sampleCount];
            long sum = 0;
            int gc0 = GC.CollectionCount(0);
            long startBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < sampleCount; i++)
            {
                long t0 = Stopwatch.GetTimestamp();
                m.Tick();
                ticks[i] = Stopwatch.GetTimestamp() - t0;
                sum += ticks[i];
                TimeLimit(budget);
                VerifyUnits(m, total);
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            int gc = GC.CollectionCount(0) - gc0;
            Array.Sort(ticks);
            double scale = 1000d / Stopwatch.Frequency;
            double p95 = ticks[(int)Math.Ceiling(.95 * sampleCount) - 1] * scale;
            string headroom = p95 <= m.dt * 1000 ? "PASS" : "OVER TICK BUDGET";
            text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0} units, n={1}: mean {2:F3} ms, p95 {3:F3} ms, max {4:F3} ms | main alloc {5} B total, GC0 {6} | rocks OK | {7}",
                total, sampleCount, sum * scale / sampleCount, p95, ticks[sampleCount - 1] * scale, bytes, gc, headroom));
            Check(p95 <= m.dt * 1000, "p95 exceeds one simulation step");
        }

        static void VerifyUnits(Match m, int expected)
        {
            int alive = 0;
            for (int i = 0; i < m.army.Length; i++)
            {
                var s = m.army[i];
                if (s.hp <= 0) continue;
                alive++;
                Check(math.all(math.isfinite(s.pos)) && math.isfinite(s.hp) && math.abs(s.pos.x) <= 13.001f &&
                    math.abs(s.pos.y) <= 48.001f, "unit position or HP invalid");
                foreach (var rock in Routes.Rocks)
                {
                    float gap = rock.z + s.radius - .001f;
                    Check(math.distancesq(rock.xy, s.pos) >= gap * gap, "unit inside a rock");
                }
            }
            Check(alive == expected && m.Winner == -1, "benchmark population changed");
        }
    }
}
