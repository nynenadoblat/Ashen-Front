using UnityEngine;
using LabelText=TMPro.TextMeshProUGUI;
using UI=UnityEngine.UI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        RectTransform raidLayer,raidCard,raidOptions,raidContinue,raidSkip,replayKey;
        FrontGlyph raidBadge;
        UI.RawImage raidPortrait;
        LabelText raidHeader,raidLine,raidCargo,raidDetail,raidNote,raidAction,raidOdds;
        bool awaitingStop,showingOutcome;
        int displayedTruck;

        void DrawRaidChoice()
        {
            // This control replays only the last recorded travel. It never advances the clock.
            var replay=Key(activity,"ReplayConvoys",282,0,194,57,ReplayConvoys);
            replayKey=replay.rectTransform;
            Glyph(replayKey,Insignia.Play,-67,0,27,27,Sea);
            Label(replayKey,"РЕЙСЫ",19,0,141,45,25,Sea,true);

            raidLayer=Fill(atlas,"ConvoyEvent");
            var curtain=Fill(raidLayer,"BlockMap");
            curtain.sizeDelta=new Vector2(2000,2000);
            InkShape(curtain,Insignia.Solid,Color.clear).raycastTarget=true;
            raidSkip=Key(raidLayer,"SkipTransit",0,107,674,96,RevealAmbush).rectTransform;
            Label(raidSkip,"НАЛЁТ НА КАРАВАН    /    К ЗАЩИТЕ",0,0,629,68,29,Ember,true);
            raidSkip.anchorMin=raidSkip.anchorMax=new Vector2(.5f,0);
            raidCard=Area(raidLayer,"RaidDetails",0,0,738,734);
            var shade=Fill(raidCard,"Dim");
            shade.sizeDelta=new Vector2(2600,2600);
            InkShape(shade,Insignia.Solid,Alpha(Ink,.76f));
            Glyph(raidCard,Insignia.Plate,0,0,738,734,Well,Steel);
            raidBadge=Glyph(raidCard,Insignia.Target,0,306,69,69,Ember);
            raidHeader=Label(raidCard,"",0,233,695,79,48,Ember,true);
            raidLine=Label(raidCard,"",0,172,685,50,30,Paper,true);
            raidPortrait=Rover(raidCard,0,0,55,357);
            raidCargo=Label(raidCard,"",0,-55,686,52,30,Paper,true);
            Line(raidCard,0,-91,640,2,Steel);
            raidDetail=Label(raidCard,"",0,-130,686,48,27,Paper);
            raidNote=Label(raidCard,"",0,-180,686,48,25,Muted);
            raidOptions=Area(raidCard,"DefenseChoice",0,-276,687,120);
            var manual=Key(raidOptions,"DefendConvoy",-174,0,333,117,()=>ChooseDefense(false));
            Paint(manual,Amber,Paper);
            Label(manual.rectTransform,"ЗАЩИЩАТЬ",0,20,305,53,32,Ink,true);
            Label(manual.rectTransform,"Лично   /   "+Match.EscortDuration+" с",0,-25,300,41,24,Ink);
            var auto=Key(raidOptions,"AutoConvoy",174,0,333,117,()=>ChooseDefense(true));
            Label(auto.rectTransform,"АВТОБОЙ",0,20,299,53,32,Paper,true);
            raidOdds=Label(auto.rectTransform,"",0,-25,304,41,24,Sea);
            var done=Key(raidCard,"ContinueConvoy",0,-276,660,103,ContinueRoute);
            Paint(done,Amber,Paper);
            raidContinue=done.rectTransform;
            raidAction=Label(raidContinue,"",0,0,628,70,31,Ink,true);
        }

        void ArrangeReplay()
        {
            bool trace=false;
            foreach(var truck in War.lines)trace|=truck.hasTrace;
            bool canReplay=!supplyView&&trace && (page==0||page==1&&!garage) && game.SaveProblem==null;
            replayKey.gameObject.SetActive(canReplay);
            mapStatus.rectTransform.sizeDelta=new Vector2(canReplay?554:740,53);
            mapStatus.rectTransform.anchoredPosition=new Vector2(canReplay?-98:0,0);
        }
        void OnConvoyReturn()
        {
            raidLayer.gameObject.SetActive(false);
            awaitingStop=false;
            if(game.RaidVehicle>=0)PresentRaid(game.RaidVehicle,true);
            else PlayTravel();
        }
        void PlayTravel()
        {
            ReplayConvoys();
            awaitingStop=War.PendingTruck>=0;
            raidLayer.gameObject.SetActive(awaitingStop);
            raidCard.gameObject.SetActive(false);
            raidSkip.gameObject.SetActive(awaitingStop);
        }
        void UpdateConvoyMap()
        {
            if(bodyMap.gameObject.activeInHierarchy)TickConvoys();
            if(awaitingStop && ConvoySecondsRemaining<=0)RevealAmbush();
        }
        void RevealAmbush()
        {
            if(!awaitingStop)return;
            awaitingStop=false;
            PresentRaid(War.PendingTruck,false);
        }
        void PresentRaid(int id,bool finished)
        {
            displayedTruck=truckId=id;
            showingOutcome=finished;
            var c=War.lines[id];
            raidLayer.gameObject.SetActive(true);
            raidCard.gameObject.SetActive(true);
            raidSkip.gameObject.SetActive(false);
            raidOptions.gameObject.SetActive(!finished);
            raidContinue.gameObject.SetActive(finished);
            bool safe=finished && c.lost==0;
            raidBadge.Mark=safe?Insignia.Check:Insignia.Target;
            raidBadge.color=raidHeader.color=safe?Sea:Ember;
            raidHeader.text=finished?(safe?"НАЛЁТ ОТБИТ":"ЧАСТЬ ГРУЗА ПОТЕРЯНА"):"НАЛЁТ НА КАРАВАН";
            if(finished&&c.lost>0&&c.load+c.delivered==0)raidHeader.text="ГРУЗ ПОТЕРЯН";
            raidPortrait.texture=LoadChart("Rover"+id);
            int edge=finished?c.traceStart:c.step;
            raidLine.text=PlaceName(c.path[edge])+"    /    "+PlaceName(c.path[edge+1]);
            string goods=c.Metal?"сплав":"феррит";
            raidCargo.text=Freight.Titles[id]+"    /    "+goods+"   "+(c.load+c.delivered)+(finished?" из "+(c.load+c.delivered+c.lost):"");
            if(finished)
            {
                raidDetail.text=c.lost>0?"Потеряно "+c.lost+" ед. груза. Машина уцелела.":"Охрана сохранила весь груз.";
                raidNote.text=game.PendingSave?game.SaveProblem:game.Payment>0?"В казну поступило "+game.Payment+" сплава.":
                    c.delivered>0?"Склад «"+PlaceName(c.To)+"» получил "+c.delivered+" ед.":
                    c.returning?"Машина возвращается к отправителю.":c.step+1==c.path.Length?"Склад полон. Машина ждёт разгрузки.":"Караван продолжает путь в «"+PlaceName(c.To)+"».";
                raidAction.text=game.PendingSave?"ПОВТОРИТЬ СОХРАНЕНИЕ":War.PendingTruck>=0?"К СЛЕДУЮЩЕМУ НАЛЁТУ":"ПРОДОЛЖИТЬ";
            }
            else
            {
                raidDetail.text="Удержите машину или доверьте бой охране.";
                raidNote.text=game.PendingSave?game.SaveProblem:"При поражении потеряете "+c.AtRisk+" ед. груза. Ход не тратится.";
                raidOdds.text="Шанс победы "+c.RepelChance+"%";
            }
        }
        void ChooseDefense(bool auto)
        {
            if(showingOutcome||game.Phase!=3||War.PendingTruck!=displayedTruck)return;
            if(!game.DefendConvoy(displayedTruck,auto)){raidNote.text=game.SaveProblem;return;}
            if(!auto){SyncPhase();return;}
            UpdateBoard();
            PresentRaid(displayedTruck,true);
        }
        void ContinueRoute()
        {
            if(!showingOutcome)return;
            if(game.PendingSave&&!game.SaveChanges()){raidNote.text=game.SaveProblem;return;}
            showingOutcome=false;
            // Freight involved in a raid is credited only after the encounter.
            if(supplyReceipt!=null&&War.PendingTruck<0)supplyReceipt=SupplyResult();
            UpdateBoard();
            PlayTravel();
        }
    }
}
