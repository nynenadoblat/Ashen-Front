using UnityEngine;
using TMPro;
using UI=UnityEngine.UI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        int source=-1,destination=-1,truckId;
        bool pickingSource=true,garage,confirmTruck;
        RectTransform hangar;
        readonly FrontGlyph[] rovers=new FrontGlyph[3],endpoints=new FrontGlyph[2];
        readonly TextMeshProUGUI[] duty=new TextMeshProUGUI[3], stops=new TextMeshProUGUI[2];
        TextMeshProUGUI dispatchText,manifest,journey,stats,stageHint;
        FrontGlyph launch;
        int[] PreviewPath;
        string tradeMessage;
        UI.RawImage truckPreview;
        TextMeshProUGUI modelTitle,modelInfo;
        readonly TextMeshProUGUI[] carValues=new TextMeshProUGUI[4],carCosts=new TextMeshProUGUI[4];
        readonly FrontGlyph[] carButtons=new FrontGlyph[4];
        static readonly string[] UseOf={"Число переходов за ход","Сколько единиц берёт на складе","Шанс отбить налёт без потерь","Меньше потери при прорыве охраны"};
        static readonly Insignia[] StatGlyph={Insignia.Arrow,Insignia.Crystal,Insignia.Target,Insignia.Armour};
        static UI.RawImage Rover(RectTransform box,int i,float x,float y,float width)
        {
            var r=Area(box,"Rover"+i,x,y,width,width*.5f);
            var image=r.gameObject.AddComponent<UI.RawImage>();
            image.texture=LoadChart("Rover"+i);image.raycastTarget=false;
            return image;
        }

        void DrawTrade()
        {
            ledger=Area(board,"Routes",0,0,780,522);
            InkShape(ledger,Insignia.Plate,Well,Steel);
            stageHint=Label(ledger,"",0,230,745,45,26,Paper,true);
            for(int i=0;i<2;i++)
            {
                int index=i;
                var p=endpoints[i]=Key(ledger,"Stop"+i,i==0?-196:196,164,340,84,()=>{
                    confirmTruck=false;
                    if(War.lines[truckId].From>=0){tradeMessage="Чтобы изменить путь, сначала отзовите машину.";UpdateTrade();return;}
                    pickingSource=index==0;tradeMessage=null;UpdateBoard();
                });
                Label(p.rectTransform,i==0?"ОТКУДА":"КУДА",0,20,313,30,18,Muted,true);
                stops[i]=Label(p.rectTransform,"",0,-12,312,43,30,Paper,true);
            }
            Glyph(ledger,Insignia.Arrow,0,164,33,40,Muted);
            for(int i=0;i<3;i++)
            {
                int index=i;
                var slot=rovers[i]=Key(ledger,"Vehicle"+i,(i-1)*247,32,236,154,()=>SelectRover(index));
                var r=slot.rectTransform;
                Rover(r,i,0,29,175);
                Label(r,Freight.Titles[i].ToUpper(),0,-24,214,33,23,Paper,true);
                duty[i]=Label(r,"",0,-54,218,29,21,Muted);
            }
            stats=Label(ledger,"",0,-72,749,39,23,Frost,true);
            manifest=Label(ledger,"",0,-117,740,45,25,Paper,true);
            journey=Label(ledger,"",0,-156,738,39,23,Muted);
            var tune=Key(ledger,"Garage",-225,-213,276,73,()=>{garage=true;confirmTruck=false;UpdateBoard();});
            Glyph(tune.rectTransform,Insignia.Engineering,-94,0,42,42,Copper);
            Label(tune.rectTransform,"ГАРАЖ",23,0,195,54,26,Paper,true);
            launch=Key(ledger,"Send",148,-213,431,73,Dispatch);
            dispatchText=Label(launch.rectTransform,"",0,0,406,57,26,Ink,true);

            hangar=Area(board,"GaragePage",0,0,780,920);
            InkShape(hangar,Insignia.Plate,Panel,Steel);
            truckPreview=Rover(hangar,0,0,333,423);
            modelTitle=Label(hangar,"",0,203,572,64,43,Paper,true);
            modelInfo=Label(hangar,"",0,149,732,43,24,Muted);
            for(int j=0;j<4;j++)
            {
                int stat=j;
                float y=63-121*j;
                var row=Area(hangar,"Upgrade"+j,0,y,732,111);
                InkShape(row,Insignia.Plate,Ink,Steel);
                Glyph(row,StatGlyph[j],-318,0,64,64,Sea);
                carValues[j]=Label(row,"",-63,21,399,50,29,Paper,true,TextAlignmentOptions.Left);
                Label(row,UseOf[j],-60,-23,406,45,22,Muted,false,TextAlignmentOptions.Left);
                carButtons[j]=Key(row,"Tune"+j,245,0,207,87,()=>{
                    if(!War.UpgradeTruck(truckId,stat))
                    {
                        modelInfo.text=War.lines[truckId].ranks[stat]<3?"Не хватает сплава. Доставьте его в Причал.":"Достигнут предельный уровень.";
                        return;
                    }
                    game.SaveChanges();UpdateBoard();
                });
                carCosts[j]=Label(carButtons[j].rectTransform,"",0,0,192,67,27,Ink,true);
            }
            var back=Key(hangar,"GarageBack",0,-395,736,92,()=>{garage=false;UpdateBoard();});
            Label(back.rectTransform,"К МАРШРУТУ",0,0,618,65,28,Paper,true);
        }
        string TradeHint()
        {
            if(garage)return "Гараж   /   "+Freight.Titles[truckId];
            if(War.lines[truckId].From<0)return "Выберите отправителя, получателя и машину";
            foreach(var vehicle in War.lines)
                if(vehicle.From<0)return "Для нового рейса выберите свободную машину";
            return "Все машины в рейсе. Выберите маршрут для просмотра.";
        }
        void ReadLine()
        {
            var v=War.lines[truckId];
            source=v.From;destination=v.To;
            tradeMessage=null;confirmTruck=false;pickingSource=true;
        }
        void SelectRover(int id)
        {
            if(truckId==id){confirmTruck=false;tradeMessage=null;UpdateTrade();return;}
            bool preserve=War.lines[truckId].From<0 && War.lines[id].From<0;
            truckId=id;
            if(!preserve)ReadLine();
            confirmTruck=false;tradeMessage=null;
            UpdateBoard();
        }
        void ChooseStop(int id)
        {
            var truck=War.lines[truckId];
            tradeMessage=null;
            if(truck.From>=0)tradeMessage="Сначала отзовите машину или выберите свободную.";
            else if(!War.Owns(id))tradeMessage="Оба пункта должны принадлежать вам.";
            else if(pickingSource)
            {
                source=id;
                if(destination==id)destination=-1;
                pickingSource=false;
            }
            else if(source==id)tradeMessage="Выберите другой регион для разгрузки.";
            else {destination=id;pickingSource=source<0;}
            confirmTruck=false;
            UpdateBoard();
        }
        void Dispatch()
        {
            var truck=War.lines[truckId];
            bool occupied=truck.From>=0;
            if(occupied)
            {
                if(!confirmTruck){confirmTruck=true;tradeMessage=null;UpdateTrade();return;}
                War.Recall(truckId);
            }
            else if(!War.Dispatch(truckId,source,destination))return;
            game.SaveChanges();ReadLine();
            tradeMessage=occupied?"Машина свободна. Выберите новые пункты.":"Рейс назначен. Караван двинется после боя.";
            UpdateBoard();
        }
        static string Info(Freight c)=>$"Ход {c.Stat(0)}    /    Груз {c.Stat(1)}    /    Атака {c.Stat(2)}    /    Защита {c.Stat(3)}";
        void UpdateTrade()
        {
            var v=War.lines[truckId];
            if(garage)
            {
                truckPreview.texture=LoadChart("Rover"+truckId);
                modelTitle.text=Freight.Titles[truckId].ToUpper();
                modelInfo.text=$"Улучшения этой машины сохраняются. В казне {War.alloy} сплава.";
                for(int i=0;i<4;i++)
                {
                    carValues[i].text=$"{Freight.Traits[i]}   {v.Stat(i)}    ·    Ур. {v.ranks[i]}/3";
                    bool cap=v.ranks[i]>=3;
                    bool pay=!cap&&War.alloy>=v.Price(i);
                    Paint(carButtons[i],pay?Amber:Panel,pay?Paper:Steel);
                    carCosts[i].text=cap?"ПРЕДЕЛ":v.Price(i)+" спл.";
                    carCosts[i].color=pay?Ink:Muted;
                }
                return;
            }
            bool busy=v.From>=0;
            PreviewPath=busy?v.path:War.FindRoute(source,destination);
            bool blocked=v.Blocked(War);
            stageHint.text=tradeMessage??(busy?blocked?"Путь перерезан. Верните регион или отзовите машину.":
                $"Машина в регионе «{PlaceName(v.path[v.step])}»    /    Груз {v.load}":
                PreviewPath!=null?"Выберите транспорт или измените пункты на карте":
                pickingSource?"Коснитесь своего региона отправления":"Коснитесь региона назначения");
            stageHint.color=blocked||tradeMessage!=null?Amber:Paper;
            stops[0].text=PlaceName(source);stops[1].text=PlaceName(destination);
            for(int k=0;k<2;k++)
                Paint(endpoints[k],Panel,!busy && pickingSource==(k==0)?Frost:Steel);
            for(int i=0;i<3;i++)
            {
                var line=War.lines[i];
                duty[i].text=line.From<0?"Свободен":line.Blocked(War)?"Путь закрыт":line.returning?"Обратно":line.step==0?"Погрузка":line.step==line.path.Length-1?"Ждёт склад":"В пути";
                duty[i].color=line.Blocked(War)?Ember:line.From>=0?Frost:Muted;
                Paint(rovers[i],i==truckId?Slate:Ink,i==truckId?Amber:Steel);
            }
            stats.text=Info(v);
            if(source>=0)
            {
                bool metal=CampaignState.Foundry(source);
                int amount=metal?War.parts[source]:War.ore[source];
                manifest.text=$"{PlaceName(source)} · {CampaignState.Goods(source)}   {amount}  (+{War.Yield(source)}/ход)";
                if(PreviewPath!=null)
                {
                    int distance=PreviewPath.Length-1;
                    string end=metal?(destination==0?"в казну":"к защите штаба"):"на старт боя";
                    journey.text=$"Рейс · {v.Travel(distance)} х.    /    Налёт {War.Risk(PreviewPath)}% за ход    /    {end}";
                }
                else journey.text=destination>=0?"Путь перекрыт. Нужна цепочка своих регионов.":"В Причале сплав зачисляется в казну. В регионах укрепляет штаб.";
            }
            else
            {
                manifest.text="Причал даёт феррит, Разлом производит сплав.";
                journey.text="Рейс повторяется автоматически. Один бой продвигает маршрут.";
            }
            if(busy)
            {
                string raid=v.raids==0?"Без налётов":v.lost==0?"Налёт отбит":"Налёт · потеряно "+v.lost;
                if(War.turn>1 && (v.delivered>0 || v.raids>0))
                    manifest.text=$"{raid}     /     Выгружено {v.delivered} · {CampaignState.Goods(source)}";
                if(v.load>0 && v.step==v.path.Length-1)journey.text="Склад полон. Машина ждёт свободное место.";
                if(confirmTruck)
                {
                    int space=War.Owns(source)?War.Capacity-(CampaignState.Foundry(source)?War.parts[source]:War.ore[source]):0;
                    journey.text=v.load>space?"При отзыве потеряете "+(v.load-space)+" ед. груза.":"Груз вернётся на склад отправителя.";
                    stageHint.text="Отозвать транспорт и закрыть маршрут?";
                }
            }
            bool ready=PreviewPath!=null;
            dispatchText.text=busy?(confirmTruck?"ПОДТВЕРДИТЬ ОТЗЫВ":"ОТОЗВАТЬ"):ready?"ОТПРАВИТЬ":"ВЫБЕРИТЕ ПУТЬ";
            Paint(launch,busy?Ember:ready?Amber:Steel,ready?Paper:Slate);
            dispatchText.color=ready?Ink:Muted;
        }

    }
}
