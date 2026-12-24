using System;
using System.IO;
using UnityEngine;

namespace Ashen
{
    public sealed partial class FrontGame
    {
        int gameLayers;
        CampaignStore saves=new CampaignStore();
        public CampaignState War {get; private set;}
        public int Mission {get; private set;}=-1;
        public bool Defending {get; private set;}
        public int Payment {get; private set;}
        public string News {get; private set;}
        public string SaveProblem {get; private set;}
        public bool PendingSave {get; private set;}
        public int LastRegion {get; private set;}=-1;
        public bool Escorting=>Phase==1 && session.Escorting;
        public int RaidVehicle {get;private set;}=-1;

        // Previewing the map never writes an empty save.
        public bool OpenCampaign(int team)
        {
            if(Phase!=0)return false;
            try
            {
                War=saves.Load(team)??CampaignState.NewCampaign(team);
                SaveProblem=saves.Warning;
            }
            catch(Exception e) when(e is InvalidDataException || e is PlayerPrefsException)
            {
                SaveProblem=e.Message;return false;
            }
            PendingSave=false;
            Team=team; LastRegion=RaidVehicle=-1;News="";
            ShowMap();
            return true;
        }

        public bool SaveChanges()
        {
            try
            {
                saves.Save(War);
                PendingSave=false;SaveProblem=null;
                return true;
            }
            catch(Exception e) when(e is InvalidDataException || e is PlayerPrefsException || e is IOException)
            {
                PendingSave=true;SaveProblem="Сбой записи. Повторите сохранение перед выходом.";
                Debug.LogError("Ashen Front · "+e.Message);
                return false;
            }
        }
        public void ShowMap()
        {
            if(War==null||Phase==1)return;
            Phase=3;Mission=-1;Defending=false;Selected=-1;Speed=1;
            lens.cullingMask=0;
            audioFx.Cue(0);
        }
        public void RestartCampaign()
        {
            if(Phase!=3||War.PendingTruck>=0||!War.Owns(CampaignState.Capital))return;
            War=CampaignState.NewCampaign(Team);LastRegion=-1;News="";
            SaveChanges();
        }
        public bool SupplyTurn(bool exchange)
        {
            if(Phase!=3||War==null||PendingSave&&!SaveChanges())return false;
            if(!War.AdvanceSupply(exchange))return false;
            RaidVehicle=-1;
            Payment=0;
            News="";
            SaveChanges();
            return true;
        }
        public void Operation(int index)
        {
            if(Phase!=3||!War.CanPlay(index)||(PendingSave&&!SaveChanges()))return;
            var region=CampaignState.Map[index];
            RaidVehicle=-1;
            Mission=index;Defending=War.threat==index;Payment=0;News="";
            Launch(Team,War.EnemyPlan(index),Rules.seed+region.Seed,region.Biome);
        }
        void Settle(bool withdrew)
        {
            LastRegion=Mission;
            Payment=War.Finish(Mission,!withdrew&&Won,Mine,withdrew,out string report);
            News=report;
            SaveChanges();
        }
        public bool DefendConvoy(int vehicle,bool automatic)
        {
            if(Phase!=3||vehicle<0||vehicle!=War.PendingTruck||(PendingSave&&!SaveChanges()))return false;
            RaidVehicle=vehicle;
            var truck=War.lines[vehicle];
            if(automatic)FinishRaid(RaidOutcome.Auto);
            else
            {
                var region=CampaignState.Map[truck.path[truck.step+1]];
                Launch(Team,0,Rules.seed+region.Seed,region.Biome,truck);
            }
            return true;
        }
        public void EscortOrder(int order)
        {
            if(Escorting&&session.GiveEscortOrder(order))audioFx.Cue(order==2?2:1);
        }
        public void DelegateEscort()
        {
            if(!Escorting)return;
            FinishRaid(RaidOutcome.Auto);
        }
        void FinishRaid(RaidOutcome outcome)
        {
            Payment=War.ResolveRaid(RaidVehicle,outcome);
            var line=War.lines[RaidVehicle];
            News=line.lost==0?"Налёт отбит":"Охрана отступила";
            SaveChanges();
            if(Phase==1)
            {
                Phase=2;
                ShowMap();
            }
            audioFx.Cue(line.lost==0?5:6);
        }
        void Withdraw()
        {
            Phase=2;
            Settle(true);
            ShowMap();
        }
#if UNITY_EDITOR
        // Allows Editor smoke tests to use a disposable, isolated PlayerPrefs prefix.
        public void UseTestSlot(string prefix)
        {
            if(Phase!=0 || !prefix.StartsWith("AshenFront.PlayCheck.",StringComparison.Ordinal))
                throw new InvalidOperationException("Проверочный профиль доступен только в меню.");
            saves=new CampaignStore(prefix);
        }
#endif
    }
}
