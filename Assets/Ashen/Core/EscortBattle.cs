using System;
using Unity.Mathematics;

namespace Ashen
{
    public sealed partial class Match
    {
        public const int EscortDuration=36, RaidWaves=4, WaveSpacing=8;
        public const float TruckZ=-26;
        public int TruckModel {get;private set;}=-1;
        public bool Escorting=>TruckModel>=0;
        public int Wave {get;private set;}
        public float ShieldSeconds=>math.max(0,shieldEnd-TimePlayed);
        public float RepairSeconds=>math.max(0,repairEnd-TimePlayed);
        public static readonly int[] Cooldowns={8,12,15};
        readonly float[] available=new float[3];
        float shieldEnd,repairEnd,escortPower;
        public float Delay(int i)=>math.max(0,available[i]-TimePlayed);

        void DeployEscort(Freight truck)
        {
            if(!truck.pending||truck.load<=0)throw new InvalidOperationException("Нет каравана под ударом.");
            deployed=true;
            TruckModel=truck.model;
            DefenseTime=EscortDuration;
            var target=sides[0].Slots[0];
            target.Pos=new float2(0,TruckZ);
            target.Max=720+truck.Stat(3)*38;
            escortPower=1f+.035f*truck.Stat(2);
            sites[0]=new Structure{point=target.Pos,radius=2.2f};
            SpawnGroup(sides[0],1,sides[0].Race==0?3:4,new float2(0,TruckZ+4));
        }

        void TickEscort()
        {
            if(Wave>=RaidWaves||TimePlayed<Wave*WaveSpacing)return;
            var enemy=sides[1];
            float flank=Wave%2==0?2.8f:-2.8f;
            int amount=enemy.Race==0?5:7;
            SpawnGroup(enemy,0,amount,new float2(flank,TruckZ+13));
            if(Wave>=1)SpawnGroup(enemy,1,enemy.Race==0?2:3,new float2(-flank,TruckZ+14));
            if(Wave>=2)SpawnGroup(enemy,Wave==3?3:2,1,new float2(0,TruckZ+16));
            Wave++;
        }

        public bool GiveEscortOrder(int order)
        {
            if(!Escorting||Winner!=-1||order<0||order>=available.Length||Delay(order)>0)return false;
            var us=sides[0];
            var truck=us.Slots[0];
            switch(order)
            {
                case 0:
                    if(us.Alive>=rules.maxPerArmy)return false;
                    SpawnGroup(us,1,us.Race==0?2:3,new float2(0,TruckZ+3.4f));
                    break;
                case 1:
                    shieldEnd=TimePlayed+4;
                    break;
                case 2:
                    if(truck.Health>=1)return false;
                    truck.Health=math.min(1,truck.Health+.32f);
                    repairEnd=TimePlayed+1;
                    break;
            }
            available[order]=TimePlayed+Cooldowns[order];
            return true;
        }
    }
}
