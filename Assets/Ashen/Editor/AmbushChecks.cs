#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class AmbushChecks
    {
        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "FAIL | Run in Edit Mode.";
            var timer = Stopwatch.StartNew();
            try
            {
                Outcomes();
                ThreeAmbushes();
                PartialUnload();
                FastReturn();
                LongRoute();
                return $"PASS | Ambush | auto, win, loss, locks, reload, 3 raids in one turn, partial unload, return budget, 4 hops | {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception ex) { return $"FAIL | Ambush | {ex}"; }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        // Search the real turn sequence. No hard-coded results or forced pending flags.
        static CampaignState Find(string scenario, Func<int, CampaignState> trial)
        {
            for (int turn = 1; turn <= 128; turn++)
            {
                var state = trial(turn);
                if (state != null) return state;
            }
            throw new InvalidOperationException("No encounter for " + scenario);
        }

        static CampaignState Map(int turn, params int[] regions)
        {
            var s = new CampaignState(1) { turn = turn, peaceUntil = turn + 4, alloy = 300 };
            foreach (int id in regions) s.held |= 1 << id;
            s.claimed = s.held;
            return s;
        }

        static int Advance(CampaignState s, int region)
        {
            int turn = s.turn, balance = s.alloy;
            int paid = s.Finish(region, false, null, false, out _);
            s.Validate();
            Check(s.turn == turn + 1 && s.alloy == balance + paid, "Invalid operation settlement");
            return paid;
        }

        static CampaignState Copy(CampaignState s)
        {
            var copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            copy.Validate();
            return copy;
        }

        static int Resolve(CampaignState s, RaidOutcome outcome)
        {
            int turn = s.turn, balance = s.alloy, deadline = s.deadline, id = s.PendingTruck;
            Check(id >= 0, "Missing raid");
            int paid = s.ResolveRaid(id, outcome);
            s.Validate();
            Check(s.turn == turn && s.deadline == deadline && s.alloy == balance + paid, "Raid consumed an extra turn or mispaid");
            var c = s.lines[id];
            Check(!c.pending && c.raids == 1 && c.hasTrace && c.traceResumed, "Missing resume segment");
            return paid;
        }

        static void Reject(CampaignState s, int vehicle)
        {
            string before = JsonUtility.ToJson(s);
            try { s.ResolveRaid(vehicle, RaidOutcome.Won); }
            catch (InvalidOperationException)
            {
                Check(JsonUtility.ToJson(s) == before, "Invalid resolution mutated campaign");
                return;
            }
            throw new InvalidOperationException("Resolved an inactive or out-of-order raid");
        }

        static void Outcomes()
        {
            CampaignState Start(int turn, bool armored)
            {
                var state = Map(turn, 1);
                state.parts[1] = 45;
                if (armored) Check(state.UpgradeTruck(1, 3), "Armor upgrade");
                Check(state.Dispatch(1, 1, 0), "Treasury route");
                int paid = Advance(state, 2);
                if (state.PendingTruck < 0) return null;
                Check(paid == 0 && state.parts[1] == 5 && state.lines[1].load == 55, "Premature delivery");
                return state;
            }
            var s = Find("treasury", turn => Start(turn, false));
            var c = s.lines[1];
            Check(s.PendingTruck == 1 && c.pending && c.step == 0 && c.hasTrace && !c.returning, "Interception point");
            string snapshot = JsonUtility.ToJson(s);
            Check(!s.CanPlay(2) && !s.Improve(0) && !s.UpgradeTruck(1, 3) && !s.Dispatch(0, 1, 0), "Unprotected pending decision");
            try { s.Recall(1); }
            catch (InvalidOperationException) { }
            Check(JsonUtility.ToJson(s) == snapshot, "Recall or purchase bypassed ambush");
            Reject(s, 0);
            var win = Copy(s);
            Check(Resolve(win, RaidOutcome.Won) == 55 && win.lines[1].lost == 0 && win.lines[1].returning &&
                  win.PendingTruck < 0 && win.CanPlay(2), "Manual win");
            Reject(win, 1);
            var loss = Copy(s);
            int paid = Resolve(loss, RaidOutcome.Lost);
            Check(paid > 0 && paid < 55 && paid + loss.lines[1].lost == 55, "Loss conservation");
            var armored = Start(s.turn - 1, true);
            Check(armored != null && Resolve(armored, RaidOutcome.Lost) > paid, "Protection did not limit losses");
            var retry = Copy(s);
            int automatic = Resolve(s, RaidOutcome.Auto);
            Check(automatic + c.lost == 55 && automatic == Resolve(retry, RaidOutcome.Auto) &&
                  JsonUtility.ToJson(retry) == JsonUtility.ToJson(s), "Auto changed after reload");
        }

        static void ThreeAmbushes()
        {
            var s = Find("triple", turn =>
            {
                var state = Map(turn, 1);
                state.threat = 1; state.origin = 3; state.deadline = turn + 1;
                state.parts[1] = 150;
                for (int i = 0; i < 3; i++) Check(state.Dispatch(i, 1, 0), "Concurrent dispatch");
                Advance(state, 2);
                foreach (var c in state.lines) if (!c.pending) return null;
                return state;
            });
            Check(s.alloy == 300 && s.parts[1] == 50 && !s.CanPlay(1), "Pending cargo or threat");
            Reject(s, 2);
            string prefix = "AshenFront.AmbushChecks." + Guid.NewGuid().ToString("N");
            try
            {
                var store = new CampaignStore(prefix);
                int lost = 0;
                var outcomes = new[] { RaidOutcome.Won, RaidOutcome.Auto, RaidOutcome.Lost };
                for (int i = 0; i <= outcomes.Length; i++)
                {
                    store.Save(s);
                    var read = new CampaignStore(prefix).Load(s.team);
                    Check(read != null && JsonUtility.ToJson(read) == JsonUtility.ToJson(s), "Pending save changed after reload");
                    s = read;
                    if (i > 0) Reject(s, i - 1);
                    if (i == outcomes.Length) break;
                    Check(s.PendingTruck == i && !s.CanPlay(2), "Lost pending queue");
                    int cargo = s.lines[i].load;
                    Check(Resolve(s, outcomes[i]) + s.lines[i].lost == cargo, "Incorrect per-vehicle balance");
                    lost += s.lines[i].lost;
                }
                Check(s.PendingTruck == -1 && s.CanPlay(1) && s.alloy + lost == 415 && s.parts[1] == 50,
                      "Concurrent deliveries charged twice or skipped");
            }
            finally
            {
                for (int slot = 0; slot < 2; slot++) PlayerPrefs.DeleteKey($"{prefix}.1.{slot}");
                PlayerPrefs.Save();
            }
        }

        static void PartialUnload()
        {
            var s = Find("full depot", turn =>
            {
                var state = Map(turn, 1, 4);
                state.parts[1] = 110; state.parts[4] = 188;
                Check(state.Dispatch(1, 1, 4), "Local delivery");
                Advance(state, 2);
                return state.PendingTruck == 1 ? state : null;
            });
            var c = s.lines[1];
            Check(Resolve(s, RaidOutcome.Won) == 0 && s.parts[4] == 200 && c.delivered == 12 &&
                  c.load == 43 && !c.returning, "Partial delivery after raid");
            Advance(s, 2);
            Check(s.PendingTruck < 0 && c.load == 43 && c.delivered == 0, "Full depot lost cargo or triggered raid");
            s.parts[4] -= 43;
            Advance(s, 2);
            Check(s.parts[4] == 200 && c.load == 0 && c.delivered == 43 && c.returning && s.alloy == 300, "Offload balance");
        }

        static void FastReturn()
        {
            var s = Find("return and reload", turn =>
            {
                var state = Map(turn, 1, 3, 4);
                state.ore[4] = 180; // Supply the operation from region 4, not the foundry.
                state.parts[3] = 150;
                Check(state.UpgradeTruck(1, 0) && state.UpgradeTruck(1, 0) && state.Dispatch(1, 3, 0), "Fast truck");
                if (Advance(state, 6) != 55) return null;
                Advance(state, 6);
                return state.PendingTruck == 1 ? state : null;
            });
            var c = s.lines[1];
            Check(c.traceReturn && c.traceReloaded && c.traceStart == 2 && c.step == 0 && c.load == 55, "Return trace");
            s = Copy(s);
            c = s.lines[1];
            Check(Resolve(s, RaidOutcome.Won) == 0 && c.step == 1 && c.load == 55 && s.parts[3] == 70,
                  "Return distance was not deducted from the movement budget");
            int paid = Advance(s, 6);
            if (s.PendingTruck >= 0) paid += Resolve(s, RaidOutcome.Won);
            Check(paid == 55 && c.returning && s.parts[3] == 85, "Second trip was not settled exactly once");
        }

        static void LongRoute()
        {
            var s = Find("mid-route", turn =>
            {
                var state = Map(turn, 2, 5, 7, 9);
                state.parts[9] = 100;
                Check(state.Dispatch(1, 9, 0), "Long route");
                Advance(state, 1);
                if (state.PendingTruck >= 0) return null;
                Advance(state, 1);
                return state.PendingTruck == 1 ? state : null;
            });
            var c = s.lines[1];
            Check(c.step == 1 && c.traceStart == 1 && c.load == 55, "Mid-route interception");
            Check(Resolve(s, RaidOutcome.Won) == 0 && c.step == 2 && c.load == 55, "Mid-route resume");
            for (int step = 3; step <= 4; step++)
            {
                int paid = Advance(s, 1);
                if (s.PendingTruck >= 0) paid += Resolve(s, RaidOutcome.Won);
                Check(c.step == step && paid == (step == 4 ? 55 : 0), "Wrong arrival turn");
            }
            Advance(s, 1);
            Check(c.returning && c.traceReturn && c.traceStart == 4 && c.step == 3 && s.PendingTruck < 0,
                  "Empty return was attacked or skipped a node");
        }
    }
}
#endif
