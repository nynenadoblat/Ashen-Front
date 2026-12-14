#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace Ashen
{
    public static class CampaignStoreChecks
    {
        public static string Run()
        {
            string prefix = "AshenFront.StoreChecks." + Guid.NewGuid().ToString("N");
            var timer = Stopwatch.StartNew();
            try
            {
                int bytes;
                try { bytes = Exercise(prefix); }
                finally
                {
                    for (int team = 0; team < 2; team++)
                        for (int slot = 0; slot < 2; slot++)
                            PlayerPrefs.DeleteKey($"{prefix}.{team}.{slot}");
                    PlayerPrefs.Save();
                }
                return $"PASS | CampaignStore | 2 factions, rotation, recovery, invalid data | {bytes} B/copy | {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception ex) { return $"FAIL | CampaignStore | {ex}"; }
        }

        static int Exercise(string prefix)
        {
            string a = prefix + ".0.0", b = prefix + ".0.1", other = prefix + ".1.0";
            var store = new CampaignStore(prefix);
            Expect<ArgumentException>(() => new CampaignStore(" "));
            Expect<ArgumentOutOfRangeException>(() => store.Load(-1));
            Expect<ArgumentOutOfRangeException>(() => store.Load(2));
            Expect<ArgumentNullException>(() => store.Save(null));
            Expect<InvalidOperationException>(() => store.Save(new CampaignState(0) { alloy = -1 }));
            Check(store.Load(0) == null && store.Load(1) == null && store.Warning == null, "Empty slots");
            Check(!PlayerPrefs.HasKey(a) && !PlayerPrefs.HasKey(b), "Reads must not write");

            var state = new CampaignState(0);
            store.Save(state);
            string original = PlayerPrefs.GetString(a);
            Check(original.Length > 0 && original == PlayerPrefs.GetString(b), "Initial redundancy");
            Check(store.Load(1) == null, "Independent factions");
            store.Save(new CampaignState(1) { alloy = 59 });
            state.alloy = 43;
            store.Save(state);
            Check(PlayerPrefs.GetString(a) == original, "Preserve first save");
            string backup = PlayerPrefs.GetString(b);
            state.alloy = 8273;
            store.Save(state);
            Check(PlayerPrefs.GetString(b) == backup, "Preserve second save");

            store = new CampaignStore(prefix);
            var loaded = store.Load(0);
            Check(JsonUtility.ToJson(loaded) == JsonUtility.ToJson(state) && store.Warning == null, "Round trip");
            Check(store.Load(1).alloy == 59, "Other faction after reload");
            string latest = PlayerPrefs.GetString(a);
            PlayerPrefs.SetString(a, latest.Replace("8273", "9273"));
            Check(store.Load(0).alloy == 43 && !string.IsNullOrEmpty(store.Warning), "Checksum recovery");
            string invalid = latest.Substring(latest.IndexOf('\n') + 1).Replace("8273", "-1");
            PlayerPrefs.SetString(a, Hash128.Compute(invalid).ToString() + "\n" + invalid);
            Check(store.Load(0).alloy == 43 && store.Warning != null, "State validation on read");
            Check(store.Load(1).alloy == 59 && store.Warning == null, "Warning scope");

            store.Save(state);
            Check(PlayerPrefs.GetString(b) == backup, "Repair overwrote good copy");
            Check(store.Load(0).alloy == state.alloy && store.Warning == null, "Repaired rotation");
            PlayerPrefs.DeleteKey(b);
            Check(store.Load(0).alloy == state.alloy && store.Warning != null, "Missing copy");
            PlayerPrefs.SetString(b, PlayerPrefs.GetString(other));
            Check(store.Load(0).alloy == state.alloy && store.Warning != null, "Wrong faction");
            PlayerPrefs.SetString(a, "broken");
            Expect<InvalidDataException>(() => store.Load(0));
            Expect<InvalidDataException>(() => store.Save(state));
            Check(PlayerPrefs.GetString(a) == "broken" && PlayerPrefs.GetString(b) == PlayerPrefs.GetString(other),
                "Unrecoverable data was overwritten");
            Check(store.Load(1).alloy == 59, "Corruption leaked to another faction");
            return Encoding.UTF8.GetByteCount(latest);
        }

        static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }

        static void Expect<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name}");
        }
    }
}
#endif
