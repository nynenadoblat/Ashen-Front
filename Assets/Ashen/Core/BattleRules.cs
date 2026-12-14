using System;
using UnityEngine;
namespace Ashen
{
    [Serializable]
    public struct Profile
    {
        public string role;
        public float health, power, range, period, speed, radius;
        public Profile(string role, float hp, float power, float range, float period, float speed, float radius)
        {
            this.role=role; health=hp; this.power=power; this.range=range;
            this.period=period; this.speed=speed; this.radius=radius;
        }
    }

    [CreateAssetMenu(menuName="Ashen Front/Параметры сражения")]
    public sealed class BattleRules : ScriptableObject
    {
        [Header("Арена и камера")]
        public int seed=24501;
        [Range(20,75)] public float tilt=55;
        [Range(10,80)] public float turn=45;
        [Range(40,300)] public int maxPerArmy=120;
        [Range(10,50)] public int ticksPerSecond=20;
        [Header("Добыча и захват")]
        [Min(0)] public int opening=145;
        [Min(1)] public int load=48;
        [Min(1)] public int bonusLoad=30;
        [Min(1)] public float collectionTime=3.5f;
        [Min(.1f)] public float truckSpeed=4;
        [Min(1)] public float captureTime=7;
        [Min(1)] public float captureRadius=6;
        [Header("Штаб, добыча, казармы, тяжёлые казармы, завод, наука, тяжёлый завод")]
        public int[] costs={130,145,115,185,245,140,420};
        public float[] build={7,9,5,8,11,7,15};
        public float[] hp={6200,820,1160,1340,1580,920,1780};
        [Tooltip("Резерв обороны. Бонус пехоте плавно растёт в глубине своего сектора.")]
        [Min(0)] public float homeAdvantage=2.1f;
        public float[] cycles={6,0,6.4f,8.6f,10,0,14};
        public int[] sisterCounts={4,3,2,1,1,0,1};
        public int[] orkCounts={6,3,3,2,1,0,1};
        [Range(.05f,.95f)] public float refund=.55f;
        [Range(.25f,2f)] public float upgradePrice=.70f;
        [Header("Исследования")]
        public int[] research={100,135,115,85,175};
        [Min(1)] public float studySeconds=13;
        [Header("Характеристики · Сёстры / Орки")]
        public Profile[] units={
            new Profile("Послушница",57,9,4.0f,1.05f,2.75f,.40f),
            new Profile("Стражница",76,14,5.0f,1.05f,2.85f,.44f),
            new Profile("Паладин Ордена",160,25,3.2f,1.15f,2.5f,.57f),
            new Profile("Серафим",230,34,6.3f,1.3f,3.5f,.85f),
            new Profile("Ковчег",415,60,7,1.65f,2.25f,1.12f),
            new Profile("Архангел",810,105,8.1f,2,2,1.32f),
            new Profile("Рубака",40,7,2.95f,1.05f,3.14f,.42f),
            new Profile("Громила",60,11,3.85f,1.04f,3,.47f),
            new Profile("Железнозуб",125,20,3.3f,1.22f,2.7f,.61f),
            new Profile("Ревун",185,30,5.65f,1.22f,3.9f,.82f),
            new Profile("Крушитель",350,53,6.6f,1.5f,2.5f,1.1f),
            new Profile("Исполин",685,98,7.5f,1.9f,2.25f,1.4f)
        };
        public void Validate()
        {
            if (units.Length!=12 || costs.Length!=7 || build.Length!=7 || hp.Length!=7 ||
                cycles.Length!=7 || sisterCounts.Length!=7 || orkCounts.Length!=7 || research.Length!=5 ||
                maxPerArmy<1 || ticksPerSecond<=0 || captureTime<=0 || truckSpeed<=0)
                throw new InvalidOperationException("Ashen Front · неверные параметры боя");
            for(int i=0;i<7;i++)
                if(costs[i]<=0 || build[i]<=0 || hp[i]<=0 || (i!=1 && i!=5 && (cycles[i]<=0 || sisterCounts[i]<=0 || orkCounts[i]<=0)))
                    throw new InvalidOperationException("Некорректный тип здания "+i);
            foreach(var p in units)
                if(p.health<=0 || p.speed<=0 || p.period<=0 || p.radius<=0 || p.range<=0 || p.range>14)
                    throw new InvalidOperationException("Неверный профиль "+p.role);
        }
    }
}
