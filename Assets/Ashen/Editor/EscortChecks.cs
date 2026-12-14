#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;

namespace Ashen
{
    public static class EscortChecks
    {
        [MenuItem("Ashen Front/Проверить маршруты и оборону караванов")]
        static void Menu()
        {
            string result=RouteChecks.Run()+"\n"+AmbushChecks.Run()+"\n"+Run();
            if(result.Contains("FAIL"))Debug.LogError(result);else Debug.Log(result);
        }
        static void Check(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(message);
        }
        public static string Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return "FAIL | Run in Edit Mode.";
            var rules=ScriptableObject.CreateInstance<BattleRules>();
            try
            {
                float lowest=1;
                for(int team=0;team<2;team++)
                for(int model=0;model<3;model++)
                for(int control=0;control<2;control++)
                {
                    var truck=new Freight(model){load=25,path=new[]{1,0},pending=true,remaining=1,raids=1};
                    using var fight=new Match(rules,team,0,truck);
                    Check(fight.Escorting&&fight.TruckModel==model,"Vehicle deployment");
                    Check(!fight.GiveEscortOrder(2)&&!fight.Order(fight.sides[0],1,2),"Initial repair or construction");
                    int ticks=0;
                    while(fight.Winner==-1 && ticks++<rules.ticksPerSecond*(Match.EscortDuration+1))
                    {
                        if(control!=0)
                        {
                            if(fight.GiveEscortOrder(0))Check(!fight.GiveEscortOrder(0),"Reserve cooldown");
                            if(fight.TimePlayed>=1)fight.GiveEscortOrder(1);
                            if(fight.sides[0].Slots[0].Health<.7f)fight.GiveEscortOrder(2);
                        }
                        fight.Tick();
                    }
                    Check(fight.Winner==(control==0?1:0),$"Balance team={team} model={model} manual={control}");
                    Check(!fight.GiveEscortOrder(0)&&truck.load==25&&truck.pending,"Early settlement or late orders");
                    if(control==0)continue;
                    Check(fight.Wave==Match.RaidWaves&&fight.TimePlayed>=Match.EscortDuration,"Incomplete mission");
                    lowest=Math.Min(lowest,fight.sides[0].Slots[0].Health);
                }
                return $"PASS | Escort | 12 battles, 2 factions, 3 transports, orders vs idle, min survivor {lowest:P0}";
            }
            catch(Exception e){return "FAIL | Escort | "+e;}
            finally{UnityEngine.Object.DestroyImmediate(rules);}
        }
    }
}
#endif
