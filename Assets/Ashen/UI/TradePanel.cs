using UnityEngine;
using TMPro;
using UI=UnityEngine.UI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        const float TradeHeight=612;
        int source=-1,destination=-1,truckId;
        bool metalCargo;
        readonly FrontGlyph[] cargoKeys=new FrontGlyph[2];
        readonly TextMeshProUGUI[] cargoLabels=new TextMeshProUGUI[2];
        bool pickingSource=true,garage,confirmTruck,tradeHelp;
        RectTransform hangar,workshop,tradeGuide;
        readonly FrontGlyph[] rovers=new FrontGlyph[3],endpoints=new FrontGlyph[2];
        readonly FrontGlyph[] selectedTrucks=new FrontGlyph[3];
        readonly TextMeshProUGUI[] truckCapacity=new TextMeshProUGUI[3];
        readonly TextMeshProUGUI[] duty=new TextMeshProUGUI[3], stops=new TextMeshProUGUI[2];
        TextMeshProUGUI dispatchText,manifest,journey,tradeBenefit,stageHint,riskLine,stockLine,tuneText;
        FrontGlyph launch,rulesKey;
        int[] PreviewPath;
        string tradeMessage;
        UI.RawImage truckPreview;
        TextMeshProUGUI modelTitle,modelInfo;
        readonly TextMeshProUGUI[] carValues=new TextMeshProUGUI[4],carCosts=new TextMeshProUGUI[4];
        readonly FrontGlyph[] carButtons=new FrontGlyph[4];
        readonly TextMeshProUGUI[] traitDetails=new TextMeshProUGUI[4];
        static readonly string[] Speciality={"Быстрая доставка","Большой кузов","Сильная охрана"};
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
            ledger=Area(board,"Routes",0,0,780,TradeHeight);
            InkShape(ledger,Insignia.Plate,Well,Steel);
            stageHint=Label(ledger,"",0,273,735,46,28,Paper,true);
            for(int i=0;i<3;i++)
            {
                int index=i;
                var r=(rovers[i]=Key(ledger,"Vehicle"+i,(i-1)*249,154,237,176,()=>SelectRover(index))).rectTransform;
                Rover(r,i,0,42,158);
                selectedTrucks[i]=Glyph(r,Insignia.Check,91,60,31,31,Amber);
                Label(r,Freight.Titles[i].ToUpper(),0,-8,215,35,27,Paper,true);
                truckCapacity[i]=Label(r,"",0,-40,221,31,23,Paper);
                duty[i]=Label(r,"",0,-69,218,30,22,Sea,true);
            }
            for(int i=0;i<2;i++)
            {
                int index=i;
                var p=endpoints[i]=Key(ledger,"Stop"+i,i==0?-197:197,11,338,86,()=>EditStop(index));
                Label(p.rectTransform,i==0?"ПОГРУЗКА":"РАЗГРУЗКА",0,20,312,32,20,Muted,true);
                stops[i]=Label(p.rectTransform,"",0,-13,312,43,30,Paper,true);
            }
            Glyph(ledger,Insignia.Arrow,0,11,35,42,Copper);
            for(int i=0;i<2;i++)
            {
                bool metal=i==0;
                var key=cargoKeys[i]=Key(ledger,metal?"CargoAlloy":"CargoOre",metal?-182:182,-66,354,56,()=>{
                    if(War.lines[truckId].From>=0)return;
                    metalCargo=metal;tradeMessage=null;UpdateTrade();
                });
                cargoLabels[i]=Label(key.rectTransform,"",0,0,336,45,26,Paper,true);
            }
            manifest=Label(ledger,"",0,-66,738,46,28,Sea,true);
            tradeBenefit=Label(ledger,"",0,-114,738,36,24,Paper);
            stockLine=Label(ledger,"",0,-147,738,32,23,Muted);
            Line(ledger,0,-166,726,2,Steel);
            Glyph(ledger,Insignia.Time,-339,-189,31,31,Frost);
            journey=Label(ledger,"",-172,-189,281,41,24,Frost,true);
            Glyph(ledger,Insignia.Target,21,-189,32,32,Copper);
            riskLine=Label(ledger,"",203,-189,311,41,24,Copper,true);
            var tune=Key(ledger,"Garage",-266,-254,202,80,()=>{
                if(confirmTruck){confirmTruck=false;tradeMessage=null;UpdateTrade();return;}
                garage=true;tradeHelp=false;UpdateBoard();
            });
            tuneText=Label(tune.rectTransform,"ГАРАЖ",0,0,193,54,25,Paper,true);
            rulesKey=Key(ledger,"TradeRules",-48,-254,211,80,()=>{
                garage=tradeHelp=true;confirmTruck=false;UpdateBoard();
            });
            Label(rulesKey.rectTransform,"О РЕЙСАХ",0,0,195,54,25,Frost,true);
            launch=Key(ledger,"Send",217,-254,298,80,Dispatch);
            dispatchText=Label(launch.rectTransform,"",0,0,284,60,27,Ink,true);

            hangar=Area(board,"GaragePage",0,0,780,920);
            InkShape(hangar,Insignia.Plate,Panel,Steel);
            tradeGuide=Fill(hangar,"ShippingGuide");
            Label(tradeGuide,"КАК РАБОТАЮТ КАРАВАНЫ",0,390,722,64,38,Paper,true);
            TradeNote(0,Insignia.Arrow,"Маршрут по своим землям",
                "Выберите машину, затем два своих региона на карте.\nМашина доставляет груз и возвращается обратно.");
            TradeNote(1,Insignia.Crystal,"Сплав для строительства",
                "Выберите сплав или феррит на складе отправителя.\nСплав из казны Причала отправляется один раз.");
            TradeNote(2,Insignia.Mine,"Снабжение передовой",
                "Феррит даёт ресурсы в бою. До 35 сплава идут\nна броню штаба со склада снабжения операции.");
            TradeNote(3,Insignia.Time,"Когда машины едут",
                "После боя за регион или по кнопке «Ход без боя».\nОтступление и быстрый бой не продвигают рейс.");
            TradeNote(4,Insignia.Target,"Налёты в пути",
                "Налёт грозит потерей части груза. Защищайте\nмашину лично или выберите автобой без траты хода.");

            workshop=Fill(hangar,"VehicleUpgrades");
            truckPreview=Rover(workshop,0,0,333,423);
            modelTitle=Label(workshop,"",0,203,572,64,43,Paper,true);
            modelInfo=Label(workshop,"",0,149,732,43,24,Muted);
            for(int j=0;j<4;j++)
            {
                int stat=j;
                float y=63-121*j;
                var row=Area(workshop,"Upgrade"+j,0,y,732,111);
                InkShape(row,Insignia.Plate,Ink,Steel);
                Glyph(row,StatGlyph[j],-318,0,64,64,Sea);
                carValues[j]=Label(row,"",-63,21,399,50,29,Paper,true,TextAlignmentOptions.Left);
                traitDetails[j]=Label(row,"",-60,-23,406,45,22,Muted,false,TextAlignmentOptions.Left);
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
            var back=Key(hangar,"GarageBack",0,-395,736,92,()=>{garage=tradeHelp=false;UpdateBoard();});
            Label(back.rectTransform,"К МАРШРУТУ",0,0,618,65,28,Paper,true);
        }
        void TradeNote(int index,Insignia icon,string title,string description)
        {
            float y=284-139*index;
            Glyph(tradeGuide,icon,-320,y,55,55,Sea);
            Label(tradeGuide,title,41,y+37,630,43,29,Copper,true,TextAlignmentOptions.Left);
            Label(tradeGuide,description,41,y-21,630,77,24,Paper,false,TextAlignmentOptions.Left);
        }
        string TradeHint()
        {
            if(garage)return tradeHelp?"Караваны снабжают базу и фронт":"Гараж   /   "+Freight.Titles[truckId];
            var truck=War.lines[truckId];
            if(truck.Blocked(War))return "Маршрут перерезан";
            if(truck.TreasuryRun)return "Разовая доставка из казны Причала";
            if(truck.From>=0)return "Рейс повторяется автоматически";
            if(War.Count<2)return "Для перевозок захватите второй регион";
            return "Караваны возят грузы между вашими регионами";
        }
        void BaseRoutes(int id,bool incoming)
        {
            if(!War.CaravansUnlocked||War.PendingTruck>=0)return;
            for(int i=0;i<War.lines.Length;i++)
                if(War.lines[i].From<0){truckId=i;break;}
            Page(1);
            if(War.lines[truckId].From>=0)return;
            if(incoming)
            {
                destination=id;
                source=-1;
                // Prefer a producing region over a withdrawal from the treasury.
                for(int n=1;n<CampaignState.Map.Length;n++)
                    if(CampaignState.Foundry(n)&&War.FindRoute(n,id)!=null &&
                       (source<0||War.parts[n]>War.parts[source]))source=n;
                if(source<0 && War.FindRoute(0,id)!=null)source=0;
                if(source<0&&id==0&&War.Owns(2))source=2;
                metalCargo=source==0||CampaignState.Foundry(source);
            }
            else
            {
                source=id;
                destination=-1;metalCargo=CampaignState.Foundry(id);
            }
            pickingSource=incoming;
            UpdateBoard();
        }
        void ReadLine()
        {
            var v=War.lines[truckId];
            source=v.From;destination=v.To;
            // Fill a draft only. Dispatch still requires the player's own Send action.
            if(source<0)
            {
                foreach(int neighbor in CampaignState.Map[0].Links)
                    if(War.Owns(neighbor)){source=neighbor;destination=0;break;}
            }
            metalCargo=v.From>=0?v.Metal:CampaignState.Foundry(source);
            tradeMessage=null;confirmTruck=false;pickingSource=true;
        }
        void EditStop(int index)
        {
            if(War.lines[truckId].From>=0)return;
            pickingSource=index==0;
            if(pickingSource)source=-1;
            else destination=-1;
            tradeMessage=null;
            UpdateBoard();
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
                // Two consecutive map taps replace both endpoints of an existing draft.
                if(source>=0||destination==id)destination=-1;
                source=id;
                metalCargo=CampaignState.Foundry(id);
                pickingSource=destination>=0;
            }
            else if(source==id)tradeMessage="Выберите другой регион для разгрузки.";
            else {destination=id;pickingSource=true;}
            confirmTruck=false;
            UpdateBoard();
        }
        void Dispatch()
        {
            if(War.PendingTruck>=0)return;
            var truck=War.lines[truckId];
            bool occupied=truck.From>=0;
            if(occupied)
            {
                if(!confirmTruck){confirmTruck=true;tradeMessage=null;UpdateTrade();return;}
                War.Recall(truckId);
            }
            else if(!War.Dispatch(truckId,source,destination,metalCargo))return;
            game.SaveChanges();ReadLine();
            tradeMessage=occupied?"Машина свободна. Выберите новый рейс.":"Рейс назначен. Можно сделать ход без боя.";
            UpdateBoard();
        }
        void UpdateTrade()
        {
            var v=War.lines[truckId];
            if(garage)
            {
                workshop.gameObject.SetActive(!tradeHelp);
                tradeGuide.gameObject.SetActive(tradeHelp);
                if(tradeHelp)return;
                truckPreview.texture=LoadChart("Rover"+truckId);
                modelTitle.text=Freight.Titles[truckId].ToUpper();
                modelInfo.text=$"{Speciality[truckId]}    /    В казне {War.alloy} сплава";
                traitDetails[0].text="Сколько дорог проходит за ход";
                traitDetails[1].text="Максимальный груз за рейс";
                traitDetails[2].text=$"Победа в автобою   {v.RepelChance}%";
                traitDetails[3].text="Прочность и сохранность груза";
                for(int i=0;i<4;i++)
                {
                    bool cap=v.ranks[i]>=3;
                    int increase=i==0?1:i==1?15:3;
                    carValues[i].text=Freight.Traits[i]+"   "+v.Stat(i)+(cap?"":"  (+"+increase+")")+"   ·   Ур. "+v.ranks[i]+"/3";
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
            bool ready=busy||PreviewPath!=null&&ShipmentSize(v)>0&&War.FreeSpace(destination,metalCargo)>0;
            stageHint.text=tradeMessage??(busy?blocked?"Путь перерезан. Верните утраченный регион.":
                $"{Freight.Titles[truckId]}   /   {PlaceName(v.path[v.step])}    ·    Груз {v.load} из {v.Stat(1)}":
                PreviewPath!=null?source==0&&metalCargo?"Разовый рейс   ·   сплав спишется при отправке":"Выберите груз   ·   рейс повторяется до отзыва":
                pickingSource?"1. Укажите на карте, откуда везти груз":"2. Выберите на карте место разгрузки");
            stageHint.color=blocked?Ember:tradeMessage!=null?Amber:Paper;
            for(int k=0;k<2;k++)
            {
                int id=k==0?source:destination;
                stops[k].text=id<0?"На карте":PlaceName(id);
                stops[k].color=id<0?Paper:k==0?Amber:Frost;
                Paint(endpoints[k],busy?Well:Panel,id<0&&pickingSource==(k==0)?Amber:Steel);
                endpoints[k].raycastTarget=!busy;
            }
            for(int i=0;i<3;i++)
            {
                var line=War.lines[i];
                truckCapacity[i].text=$"Кузов   {line.Stat(1)}";
                duty[i].text=line.From<0?"Свободен":line.Blocked(War)?"Путь закрыт":line.returning?"Возвращается":line.step==0?"Погрузка":line.step==line.path.Length-1?"Ждёт склад":"В пути";
                duty[i].color=line.Blocked(War)?Ember:line.From>=0?Frost:Sea;
                selectedTrucks[i].gameObject.SetActive(i==truckId);
                Paint(rovers[i],i==truckId?Slate:Ink,i==truckId?Amber:Steel);
            }
            ShowCargo(v,blocked);
            if(confirmTruck)
            {
                int space=War.Owns(source)?War.FreeSpace(source,v.Metal):0;
                manifest.text=v.load>space?"При отзыве потеряете "+(v.load-space)+" ед. груза.":v.load==0?"Машина вернётся без потерь.":"Груз вернётся на склад отправителя.";
                manifest.color=v.load>space?Ember:Sea;
                tradeBenefit.text="Автоматические рейсы на этом пути прекратятся.";
                stageHint.text="Отозвать транспорт и закрыть маршрут?";
            }
            tuneText.text=confirmTruck?"ОТМЕНА":"ГАРАЖ";
            rulesKey.gameObject.SetActive(!confirmTruck);
            launch.rectTransform.sizeDelta=new Vector2(confirmTruck?522:298,80);
            launch.rectTransform.anchoredPosition=new Vector2(confirmTruck?106:217,-254);
            dispatchText.rectTransform.sizeDelta=new Vector2(confirmTruck?499:284,60);
            dispatchText.text=busy?(confirmTruck?"ПОДТВЕРДИТЬ ОТЗЫВ":"ОТОЗВАТЬ"):ready?"ОТПРАВИТЬ":PreviewPath==null?"НУЖЕН ПУТЬ":War.FreeSpace(destination,metalCargo)==0?"СКЛАД ПОЛОН":"НЕТ ГРУЗА";
            Paint(launch,busy?confirmTruck?Ember:Panel:ready?Amber:Well,busy?Ember:ready?Paper:Steel);
            dispatchText.color=busy&&!confirmTruck?Ember:ready?Ink:Muted;
            launch.GetComponent<UI.Button>().interactable=ready;
        }
        int ShipmentSize(Freight truck)
        {
            if(truck.load>0)return truck.load;
            if(source<0)return 0;
            int available=War.Stock(source,metalCargo);
            if(source==0&&metalCargo)
                return Mathf.Min(truck.Stat(1),Mathf.Min(available,destination<0?int.MaxValue:War.FreeSpace(destination,true)));
            int pickup=truck.returning?truck.step/truck.Stat(0)+1:1;
            if(metalCargo==CampaignState.Foundry(source))available+=pickup*War.Yield(source);
            return Mathf.Min(truck.Stat(1),Mathf.Min(available,War.CapacityAt(source)));
        }

        void ShowCargo(Freight v,bool blocked)
        {
            bool busy=v.From>=0,treasury=metalCargo&&destination==0;
            string goods=metalCargo?"сплава":"феррита";
            manifest.gameObject.SetActive(busy);
            manifest.color=blocked?Ember:Sea;
            stockLine.color=Muted;
            for(int i=0;i<2;i++)
            {
                bool metal=i==0,selected=metal==metalCargo;
                cargoKeys[i].gameObject.SetActive(!busy);
                cargoLabels[i].text=(metal?"СПЛАВ":"ФЕРРИТ")+(source<0?"":"   ·   "+War.Stock(source,metal));
                cargoLabels[i].color=selected?Ink:Paper;
                Paint(cargoKeys[i],selected?Amber:Panel,selected?Paper:Steel);
            }
            if(PreviewPath==null)
            {
                tradeBenefit.text=metalCargo?"Сплав оплачивает стройку и укрепляет штаб.":"Феррит даёт ресурсы в начале боя.";
                stockLine.text=source>=0&&destination>=0?"Путь перекрыт. Нужна цепочка своих регионов.":"Выберите груз и два своих региона на карте.";
                journey.text="Скорость   "+v.Stat(0)+" / ход";
                riskLine.text="Вместимость   "+v.Stat(1);
                return;
            }
            int distance=PreviewPath.Length-1;
            int days=v.Travel(v.TreasuryRun&&v.returning?v.step:distance+(v.returning?v.step:-v.step));
            journey.text=blocked?"Нет проезда":days==0?"Разгрузка":
                days+(days==1?" ход":days<5?" хода":" ходов")+(v.TreasuryRun&&v.returning?" домой":" до цели");
            riskLine.text=blocked?"Рейс остановлен":"Налёт   "+War.Risk(PreviewPath)+"% за ход";
            if(blocked)
            {
                manifest.text="Доставки приостановлены";
                tradeBenefit.text="Для смены маршрута отзовите машину.";
                stockLine.text=$"На борту {v.load} {goods}";
                return;
            }
            int load=ShipmentSize(v);
            int free=War.FreeSpace(destination,metalCargo);
            int incoming=Mathf.Min(load,free);
            string target=treasury?"В казну":$"На склад «{PlaceName(destination)}»";
            bool single=source==0&&metalCargo;
            manifest.text=v.TreasuryRun&&v.returning?"Разовый рейс завершён":$"{target}   ·   до {incoming} {goods}";
            tradeBenefit.text=busy?(treasury?"На развитие Причала и общие улучшения":
                metalCargo?"На строительство базы и броню полевого штаба":"На стартовые ресурсы в бою"):
                single?$"Разовый рейс   ·   из казны {incoming} сплава":$"{target}   ·   до {incoming} {goods} за рейс";
            stockLine.text=$"{PlaceName(source)}   {War.Stock(source,metalCargo)}   →   {PlaceName(destination)}   {War.Stock(destination,metalCargo)}   ·   {goods}";
            if(busy&&(v.delivered>0||v.raids>0))
            {
                string raid=v.raids==0?"Без налётов":v.lost==0?"Налёт отбит":"Потери "+v.lost;
                stockLine.text=$"За прошлый ход доставлено {v.delivered} {goods}    ·    {raid}";
            }
            if(!v.returning&&(free==0||load==0||free<load))
            {
                stockLine.text=free==0?"Склад назначения заполнен":load==0?"Нет "+goods+" для погрузки":
                    $"Свободно {free} мест. Остаток ждёт в машине.";
                stockLine.color=Amber;
            }
        }
    }
}
