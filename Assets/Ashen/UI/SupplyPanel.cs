using UnityEngine;
using TMPro;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        RectTransform supplyLayer,supplyCard;
        FrontGlyph baseSupply,exchangeKey,supplyConfirm;
        TextMeshProUGUI supplyTitle,supplyOutput,supplyFreight,supplyRisk,exchangeLabel,
            supplyCost,supplyForecast,supplyAction;
        bool exchange;
        int previousBalance,producedMetal,producedOre;
        string supplyReceipt;
        string SupplyResult()
        {
            int credit=War.alloy-previousBalance;
            if(credit>0)return $"Ход {War.turn}   ·   В казну +{credit} сплава";
            if(producedMetal+producedOre==0)return $"Ход {War.turn}   ·   Склады заполнены";
            return $"Добыто   ·   {producedMetal} сплава   /   {producedOre} феррита";
        }

        void DrawSupply()
        {
            supplyLayer=Fill(atlas,"SupplyReview");
            var curtain=Fill(supplyLayer,"Backdrop");
            curtain.sizeDelta=new Vector2(2400,2400);
            InkShape(curtain,Insignia.Solid,Alpha(Ink,.82f)).raycastTarget=true;
            supplyCard=Area(supplyLayer,"SupplyCard",0,0,756,636);
            InkShape(supplyCard,Insignia.Plate,Panel,Steel);
            Glyph(supplyCard,Insignia.Time,-313,254,54,54,Sea);
            supplyTitle=Label(supplyCard,"",28,253,594,66,39,Paper,true);
            Line(supplyCard,0,202,690,2,Steel);
            Label(supplyCard,"ДОБЫЧА НА СКЛАДЫ",0,167,690,39,23,Muted,true);
            supplyOutput=Label(supplyCard,"",0,117,690,53,32,Sea,true);
            supplyFreight=Label(supplyCard,"",0,66,697,47,26,Paper);
            exchangeKey=Key(supplyCard,"ExchangeOre",0,-11,682,82,()=>{
                exchange=!exchange;
                PreviewSupply();
            });
            exchangeLabel=Label(exchangeKey.rectTransform,"",0,0,655,57,27,Paper,true);
            supplyCost=Label(supplyCard,"",0,-87,694,44,25,Muted);
            supplyForecast=Label(supplyCard,"",0,-137,695,46,26,Paper);
            supplyRisk=Label(supplyCard,"",0,-182,701,46,26,Amber,true);
            var cancel=Key(supplyCard,"CancelSupply",-219,-255,245,87,()=>supplyLayer.gameObject.SetActive(false));
            Label(cancel.rectTransform,"ОТМЕНА",0,0,220,56,28,Paper,true);
            supplyConfirm=Key(supplyCard,"ConfirmSupply",132,-255,419,87,CommitSupply);
            supplyAction=Label(supplyConfirm.rectTransform,"",0,0,395,66,30,Ink,true);
            supplyLayer.gameObject.SetActive(false);
        }

        void OpenSupply()
        {
            if(game.Phase!=3||!War.CanAdvanceSupply||raidLayer.gameObject.activeSelf)return;
            if(game.PendingSave&&!game.SaveChanges()){UpdateBoard();return;}
            exchange=false;
            supplyLayer.gameObject.SetActive(true);
            PreviewSupply();
        }

        void PreviewSupply()
        {
            bool last=War.threat>=0&&War.turn==War.deadline;
            producedMetal=producedOre=0;
            int routes=0,blocked=0;
            for(int i=0;i<CampaignState.Map.Length;i++)
            {
                if(CampaignState.Foundry(i))producedMetal+=War.DepotOutput(i);
                else producedOre+=War.DepotOutput(i,exchange?CampaignState.ExchangeOre:0);
            }
            foreach(var truck in War.lines)
            {
                if(truck.From<0)continue;
                if(truck.Blocked(War)||last&&System.Array.IndexOf(truck.path,War.threat)>=0)blocked++;
                else routes++;
            }
            supplyTitle.text=$"ХОД БЕЗ БОЯ    /    {War.turn} → {War.turn+1}";
            supplyOutput.text=$"+{producedMetal} сплава     /     +{producedOre} феррита";
            supplyFreight.text=!War.CaravansUnlocked?"Караваны откроются после первого захвата":
                routes+blocked==0?"Нет назначенных рейсов":
                $"Рейсов на ход   {routes}     /     Перекрыто   {blocked}";
            bool enough=War.ore[0]>=CampaignState.ExchangeOre;
            exchangeKey.GetComponent<UnityEngine.UI.Button>().interactable=enough;
            Paint(exchangeKey,exchange?Sea:Ink,enough?Sea:Steel);
            exchangeLabel.text=(exchange?"ОБМЕН ВКЛЮЧЁН":"ОБМЕНЯТЬ")+
                $"   ·   {CampaignState.ExchangeOre} феррита на {CampaignState.ExchangeAlloy} сплава";
            exchangeLabel.color=exchange?Ink:enough?Sea:Muted;
            supplyCost.text=$"Причал   ·   Феррит {War.ore[0]}   /   Казна {War.alloy} сплава";
            supplyForecast.text=exchange?"Обмен до добычи. Сплав сразу поступит в казну.":
                enough?"Обмен по желанию. Выберите его до конца хода.":"Для обмена нужен феррит на складе Причала.";
            supplyRisk.text=last?"Вы потеряете регион «"+PlaceName(War.threat)+"» и его запасы":
                War.threat>=0?"На защиту региона «"+PlaceName(War.threat)+"» останется один ход":
                War.Owns(CampaignState.Capital)?"Венец под контролем. Вторжений нет.":
                War.Count>=3?"Противник сделает ход. Возможно вторжение.":"Противник тоже сделает ход.";
            supplyRisk.color=last?Ember:Amber;
            Paint(supplyConfirm,last?Ember:Amber,Paper);
            supplyAction.text=last?"УСТУПИТЬ РЕГИОН":"ЗАВЕРШИТЬ ХОД";
        }

        void CommitSupply()
        {
            if(!supplyLayer.gameObject.activeSelf)return;
            int previous=War.threat,baseId=War.BaseRegion;
            previousBalance=War.alloy;
            supplyLayer.gameObject.SetActive(false);
            if(!game.SupplyTurn(exchange)){UpdateBoard();return;}
            bool lost=previous>=0&&!War.Owns(previous);
            if((page==2&&baseId!=War.BaseRegion)||((page==2||garage)&&War.PendingTruck>=0))
            {
                region=War.BaseRegion;
                Page(0);
            }
            if(page==1&&War.lines[truckId].From<0&&source==0&&metalCargo)ReadLine();
            tradeMessage=null;
            confirmTruck=false;
            supplyReceipt=lost?"Потерян регион «"+PlaceName(previous)+"»":SupplyResult();
            UpdateBoard();
            if(page!=2&&!garage)PlayTravel();
        }
    }
}
