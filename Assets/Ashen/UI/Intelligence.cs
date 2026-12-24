using UnityEngine;
using UI=UnityEngine.UI;
using TextLabel=TMPro.TextMeshProUGUI;
using Align=TMPro.TextAlignmentOptions;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        const float BriefHeight=438;
        bool supplyView;
        RectTransform intelligence,intelCard;
        UI.RawImage regionArt,intelArt;
        TextLabel provincePerk,intelTitle,intelState,intelClass,intelPerk,intelSupport,intelEffect,
            enemyName,enemyEconomy,enemyAction,enemyAim,intelTip,intelMode;
        readonly TextLabel[] outputLabels=new TextLabel[11];
        readonly FrontGlyph[] defenses=new FrontGlyph[11],industry=new FrontGlyph[11];
        readonly Texture2D[] portraits=new Texture2D[13];

        Texture2D ProvinceTexture(int id)
        {
            if(game.Team==1 && id==0)return portraits[11]??=LoadChart("Province0Orks");
            if(game.Team==1 && id==CampaignState.Capital)return portraits[12]??=LoadChart("Province10Sisters");
            return portraits[id]??=LoadChart("Province"+id);
        }
        static UI.RawImage ProvinceImage(RectTransform parent,float x,float y,float width)
        {
            var image=Area(parent,"Province",x,y,width,width*9/16).gameObject.AddComponent<UI.RawImage>();
            image.raycastTarget=false;
            return image;
        }
        void DrawRouteBadge(int id,RectTransform cell)
        {
            outputLabels[id]=Label(cell,"",0,4,67,42,27,Paper,true);
            var fort=defenses[id]=Glyph(cell,Insignia.Plate,42,32,40,40,Ink,Ember);
            Glyph(fort.rectTransform,Insignia.Fortress,0,0,32,32,Ember);
            var plant=industry[id]=Glyph(cell,Insignia.Plate,-42,32,40,40,Ink,Copper);
            Glyph(plant.rectTransform,Insignia.Factory,0,0,30,30,Copper);
        }
        void ShowRouteBadge(int id,int connected,bool selected,Color color)
        {
            bool hostile=page==0&&!War.Owns(id);
            defenses[id].gameObject.SetActive(hostile&&War.HasFort(id));
            industry[id].gameObject.SetActive(hostile&&War.HasWorks(id));
            bool numbers=supplyView&&hostile;
            nodeIcons[id].gameObject.SetActive(!numbers);
            var text=outputLabels[id];
            text.gameObject.SetActive(numbers);
            if(!numbers)return;
            text.color=selected?Ink:color;
            text.text=(connected&(1<<id))!=0?"+"+War.EnemyIncomeAt(id):"0";
        }
        string EnemyTag(int id)
        {
            if((War.EnemyNetwork&(1<<id))==0)return "   /   ИЗОЛИРОВАН";
            if(War.HasFort(id)&&War.HasWorks(id))return "   /   ФОРТ И ЦЕХ";
            if(War.HasFort(id))return "   /   ФОРТ";
            return War.HasWorks(id)?"   /   ЦЕХ":"";
        }
        string UnitsAt(int id)
        {
            int packed=War.garrison[id];
            if(packed==0)return "Нет сохранённых построек";
            string name=Site[game.Team,packed&15];
            if(packed>255)name=Site[game.Team,(packed>>8)&15]+"   /   "+name;
            return "Гарнизон   ·   "+name;
        }
        string Severance(int id)
        {
            if(War.Owns(id))return UnitsAt(id);
            int cut=War.CutOffBy(id);
            if(id==CampaignState.Capital)return "Взятие столицы прекратит все вторжения";
            if(cut==0)return War.EnemyIncomeAt(id)==0?"Регион отрезан от снабжения из Венца":"Остальные дороги к Венцу сохранятся";
            string names="";
            for(int i=1;i<CampaignState.Capital;i++)
                if((cut&(1<<i))!=0)names+=(names.Length==0?"":", ")+PlaceName(i);
            return "Без снабжения останутся   ·   "+names;
        }
        bool CancelsAttack(int id)=>War.threat>=0&&!War.Owns(id)&&
            (id==War.origin||id==CampaignState.Capital||(War.CutOffBy(id)&(1<<War.origin))!=0);
        string IntelLine(int id)
        {
            if(War.Owns(id))return "Маршрутов через регион   "+War.RouteCount(id)+"    /    Гарнизон   "+War.Retained(id);
            if((War.EnemyNetwork&(1<<id))==0)return "Доход врага 0    /    Без снабжения   -35 феррита";
            return "Захват лишит врага "+War.RevenueLostBy(id)+" ед. дохода за ход";
        }
        void ShowNetwork()
        {
            provincePerk.text=War.CutOffBy(region)!=0?"Жёлтые дороги потеряют связь с Венцом":"Красные дороги связывают регионы врага с Венцом";
            provincePerk.color=Ember;
            regionSummary.text=IntelLine(region);
            regionBonus.text=CancelsAttack(region)?"Захват сорвёт наступление на «"+PlaceName(War.threat)+"»":Severance(region);
            orderCaption.text="ОБЫЧНАЯ КАРТА";
            Paint(order,Amber,Paper);
        }
        void DrawIntelligence()
        {
            intelligence=Fill(atlas,"Reconnaissance");
            var blocker=Fill(intelligence,"Backdrop");
            blocker.sizeDelta=new Vector2(2000,2000);
            InkShape(blocker,Insignia.Solid,Alpha(Ink,.84f)).raycastTarget=true;
            intelCard=Area(intelligence,"Dossier",0,0,762,1010);
            InkShape(intelCard,Insignia.Plate,Well,Steel).raycastTarget=true;
            intelArt=ProvinceImage(intelCard,-194,364,354);
            intelTitle=Label(intelCard,"",163,423,366,63,42,Paper,true,Align.Left);
            intelClass=Label(intelCard,"",164,363,364,48,26,Muted,false,Align.Left);
            intelState=Label(intelCard,"",164,306,364,48,26,Amber,true,Align.Left);
            Line(intelCard,0,248,694,3,Steel);
            intelPerk=Label(intelCard,"",0,197,692,57,29,Sea,true);
            intelSupport=Label(intelCard,"",0,137,690,51,26,Paper);
            intelEffect=Label(intelCard,"",0,85,690,51,25,Muted);
            var rival=Area(intelCard,"Rival",0,-106,706,279);
            InkShape(rival,Insignia.Plate,Panel,Steel);
            enemyName=Label(rival,"",0,92,651,53,30,Ember,true);
            enemyEconomy=Label(rival,"",0,28,661,48,27,Paper,true);
            enemyAction=Label(rival,"",0,-34,660,48,26,Muted);
            enemyAim=Label(rival,"",0,-91,658,50,25,Amber,true);
            intelTip=Label(intelCard,"",0,-312,691,71,26,Paper);
            var close=Key(intelCard,"CloseIntel",-215,-425,264,102,()=>intelligence.gameObject.SetActive(false));
            Label(close.rectTransform,"ЗАКРЫТЬ",0,0,236,63,29,Paper,true);
            var mode=Key(intelCard,"SupplyNetwork",139,-425,416,102,()=>{
                intelligence.gameObject.SetActive(false);
                supplyView=!supplyView;
                UpdateBoard();
            });
            Paint(mode,Amber,Paper);
            intelMode=Label(mode.rectTransform,"",0,0,392,65,29,Ink,true);
            intelligence.gameObject.SetActive(false);
        }
        void OpenIntelligence()
        {
            if(page!=0||War.PendingTruck>=0)return;
            bool own=War.Owns(region);
            intelArt.texture=ProvinceTexture(region);
            intelTitle.text=PlaceName(region).ToUpper();
            intelClass.text=Place(region).Terrain;
            intelState.text=own?War.threat==region?"ПОД УДАРОМ":"ПОД КОНТРОЛЕМ":War.EnemyIncomeAt(region)>0?"СВЯЗЬ С ВЕНЦОМ":"ИЗОЛИРОВАН";
            intelState.color=own&&War.threat!=region?Sea:Ember;
            intelPerk.text=CampaignState.Advantages[region];
            intelPerk.color=own?Sea:Amber;
            intelSupport.text=IntelLine(region);
            intelEffect.text=Severance(region);
            enemyName.text=FactionNames[1-game.Team]+"   /   "+(War.Owns(10)?"СТОЛИЦА ВЗЯТА":"РАЗВЕДКА");
            enemyEconomy.text=$"Резерв {War.enemyReserve}    /    Доход +{War.EnemyIncome}    /    Цена атаки {CampaignState.InvasionCost}";
            enemyAction.text=War.Owns(CampaignState.Capital)?"Снабжение противника остановлено":
                War.enemyMove==EnemyMove.Waiting?"Развитие начнётся после первого хода":War.EnemyReport();
            int likely=War.ProjectedTarget;
            enemyAim.text=War.threat>=0?"Угроза «"+PlaceName(War.threat)+"»   /   "+TimeLeft(War.deadline-War.turn+1):
                War.Owns(10)?"Противник больше не наступает":War.Count<3?"Вторжения возможны с трёх регионов":
                likely>=0?"Вероятная цель   ·   "+PlaceName(likely):"Снабжаемого фронта нет";
            intelTip.text=CancelsAttack(region)?"Захватите этот регион, чтобы сорвать вторжение.":
                region==War.threat?"Удержите штаб или прервите снабжение атакующих.":
                !own&&War.HasFort(region)&&War.EnemyIncomeAt(region)>0?$"Форт даёт противнику {CampaignState.FortSupply} феррита в начале боя.":
                !own&&War.HasWorks(region)&&War.EnemyIncomeAt(region)>0?$"Цех приносит врагу ещё {CampaignState.FactoryIncome} сплава за ход.":
                own&&War.RouteCount(region)>0?"Через регион идут караваны. Это повышает риск атаки.":
                "Отрезанные от Венца регионы не дают врагу доход.";
            if(War.Reinforced(region))
                intelTip.text=War.team==0?"Три лагеря. «Натиск» II ускоряет выпуск пехоты на 20%.":
                    "Две казармы. «Обет» III даёт пехоте +24% урона.";
            intelMode.text=supplyView?"ОБЫЧНАЯ КАРТА":"СЕТЬ СНАБЖЕНИЯ";
            intelligence.gameObject.SetActive(true);
        }
    }
}
