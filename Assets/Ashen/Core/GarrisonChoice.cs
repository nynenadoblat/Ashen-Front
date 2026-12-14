namespace Ashen
{
    public sealed partial class CampaignState
    {
        // Selection bits use actual plot numbers. Plot 0 is always the headquarters.
        public static int GarrisonCandidates(Faction army)
        {
            int mask=0;
            for(int i=1;i<=8;i++)
            {
                var b=army.Slots[i];
                if(b.Kind>=1&&b.Kind<=6&&!b.Busy&&b.Health>0)mask|=1<<i;
            }
            return mask;
        }

        public static int GarrisonCount(int mask)
        {
            int count=0;
            for(int bits=mask&0x1FE;bits!=0;bits&=bits-1)count++;
            return count;
        }

        public int GarrisonSlots(int region)
        {
            int packed=garrison[region];
            return packed==0?0:(1<<((packed>>4)&15))|(packed>255?1<<(packed>>12):0);
        }

        // Keep the original save format and order even if the player clicked in reverse.
        static int PackedGarrison(Faction army,int mask)
        {
            int pair=0;
            for(int i=1;i<=8&&pair<256;i++)
                if((mask&(1<<i))!=0)pair=(pair<<8)|(i<<4)|army.Slots[i].Kind;
            return pair;
        }

        public bool CanChoosePair(int region,Match battle)
        {
            if(region<=0||!Owns(region)||battle==null||battle.DeployedRegion!=region||battle.Winner!=0||
               battle.Escorting||battle.DefenseTime>0||battle.sides[0].Race!=team)return false;
            var army=battle.sides[0];
            int eligible=GarrisonCandidates(army);
            int previous=GarrisonSlots(region);
            return GarrisonCount(eligible)>2&&GarrisonCount(previous)==2&&
                   (eligible&previous)==previous&&PackedGarrison(army,previous)==garrison[region];
        }

        // The report owns the commit. A cancelled choice, invalid selection or stale
        // battle must not change a save, spend a turn or settle the operation again.
        public bool TryGarrisonPair(int region,Match battle,int selection,out int packed)
        {
            packed=0;
            if(!CanChoosePair(region,battle)||GarrisonCount(selection)!=2)return false;
            var army=battle.sides[0];
            if((selection&~GarrisonCandidates(army))!=0)return false;
            packed=PackedGarrison(army,selection);
            return true;
        }
    }
}
