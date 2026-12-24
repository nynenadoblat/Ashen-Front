using UnityEngine;
using TMProLabel = TMPro.TextMeshProUGUI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        static readonly string[] Stats={"Добыто феррита","Выпущено бойцов","Потери противника","Разрушено зданий"};
        readonly TMProLabel[,] amounts=new TMProLabel[2,4];
        readonly Gauge[] ratios=new Gauge[4];
        readonly TMProLabel[] factions=new TMProLabel[2];
        readonly FrontGlyph[] seals=new FrontGlyph[2];
        TMProLabel resultTitle, resultTime, tactics, delivery, confirmTitle, confirmText, confirmLabel;
        FrontGlyph again, warningIcon,keepKey;
        TMProLabel backCaption, nextCaption;
        int resumeSpeed;
        bool selling;

        void DrawResults()
        {
            InkShape(Fill(results,"Curtain"),Insignia.Solid,Alpha(Hex(0x060B0E),.62f)).raycastTarget=true;
            reportBody=Area(results,"Debrief",0,0,760,742);
            InkShape(reportBody,Insignia.Plate,Alpha(Well,.99f),Ochre);
            resultTitle=Label(reportBody,"",0,293,700,97,72,Amber,true);
            resultTime=Label(reportBody,"",0,226,650,35,25,Muted);
            Glyph(reportBody,Insignia.Rail,0,182,665,21,Ochre);
            for(int i=0;i<2;i++)
            {
                float x=i==0?-215:215;
                seals[i]=Glyph(reportBody,Crest(i),x,128,59,59,Amber);
                factions[i]=Label(reportBody,"",i==0?-195:195,75,320,35,24,Paper,true);
                for(int j=0;j<4;j++)
                    amounts[i,j]=Label(reportBody,"",x*1.22f,9-j*55,139,42,31,Paper,true);
            }
            for(int row=0;row<4;row++)
            {
                Label(reportBody,Stats[row],0,14-row*55,380,31,22,Muted);
                ratios[row]=new Gauge(reportBody,0,-8-row*55,308,5);
            }
            tactics=Label(reportBody,"",0,-218,675,38,24,Paper);
            delivery=Label(reportBody,"",0,-231,682,33,23,Sea,true);
            var back=Key(reportBody,"ChangeFaction",-191,-296,305,89,()=>game.Menu());
            backCaption=Label(back.rectTransform,"К ФРАКЦИЯМ",0,0,265,55,26,Paper,true);
            again=Key(reportBody,"Rematch",158,-296,372,89,()=>{
                if(game.War!=null)game.ShowMap();else StartMatch(game.Team);
            });
            nextCaption=Label(again.rectTransform,"ЕЩЁ БОЙ",0,0,330,64,30,Ink,true);
            keepKey=Key(reportBody,"ChooseGarrison",-23,-296,222,89,OpenGarrisonChoice);
            Paint(keepKey,Slate,Sea);
            Label(keepKey.rectTransform,"ГАРНИЗОН",0,0,208,61,26,Sea,true);
            DrawGarrisonChoice();
        }

        void RefreshResults()
        {
            resultTitle.text=game.Draw?"НИЧЬЯ":game.Won?"ПОБЕДА":"ПОРАЖЕНИЕ";
            resultTitle.color=game.Draw?Paper:game.Won?Amber:Ember;
            int s=Mathf.FloorToInt(game.TimePlayed);
            resultTime.SetText("ФЕРРИТОВАЯ ДОЛИНА     /     {0:00}:{1:00}",(float)(s/60),(float)(s%60));
            tactics.text="Стратегия противника · "+Opponents[game.Tactic];
            delivery.text=game.War==null?"":ShipmentSummary();
            tactics.rectTransform.anchoredPosition=new Vector2(0,delivery.text.Length==0?-218:-195);
            bool raid=game.War!=null&&War.PendingTruck>=0;
            bool keep=CanChooseGarrison;
            keepKey.gameObject.SetActive(keep);
            var exit=(RectTransform)backCaption.transform.parent;
            exit.anchoredPosition=new Vector2(keep?-244:-191,-296);
            exit.sizeDelta=new Vector2(keep?198:305,89);
            backCaption.rectTransform.sizeDelta=new Vector2(keep?181:265,55);
            backCaption.text=keep?"ФРАКЦИИ":"К ФРАКЦИЯМ";
            again.rectTransform.sizeDelta=new Vector2(keep?245:372,89);
            again.rectTransform.anchoredPosition=new Vector2(keep?221:158,-296);
            nextCaption.rectTransform.sizeDelta=new Vector2(keep?222:330,64);
            nextCaption.text=game.War==null?"ЕЩЁ БОЙ":raid?"К КАРАВАНУ":"НА КАРТУ";
            backCaption.transform.parent.gameObject.SetActive(!game.PendingSave);
            if(game.War!=null)
            {
                if(game.Won && game.Mission==CampaignState.Capital)resultTitle.text="ГЕФЕСТ ВАШ";
                resultTime.text=$"{CampaignState.Map[game.Mission].Name.ToUpper()}   /   {s/60:00}:{s%60:00}   /   +{game.Payment} СПЛАВА";
                tactics.text=game.PendingSave?game.SaveProblem:game.News.Length>0?game.News:
                    game.Won?"Регион захвачен. Поставки доступны.":"Наступление остановлено. Подготовьте следующий ход.";
                if(raid&&!game.PendingSave)tactics.text="Налёт на караван! Выберите способ защиты.";
            }
            for(int i=0;i<2;i++)
            {
                int side=i==0?game.Team:1-game.Team;
                seals[i].Mark=Crest(side);
                factions[i].text=(i==0?"ВЫ   /   ":"")+FactionNames[side];
                seals[i].color=factions[i].color=TeamColor[side];
            }
            Faction player=game.Mine, enemy=game.Enemy;
            Row(0,player.TotalOre,enemy.TotalOre);
            Row(1,player.Produced,enemy.Produced);
            Row(2,player.Kills,enemy.Kills);
            Row(3,player.Demolished,enemy.Demolished);
            Paint(again,Accent,Paper);
        }

        string ShipmentSummary()
        {
            int income=0,stored=0,lost=0,active=0,cut=0;
            foreach(var truck in War.lines)
            {
                if(truck.From<0)continue;
                active++;
                if(truck.Blocked(War))cut++;
                if(truck.To==0 && truck.Metal)income+=truck.delivered;
                else stored+=truck.delivered;
                lost+=truck.lost;
            }
            if(active==0)return "";
            string summary=$"Бой +{game.Payment-income}   /   Караваны +{income}";
            if(stored>0)summary+="   /   На склады +"+stored;
            if(lost>0)summary+="   /   Потери "+lost;
            if(cut>0)summary+="   /   Перекрыто "+cut;
            return summary;
        }

        void Row(int n,int a,int b)
        {
            amounts[0,n].SetText("{0}",a);
            amounts[1,n].SetText("{0}",b);
            ratios[n].Fill(a+b==0?0:a/(float)(a+b),Accent);
        }

        void DrawConfirmation()
        {
            InkShape(Fill(popup,"Backdrop"),Insignia.Solid,Alpha(Ink,.72f)).raycastTarget=true;
            var panel=Area(popup,"Prompt",0,0,721,382);
            InkShape(panel,Insignia.Plate,Well,Steel).raycastTarget=true;
            warningIcon=Glyph(panel,Insignia.Menu,0,122,58,58,Ember);
            confirmTitle=Label(panel,"",0,54,662,63,39,Paper,true);
            confirmText=Label(panel,"",0,-11,646,55,28,Muted);
            var cancel=Key(panel,"Cancel",-169,-107,321,91,()=>Continue(false));
            Label(cancel.rectTransform,"ОТМЕНА",0,0,288,57,29,Paper,true);
            var confirm=Key(panel,"Accept",169,-107,321,91,()=>Continue(true));
            Paint(confirm,Ember,Paper);
            confirmLabel=Label(confirm.rectTransform,"",0,0,290,57,29,Ink,true);
        }

        void Confirm(bool demolish)
        {
            if (demolish && game.Selected<=0) return;
            resumeSpeed=game.Speed;
            selling=demolish;
            game.SetSpeed(0);
            if (selling)
            {
                warningIcon.Mark=Insignia.Headquarters+game.Mine.Slots[game.Selected].Kind;
                confirmTitle.text="СНЕСТИ ЗДАНИЕ?";
                confirmText.SetText("Вы получите {0} ед. феррита.",game.Refund(game.Selected));
                confirmLabel.text="СНЕСТИ";
            }
            else
            {
                warningIcon.Mark=Insignia.Menu;
                confirmTitle.text=game.War==null?"ВЕРНУТЬСЯ В МЕНЮ?":"ОТСТУПИТЬ?";
                confirmText.text=game.War==null?"Текущий бой завершится без сохранения.":
                    game.Defending?"Потеряете регион и потратите ход.":War.CaravansUnlocked?"Ход будет потрачен. Караваны останутся на месте.":"Отступление займёт один ход.";
                confirmLabel.text=game.War==null?"ВЫЙТИ":"ОТСТУПИТЬ";
            }
            popup.gameObject.SetActive(true);
        }

        void Continue(bool accept)
        {
            popup.gameObject.SetActive(false);
            if (accept && !selling)
            {
                game.Menu();
                return;
            }
            if (accept) game.Sell();
            game.SetSpeed(resumeSpeed);
            refreshTime=0;
        }
    }
}
