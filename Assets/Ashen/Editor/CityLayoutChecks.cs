#if UNITY_EDITOR
using System;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Ashen
{
    public static class CityLayoutChecks
    {
        [MenuItem("Ashen Front/Проверить планировку Причала")]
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
                for (int team = 0; team < 2; team++)
                {
                    Legacy(team);
                    KeepAccess(team);
                    Purchase(team);
                    ExpandAndMove(team);
                }
                return $"PASS | CityLayout | 2 factions, legacy JSON, placement, raid lock, 6 expansions, relocation, 8 roads and parking, reload | {timer.ElapsedMilliseconds} ms";
            }
            catch (Exception e) { return $"FAIL | CityLayout | {e}"; }
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static void KeepAccess(int team)
        {
            var s=CampaignState.NewCampaign(team);
            // The wall and the lab close three sides of the NW corner. A
            // barracks at (-5,14) fits physically but would cut off the HQ.
            Check(s.PlaceBuilding(1,new Vector2Int(-14,5))&&s.PlaceBuilding(0,new Vector2Int(-14,14)),
                "Corner setup");
            string before=JsonUtility.ToJson(s);
            Check(!s.PlaceBuilding(3,new Vector2Int(-5,14))&&JsonUtility.ToJson(s)==before,
                "Relocation isolated the HQ");
            Check(s.ExpandCity(0)&&s.PlaceBuilding(3,new Vector2Int(-5,14)),
                "New access road was not discovered after expanding");
            CheckRoads(new CityRoads(),s);
        }

        // A campaign from before free placement. JsonUtility is the same serializer
        // used by CampaignStore, but no PlayerPrefs keys are read or written here.
        [Serializable]
        sealed class LegacyCampaign
        {
            public int team, turn = 7, alloy = 470, held = 3, claimed = 3;
            public int threat = -1, origin = -1, deadline = 0, peaceUntil = 8;
            public int labRank = 1, drills = 2, orbital = 1, storage = 2;
            public int[] upgrades = { 2, 3, 1, 2 }, garrison = new int[11], ore = new int[11], parts = new int[11];
            public Freight[] lines = { new Freight(0), new Freight(1), new Freight(2) };
        }

        static void Legacy(int team)
        {
            var old = new LegacyCampaign { team = team };
            var s = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(old));
            s.Validate();
            Check(s.team == team && s.turn == old.turn && s.alloy == old.alloy && s.BuiltMask == 255,
                "Legacy campaign changed");
            int[] levels = { 4, 2, 2, 3, 1, 2, 1, 2 };
            for (int id = 0; id < levels.Length; id++)
                Check(s.FacilityLevel(id) == levels[id], $"Legacy level {id}");
            CheckRoads(new CityRoads(), Reload(s));
        }

        static CampaignState Reload(CampaignState s)
        {
            var copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(s));
            copy.Validate();
            Check(copy.team == s.team && copy.turn == s.turn && copy.alloy == s.alloy &&
                  copy.BuiltMask == s.BuiltMask && copy.CityBounds.Equals(s.CityBounds), "City changed after reload");
            for (int id = 0; id < 8; id++)
            {
                if ((s.BuiltMask & (1 << id)) == 0) continue;
                Check(copy.CityPosition(id) == s.CityPosition(id) && copy.FacilityLevel(id) == s.FacilityLevel(id),
                    $"Site {id} changed after reload");
            }
            return copy;
        }

        static int Distance(Vector2Int a, Vector2Int b) =>
            Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));

        // Find a legal position using the game rules, independent of initial coordinates.
        static Vector2Int PlaceAway(CampaignState s, int id, RectInt? outside = null)
        {
            var bounds = s.CityBounds;
            var from = s.CityPosition(id);
            for (int y = bounds.yMin + 5; y < bounds.yMax - 4; y++)
            for (int x = bounds.xMin + 5; x < bounds.xMax - 4; x++)
            {
                var p = new Vector2Int(x, y);
                if (outside.HasValue && outside.Value.Contains(p)) continue;
                if (Distance(from, p) > 10 && s.PlaceBuilding(id, p))
                {
                    Check(s.CityPosition(id) == p, $"Placement {id} did not use {p}");
                    return p;
                }
            }
            throw new InvalidOperationException($"No free position for {id} inside {bounds}");
        }

        static void Purchase(int team)
        {
            const int id = 7;
            var s = CampaignState.NewCampaign(team);
            Check(s.BuiltMask == ((1 << 0) | (1 << 1) | (1 << 3)), "Starter buildings");
            var roads = new CityRoads();
            CheckRoads(roads, s);
            int price = s.BuildCost(id);
            s.alloy = price;
            var p = PlaceAway(Reload(s), id);
            s.alloy--;
            string before = JsonUtility.ToJson(s);
            Check(!s.PlaceBuilding(id,p) && JsonUtility.ToJson(s) == before, "Unfunded construction");
            s.alloy++;
            Check(s.PlaceBuilding(id,p) && s.alloy == 0 && s.FacilityLevel(id) == 1 &&
                  s.CityPosition(id) == p && s.turn == 1, "Purchase price or placement");
            s = Reload(s);
            s.alloy = 500;
            Check(s.Build(id) && s.FacilityLevel(id) == 2 && s.CityPosition(id) == p, "Upgrade moved the building");
            CheckRoads(roads, s);

            var next = PlaceAway(Reload(s), id);
            s.held=s.claimed=3;
            Check(s.Dispatch(0,1,0), "Raid setup");
            s.Finish(2,false,null,false,out _);
            Check(s.PendingTruck == 0, "Expected first-turn raid");
            before = JsonUtility.ToJson(s);
            Check(!s.PlaceBuilding(id,next) && !s.ExpandCity(0) && JsonUtility.ToJson(s) == before,
                "City changed during raid");
            s.ResolveRaid(0, RaidOutcome.Won);
            Check(s.PlaceBuilding(id,next), "Still locked after raid");
            CheckRoads(roads, Reload(s));
        }

        static void ExpandAndMove(int team)
        {
            var s = CampaignState.NewCampaign(team);
            var original = s.CityBounds;
            Check(original.xMin == -19 && original.yMin == -19 && original.xMax == 19 && original.yMax == 19,
                "Initial perimeter");
            s.alloy = 14;
            Check(!s.ExpandCity(2) && s.alloy == 14 && original.Equals(s.CityBounds), "Unfunded expansion");
            s.alloy = 1000;
            for (int id = 0; id < 8; id++)
                if (s.FacilityLevel(id) == 0) Check(s.Build(id), $"Default construction {id}");
            Check(s.BuiltMask == 255, "Missing building");
            var roads = new CityRoads();
            CheckRoads(roads, s);
            string before = JsonUtility.ToJson(s);
            var occupied = s.CityPosition(0);
            Check(!s.PlaceBuilding(3,occupied) && !s.PlaceBuilding(3,occupied + Vector2Int.right) &&
                  !s.PlaceBuilding(3,new Vector2Int(original.xMax + 1,0)) &&
                  !s.PlaceBuilding(3,new Vector2Int(0,original.yMin - 1)) &&
                  !s.PlaceBuilding(-1,occupied) && !s.PlaceBuilding(8,occupied) &&
                  !s.ExpandCity(-1) && !s.ExpandCity(4) && before == JsonUtility.ToJson(s),
                "Invalid placement or expansion changed the campaign");

            for (int direction = 0; direction < 4; direction++)
            {
                int steps = direction % 2 == 0 ? 2 : 1;
                for (int i = 0; i < steps; i++)
                {
                    int cash = s.alloy;
                    var expected = s.CityBounds;
                    switch (direction)
                    {
                        case 0: expected.yMax += 9; break;
                        case 1: expected.xMax += 9; break;
                        case 2: expected.yMin -= 9; break;
                        case 3: expected.xMin -= 9; break;
                    }
                    Check(s.ExpandCity(direction) && expected.Equals(s.CityBounds) && s.alloy == cash-15 &&
                          s.CityPosition(0) == occupied && s.turn == 1, $"Expansion {direction}/{i}");
                    CheckRoads(roads, s);
                }
                before = JsonUtility.ToJson(s);
                Check(!s.ExpandCity(direction) && before == JsonUtility.ToJson(s), $"Expansion limit {direction}");
            }

            int wallet = s.alloy, level = s.FacilityLevel(3);
            var newSite = PlaceAway(s,3,original);
            Check(s.alloy == wallet && s.FacilityLevel(3) == level && s.turn == 1, "Relocation changed costs or level");
            CheckRoads(roads, s);
            s = Reload(s);
            Check(s.CityPosition(3) == newSite, "Relocated building reset");
            CheckRoads(new CityRoads(), s);
        }

        static void CheckRoads(CityRoads roads, CampaignState s)
        {
            s.Validate();
            var bounds = s.CityBounds;
            var centers = new Vector2Int[8];
            for (int id = 0; id < 8; id++) centers[id] = s.CityPosition(id);
            Check(roads.Plan(bounds, centers, s.BuiltMask), "Unreachable building or parking lot");
            var gate = new Vector2Int(2,bounds.yMin+2);
            for (int id = 0; id <= 8; id++)
            {
                if (id < 8 && (s.BuiltMask & (1 << id)) == 0) continue;
                var path = roads.Path(id);
                Check(path != null && path.Count > 0 && path[0] == gate, $"Road {id} missed gate {gate}");
                var end = path[path.Count-1];
                Check(id == 8 ? end == new Vector2Int(-13,-14) : Distance(end, centers[id]) == 5,
                    $"Road {id} ended at {end}");
                for (int i = 0; i < path.Count; i++)
                {
                    var p = path[i];
                    Check(bounds.Contains(p), $"Road {id} outside perimeter at {p}");
                    if (i > 0 && (p-path[i-1]).sqrMagnitude != 1)
                        throw new InvalidOperationException($"Road {id} interrupted at {p}");
                    for (int j = 0; j < centers.Length; j++)
                        if ((s.BuiltMask & (1 << j)) != 0 && Distance(centers[j],p)<5)
                            throw new InvalidOperationException($"Road {id} crosses building {j}");
                }
            }
        }
    }
}
#endif
