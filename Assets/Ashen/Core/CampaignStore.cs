using System;
using System.IO;
using UnityEngine;

namespace Ashen
{
    public sealed class CampaignStore
    {
        [Serializable]
        sealed class Snapshot
        {
            public long revision;
            public CampaignState state;
        }

        readonly string prefix;
        public string Warning { get; private set; }

        public CampaignStore(string prefix = "AshenFront.Campaign.v1")
        {
            if (string.IsNullOrWhiteSpace(prefix) || prefix.IndexOf('\0') >= 0)
                throw new ArgumentException("Неверный префикс сохранений кампании.", nameof(prefix));
            this.prefix = prefix;
        }

        public CampaignState Load(int team)
        {
            Warning = null;
            var latest = Latest(team, out _, out bool recovered);
            if (recovered)
                Warning = $"Кампания восстановлена из резервной копии. Ход {latest.state.turn}.";
            return latest?.state;
        }

        public void Save(CampaignState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            state.Validate();
            int team = state.team;
            var previous = Latest(team, out int target, out _);
            // A purchase can change progress without advancing the turn.
            long revision = checked((previous?.revision ?? 0) + 1);
            string json = JsonUtility.ToJson(new Snapshot { revision = revision, state = state });
            string record = Hash128.Compute(json).ToString() + "\n" + json;

            // Seed both copies once. Subsequent writes leave the last good copy intact.
            PlayerPrefs.SetString(Key(team, target), record);
            if (previous == null) PlayerPrefs.SetString(Key(team, 1 - target), record);
            PlayerPrefs.Save();
            Warning = null;
        }

        string Key(int team, int slot) => $"{prefix}.{team}.{slot}";

        Snapshot Latest(int team, out int target, out bool recovered)
        {
            if (team < 0 || team > 1) throw new ArgumentOutOfRangeException(nameof(team));
            string first = Key(team, 0), second = Key(team, 1);
            target = 0;
            recovered = false;
            if (!PlayerPrefs.HasKey(first) && !PlayerPrefs.HasKey(second)) return null;

            var a = Read(first, team);
            var b = Read(second, team);
            if (a == null && b == null)
                throw new InvalidDataException("Обе копии кампании повреждены. Сохранения оставлены без изменений.");
            recovered = a == null || b == null;
            if (a == null || (b != null && b.revision > a.revision)) return b;
            target = 1;
            return a;
        }

        static Snapshot Read(string key, int team)
        {
            string record = PlayerPrefs.GetString(key, "");
            int split = record.IndexOf('\n');
            if (split <= 0) return null;
            string json = record.Substring(split + 1);
            if (Hash128.Compute(json).ToString() != record.Substring(0, split)) return null;
            try
            {
                var copy = JsonUtility.FromJson<Snapshot>(json);
                if (copy == null || copy.revision <= 0 || copy.state == null || copy.state.team != team)
                    return null;
                copy.state.Validate();
                return copy;
            }
            catch (ArgumentException) { return null; } // Invalid JSON
            catch (InvalidOperationException) { return null; } // Invalid campaign state
        }
    }
}
