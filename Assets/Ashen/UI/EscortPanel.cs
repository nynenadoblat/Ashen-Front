using UnityEngine;
using LabelText=TMPro.TextMeshProUGUI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        RectTransform escortRoot,handOver;
        LabelText escortTitle,escortTimer,escortWave,escortHealth,escortHint,delegateOdds;
        Gauge convoyLife;
        FrontGlyph escortPause;
        readonly FrontGlyph[] escortKeys=new FrontGlyph[3];
        readonly LabelText[] orderState=new LabelText[3];
        readonly Gauge[] orderCharge=new Gauge[3];
        static readonly string[] readyText={"Подкрепление","Защита на 4 с","+32% прочности"};
        int resumeEscort;

        void DrawEscort()
        {
            escortRoot=Fill(battle,"Escort");
            Fade(escortRoot,true,221,.94f);
            Fade(escortRoot,false,206,.85f);
            var header=Area(escortRoot,"ConvoyCondition",0,-94,778,157,.5f,1);
            InkShape(header,Insignia.Plate,Alpha(Well,.95f),Steel);
            escortTitle=Label(header,"",-212,37,323,53,34,Paper,true);
            escortTimer=Label(header,"",30,37,146,58,40,Amber,true);
            escortPause=Glyph(Key(header,"PauseConvoy",171,36,90,73,()=>{
                game.SetSpeed(game.Speed>0?0:1);RefreshEscort();
            }).rectTransform,Insignia.Pause,0,0,34,34,Paper);
            Label(Key(header,"HandOver",300,36,142,73,()=>{
                resumeEscort=game.Speed;game.SetSpeed(0);handOver.gameObject.SetActive(true);
            }).rectTransform,"АВТО",0,0,126,56,28,Paper,true);
            convoyLife=new Gauge(header,-80,-9,569,11);
            escortHealth=Label(header,"",300,-32,133,59,34,Sea,true);
            escortWave=Label(header,"",-80,-47,574,50,26,Paper,true);
            var deck=Area(escortRoot,"Response",0,84,778,138,.5f,0);
            escortHint=Label(deck,"",0,108,775,53,26,Paper,true);
            string[] titles={"РЕЗЕРВ","ЩИТ","РЕМОНТ"};
            Insignia[] symbols={Insignia.Infantry,Insignia.Armour,Insignia.Engineering};
            for(int i=0;i<3;i++)
            {
                int slot=i;
                var key=escortKeys[i]=Key(deck,"EscortOrder"+i,(i-1)*259,0,249,134,()=>{
                    game.EscortOrder(slot);
                    RefreshEscort();
                });
                var r=key.rectTransform;
                Glyph(r,symbols[i],-83,21,52,52,Sea);
                Label(r,titles[i],24,21,160,53,31,Paper,true);
                orderState[i]=Label(r,"",0,-23,222,43,24,Paper);
                orderCharge[i]=new Gauge(r,0,-54,211,6);
            }
            handOver=Fill(escortRoot,"DelegateBattle");
            InkShape(handOver,Insignia.Solid,Alpha(Ink,.8f)).raycastTarget=true;
            var box=Area(handOver,"DelegatePrompt",0,0,723,369);
            InkShape(box,Insignia.Plate,Well,Steel);
            Label(box,"ДОВЕРИТЬ БОЙ ОХРАНЕ?",0,113,682,70,39,Paper,true);
            delegateOdds=Label(box,"",0,40,687,57,27,Sea);
            Label(box,"Результат определят характеристики машины.",0,-12,682,45,25,Muted);
            var back=Key(box,"KeepDefending",-171,-106,319,90,()=>{
                handOver.gameObject.SetActive(false);game.SetSpeed(resumeEscort);
            });
            Label(back.rectTransform,"НАЗАД",0,0,297,65,29,Paper,true);
            var yes=Key(box,"ConfirmAuto",171,-106,319,90,()=>game.DelegateEscort());
            Paint(yes,Amber,Paper);
            Label(yes.rectTransform,"АВТОБОЙ",0,0,297,65,29,Ink,true);
        }

        void BeginEscort()
        {
            var c=War.lines[game.RaidVehicle];
            escortTitle.text=Freight.Titles[c.model].ToUpper()+"   /   "+c.load;
            delegateOdds.text=$"Шанс отбиться {c.RepelChance}%   /   Риск потери {c.AtRisk} ед.";
            handOver.gameObject.SetActive(false);
            RefreshEscort();
        }
        void RefreshEscort()
        {
            refreshTime=Time.unscaledTime+.075f;
            var m=game.Session;
            float life=game.Mine.Slots[0].Health;
            int left=Mathf.Max(0,Mathf.CeilToInt(m.DefenseTime-m.TimePlayed));
            escortTimer.SetText("00:{0:00}",left);
            escortHealth.SetText("{0}%",Mathf.Ceil(100*life));
            escortHealth.color=life<.34f?Ember:life<.65f?Amber:Sea;
            convoyLife.Fill(life,escortHealth.color);
            escortPause.Mark=game.Speed==0?Insignia.Play:Insignia.Pause;
            escortWave.SetText("Волна {0} из {1}   /   Охрана {2}   /   Враг {3}",
                Mathf.Max(m.Wave,1),Match.RaidWaves,game.Mine.Alive,game.Enemy.Alive);
            escortHint.text=game.Speed==0?"Пауза. Можно отдать команду.":
                m.ShieldSeconds>0?"Щит прикрывает машину и охрану":
                life<=.68f&&m.Delay(2)<=0?"Машина повреждена. Доступен ремонт.":
                m.Delay(0)<=0?"Вызовите резерв для защиты каравана":"Удержите машину до конца отсчёта";
            for(int i=0;i<3;i++)
            {
                float remaining=m.Delay(i);
                bool full=i==2&&life>=1;
                bool active=i==1&&m.ShieldSeconds>0;
                bool ready=remaining<=0&&!full;
                var color=active?Frost:ready?Sea:Steel;
                Paint(escortKeys[i],active?Hex(0x185757):ready?Slate:Well,color);
                orderState[i].color=active?Frost:ready?Paper:Muted;
                if(active)orderState[i].SetText("Активен   {0} с",Mathf.Ceil(m.ShieldSeconds));
                else if(remaining>0)orderState[i].SetText("Через   {0} с",Mathf.Ceil(remaining));
                else orderState[i].text=full?"Целая машина":readyText[i];
                orderCharge[i].Fill(1-remaining/Match.Cooldowns[i],ready?Sea:Muted);
            }
        }
    }
}
