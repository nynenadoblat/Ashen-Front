using System;
using UnityEngine;

namespace Ashen
{
    public sealed partial class CampaignState
    {
        // Two bits per class. Older campaigns start with the standard issue kit.
        [SerializeField] int ownedGear, activeGear;
        internal int ActiveGear => activeGear;
        public const int ArmourPercent = 8, WeaponPercent = 6;

        public static int GearClass(int kind) => kind switch
        {
            0 or 1 => 0,
            2 => 1,
            3 or 4 or 5 or Match.FlagshipKind => 2,
            _ => -1
        };

        static int GearBit(int group, int slot) =>
            (uint)group < 3 && (uint)slot < 2 ? 1 << (2 * group + slot) : 0;

        public int Gear(int group, int slot) => (activeGear & GearBit(group, slot)) == 0 ? 0 : 1;
        public bool HasGear(int group, int slot) => (ownedGear & GearBit(group, slot)) != 0;
        public int GearPrice(int group, int slot) => GearBit(group, slot) == 0 ? 0 : 35 + 10 * group + 5 * slot;

        public bool BuyGear(int group, int slot)
        {
            int bit = GearBit(group, slot);
            if (bit == 0 || PendingTruck >= 0 || HasGear(group, slot)) return false;
            int price = GearPrice(group, slot);
            if (alloy < price) return false;
            alloy -= price;
            ownedGear |= bit;
            activeGear |= bit;
            return true;
        }

        public bool SetGear(int group, int slot, int level)
        {
            if ((uint)level > 1 || PendingTruck >= 0 || !HasGear(group, slot) || Gear(group, slot) == level)
                return false;
            int bit = GearBit(group, slot);
            activeGear = level == 1 ? activeGear | bit : activeGear & ~bit;
            return true;
        }

        public void CheckGear()
        {
            if ((uint)ownedGear > 63 || (activeGear & ~ownedGear) != 0)
                throw new InvalidOperationException("Ошибка в снаряжении отряда.");
        }

        // Both the armory comparison and the simulation use the same base stats.
        internal static Profile Equipped(Profile unit, int kind, int mask, bool trained, int fieldTraining = 0)
        {
            int group = GearClass(kind);
            float health = kind < 3 ? 1 + .15f * fieldTraining + (trained ? .1f : 0) : 1;
            if ((mask & GearBit(group, 0)) != 0) health += ArmourPercent * .01f;
            unit.health *= health;
            if ((mask & GearBit(group, 1)) != 0) unit.power *= 1 + WeaponPercent * .01f;
            return unit;
        }

        public Profile PreviewGear(Profile unit, int kind, int slot, int level)
        {
            int bit = GearBit(GearClass(kind), slot);
            int mask = level == 1 ? activeGear | bit : activeGear & ~bit;
            return Equipped(unit, kind, mask, Learned(Training));
        }
    }
}
