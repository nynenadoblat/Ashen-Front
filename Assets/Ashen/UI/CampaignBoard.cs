using System;
using UnityEngine;
using LabelText=TMPro.TextMeshProUGUI;
using UI=UnityEngine.UI;

namespace Ashen
{
    // The map reuses the same anchors, controls, glyphs and font as the battle HUD.
    public sealed partial class FrontHud
    {
        static readonly Color Copper=Hex(0xEDAD62),Sea=Hex(0x65DCC4),Slate=Hex(0x26373E);
        RectTransform atlas,board,bodyMap,basePage,brief,nav,activity,ledger;
        LabelText mapTitle,mapBalance,mapTurn,mapStatus,menuError;
        LabelText regionName,regionClass,regionSummary,regionBonus,objective,orderCaption;
        FrontGlyph order,backMap,mapShade,regionAction,regionInfo;
        LabelText regionActionText;
        readonly FrontGlyph[] tabs=new FrontGlyph[3];
        readonly LabelText[] tabText=new LabelText[3];
        readonly FrontGlyph[] nodes=new FrontGlyph[11], nodeIcons=new FrontGlyph[11];
        readonly LabelText[] nodeNames=new LabelText[11];
        readonly RectTransform[] nodeRects=new RectTransform[11];
        readonly FrontGlyph[,] roads=new FrontGlyph[11,11];
        RectTransform current;
        int page,region;
        bool wide;
        float safeW,safeH,sheetWidth;
        CampaignState War=>game.War;
        static Region Place(int id)=>CampaignState.Map[id];
        static string PlaceName(int id)=>id>=0?Place(id).Name:"Выбрать";
        static string TimeLeft(int n)=>n==1?"1 ход":n+" хода";

        void OpenMap(int side)
        {
            if(!game.OpenCampaign(side)){menuError.text=game.SaveProblem;return;}
            SyncPhase();
        }
        void DrawCampaign()
        {
            atlas=Fill(safe,"CampaignBoard");
            board=Fill(atlas,"OperationTable");
            var shade=Fill(board,"Shade");
            shade.sizeDelta=new Vector2(2300,2300);
            mapShade=InkShape(shade,Insignia.Solid,Hex(0x0A1218));
            mapShade.raycastTarget=true;

            nav=Area(board,"Navigation",0,-86,790,172,.5f,1);
            backMap=Key(nav,"LeaveMap",-350,40,78,74,()=>{
                if(page==2){if(Blueprint.Active)CancelPlan();else if(CityViewOpen && site<0)Page(0);else CityHome();return;}
                if(page==1){if(garage){garage=false;UpdateBoard();}else Page(0);return;}
                if(game.PendingSave&&!game.SaveChanges()){UpdateBoard();return;}
                game.Menu();
            });
            var arrow=Glyph(backMap.rectTransform,Insignia.Arrow,0,0,39,39,Paper);
            arrow.rectTransform.localEulerAngles=new Vector3(0,0,180);
            mapTitle=Label(nav,"ГЕФЕСТ",-184,47,210,46,35,Paper,true,TMPro.TextAlignmentOptions.Left);
            var supply=Key(nav,"SupplyTurn",62,42,264,76,OpenSupply);
            Paint(supply,Panel,Sea);
            Label(supply.rectTransform,"ХОД БЕЗ БОЯ",0,14,244,35,25,Sea,true);
            mapTurn=Label(supply.rectTransform,"",0,-17,244,31,21,Paper,true);
            Glyph(nav,Insignia.Crystal,224,44,39,39,Amber);
            mapBalance=Label(nav,"",313,45,134,45,31,Amber,true);
            string[] pages={"КАРТА МИРА","КАРАВАНЫ","БАЗА"};
            for(int i=0;i<3;i++)
            {
                int tab=i;
                var key=tabs[i]=Key(nav,"Tab"+i,(i-1)*262,-42,254,77,()=>Page(tab));
                tabText[i]=Label(key.rectTransform,pages[i],0,0,240,52,27,Paper,true);
            }
            activity=Area(board,"News",0,-205,776,62,.5f,1);
            var bulletin=InkShape(activity,Insignia.Plate,Well,Steel);
            Interactive(bulletin,()=>{
                if(game.PendingSave){game.SaveChanges();UpdateBoard();return;}
                if(supplyView){Page(0);return;}
                if(War.threat>0){region=War.threat;Page(0);return;}
                if(page==0)OpenIntelligence();
            });
            mapStatus=Label(activity,"",0,0,740,53,25,Paper,true);
            bodyMap=Area(board,"Continent",0,0,800,900);
            var field=Fill(bodyMap,"Surface").gameObject.AddComponent<UI.RawImage>();
            field.texture=LoadChart("Atlas");field.raycastTarget=false;
            Line(bodyMap,0,448,800,3,Steel);
            Line(bodyMap,0,-448,800,3,Steel);
            for(int i=0;i<11;i++)
            foreach(int j in Place(i).Links)
            {
                if(j<=i)continue;
                var a=Coords(i);var b=Coords(j);var d=b-a;
                var l=roads[i,j]=Line(bodyMap,(a.x+b.x)/2,(a.y+b.y)/2,d.magnitude,4,Muted);
                l.rectTransform.localEulerAngles=new Vector3(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            }
            for(int i=0;i<11;i++)
            {
                int index=i;var p=Coords(i);
                var cell=nodeRects[i]=Area(bodyMap,"Region"+i,p.x,p.y,148,121);
                var hit=InkShape(cell,Insignia.Solid,Color.clear);
                Interactive(hit,()=>TouchRegion(index));
                var key=nodes[i]=Glyph(cell,Insignia.Plate,0,4,79,79,Ink,Copper);
                key.rectTransform.localEulerAngles=new Vector3(0,0,45);
                nodeIcons[i]=Glyph(cell,i==0?Insignia.Headquarters:i==10?Insignia.Fortress:CampaignState.Foundry(i)?Insignia.Factory:Insignia.Mine,
                    0,4,47,47,Paper);
                Glyph(cell,Insignia.Plate,0,-51,148,35,Alpha(Ink,.97f),Slate);
                nodeNames[i]=Label(cell,Place(i).Name,0,-51,142,35,25,Paper,true);
                DrawRouteBadge(i,cell);
            }
            current=Area(bodyMap,"Selection",0,0,118,118);
            foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})
            {
                float edge=y>0?56:-33;
                Line(current,x*48,edge,20,4,Paper);
                Line(current,x*56,edge-y*8,4,20,Paper);
            }
            DrawConvoys();
            DrawBriefing();
            DrawHeadquarters();
            DrawTrade();
            DrawIntelligence();
            DrawSupply();
            DrawRaidChoice();
        }
        static Texture2D LoadChart(string name)
        {
            var tex=Resources.Load<Texture2D>("Atlas/"+name);
            if(!tex)throw new InvalidOperationException("Не найдена графика карты "+name);
            return tex;
        }
        static Vector2 Coords(int i)=>Vector2.Scale(Place(i).Point-new Vector2(.5f,.5f),new Vector2(800,900));
        void EnterMap()
        {
            discovery=0;
            region=War.threat>0?War.threat:game.LastRegion>0?game.LastRegion:!War.CaravansUnlocked?0:War.CanAttack(2)?2:War.KeyRegion;
            truckId=0;source=destination=-1;
            for(int i=0;i<War.lines.Length;i++)
                if(War.lines[i].From>=0){truckId=i;break;}
            if(game.RaidVehicle>=0)truckId=game.RaidVehicle;
            else if(War.PendingTruck>=0)truckId=War.PendingTruck;
            Page(0);
            OnConvoyReturn();
        }
        void Page(int index)
        {
            if(index==1&&!War.CaravansUnlocked)return;
            supplyLayer.gameObject.SetActive(false);
            supplyReceipt=null;
            Blueprint.Reset();
            fromCatalog=false;
            cityScreen=CityScreen.Yard;
            site=-1;
            supplyView=false;
            intelligence.gameObject.SetActive(false);
            page=index;garage=false;confirmTruck=false;
            resetPanel.gameObject.SetActive(false);
            if(page==1)ReadLine();
            UpdateBoard();
        }
        void TouchRegion(int id)
        {
            supplyReceipt=null;
            if(page==1){ChooseStop(id);return;}
            region=id;UpdateBoard();
        }
        void UpdateBoard()
        {
            bool freight=War.CaravansUnlocked;
            tabs[1].gameObject.SetActive(freight);
            for(int i=0;i<3;i++)
            {
                tabs[i].rectTransform.anchoredPosition=new Vector2((i-1)*(freight?262:196),-42);
                tabs[i].rectTransform.sizeDelta=new Vector2(freight?254:384,77);
                Paint(tabs[i],page==i?Accent:Panel,page==i?Paper:Steel);
                tabText[i].color=page==i?Ink:Muted;
            }
            mapTitle.color=Accent;
            tabText[2].text="БАЗА · "+PlaceName(War.BaseRegion).ToUpper();
            mapTitle.text=page==2?PlaceName(War.BaseRegion).ToUpper():"ГЕФЕСТ";
            mapTurn.text="Ход "+War.turn+"   ·   "+War.Count+" из 11";
            bool yardVisible=page==2 && CityViewOpen;
            nav.gameObject.SetActive(!yardVisible);
            activity.gameObject.SetActive(!yardVisible||Blueprint.Active||YardAlert);
            mapShade.raycastTarget=!yardVisible;
            mapShade.color=yardVisible?Color.clear:Hex(0x0A1218);
            if(!yardVisible)game.ViewCity(null,-1,catalog:page==2 && cityScreen==CityScreen.Buildings);
            mapBalance.text=(page==2&&cityScreen==CityScreen.Buildings?War.BaseAlloy:War.alloy).ToString();
            string alert=War.threat<0?null:"Атака из «"+PlaceName(War.origin)+"» на «"+PlaceName(War.threat)+"» · "+TimeLeft(War.deadline-War.turn+1);
            mapStatus.text=game.SaveProblem??(supplyView?"Сеть врага   /   Доход +"+War.EnemyIncome+" за ход   /   Выйти":alert??(page!=2||PortOverview?supplyReceipt:null)??(page==1?TradeHint():
                page==2?CityStatus():
                !freight&&War.turn==1?"Выберите цель для захвата — Разлом или Полюс":
                War.Owns(10)?"Столица взята. Гефест ваш.":War.EnemyReport()));
            mapStatus.color=game.PendingSave||alert!=null?Ember:
                supplyReceipt!=null?Sea:Muted;
            ArrangeReplay();
            bodyMap.gameObject.SetActive(page!=2&&!garage);
            brief.gameObject.SetActive(page==0);
            basePage.gameObject.SetActive(page==2);
            ledger.gameObject.SetActive(page==1&&!garage);
            hangar.gameObject.SetActive(page==1&&garage);
            ArrangeMap();
            if(page==2){UpdateHQ();return;}
            if(page==1)UpdateTrade();else ShowBriefing();
            RepaintRoads();
        }
        void ArrangeMap()
        {
            safeW=safe.sizeDelta.x;safeH=safe.sizeDelta.y;
            wide=safeW>safeH*1.28f;
            float top=wide?154:248;
            float available=safeH-top-12;
            float mapX=0,mapY=-top*.5f;
            if(wide)
            {
                float factor=Mathf.Min(1,safeW/1530);
                nav.localScale=Vector3.one*factor;
                nav.anchoredPosition=new Vector2(-safeW*.5f+395*factor+16,-86*factor);
                float maxScale=Mathf.Min(1,(safeW-795*factor-48)/776);
                activity.localScale=Vector3.one*maxScale;
                activity.anchoredPosition=new Vector2(safeW*.5f-388*maxScale-15,-74*factor);
            }
            else
            {
                nav.localScale=activity.localScale=Vector3.one;
                nav.anchoredPosition=new Vector2(0,-86);activity.anchoredPosition=new Vector2(0,-205);
            }
            if(page==2 && CityViewOpen)
            {
                top=activity.gameObject.activeSelf?188:112;
                activity.localScale=Vector3.one;
                activity.anchoredPosition=new Vector2(0,-150);
                available=safeH-top-12;
            }
            float sheetH=page==1?TradeHeight:BriefHeight;
            sheetWidth=wide?Mathf.Min(safeW*.53f,790):Mathf.Min(safeW-30,780);
            float deckScale=sheetWidth/780;
            float mapScale;
            if(wide)
            {
                float left=safeW-sheetWidth-36;
                mapScale=Mathf.Min(left/800,available/900);
                mapX=-sheetWidth*.5f-8;
                brief.anchoredPosition=ledger.anchoredPosition=new Vector2((safeW-sheetWidth)*.5f-14,-top*.5f);
            }
            else
            {
                deckScale=Mathf.Min(deckScale,available/(sheetH+470));
                float chart=available-sheetH*deckScale-10;
                mapScale=Mathf.Min((safeW-24)/800,chart/900);
                mapY=safeH*.5f-top-chart*.5f;
                brief.anchoredPosition=ledger.anchoredPosition=new Vector2(0,-safeH*.5f+sheetH*.5f*deckScale+12);
            }
            brief.localScale=ledger.localScale=Vector3.one*deckScale;
            bodyMap.anchoredPosition=new Vector2(mapX,mapY);
            bodyMap.localScale=Vector3.one*mapScale;
            hangar.anchoredPosition=new Vector2(0,-top*.5f+4);
            hangar.localScale=Vector3.one*Mathf.Min((safeW-24)/780,available/920);
            supplyCard.localScale=Vector3.one*Mathf.Min(1,(safeW-24)/756,(safeH-28)/636);
            if(intelCard!=null)intelCard.localScale=Vector3.one*Mathf.Min(1,(safeW-22)/762,(safeH-22)/1010);
            if(page==2)ArrangeCity(top,available);
        }
        void RepaintRoads()
        {
            int[] route=page==1?PreviewPath:null;
            int network=War.EnemyNetwork,cut=supplyView?War.CutOffBy(region):0;
            for(int i=0;i<11;i++)
            {
                bool ours=War.Owns(i),active=War.CanAttack(i)||i==War.threat;
                var tint=i==War.threat?Ember:ours?Sea:active?Amber:Hex(0x98A8B3);
                if(page==1 && !ours)tint=Steel;
                if(page==1 && i==source)tint=Amber;
                if(page==1 && i==destination)tint=Frost;
                if(supplyView&&!ours)tint=(cut&(1<<i))!=0?Amber:(network&(1<<i))!=0?Ember:Muted;
                bool glow=page==0?i==region:i==source||i==destination;
                Paint(nodes[i],glow?tint:Ink,tint);
                nodeIcons[i].color=glow?Ink:tint;
                nodeIcons[i].Mark=page==1&&!ours?Insignia.Lock:i==War.threat?Insignia.Target:
                    War.HasBase(i)?Insignia.Headquarters:i==10?Insignia.Fortress:CampaignState.Foundry(i)?Insignia.Factory:Insignia.Mine;
                nodeNames[i].color=glow?Paper:tint;
                ShowRouteBadge(i,network,glow,tint);
                foreach(int j in Place(i).Links)
                {
                    if(j<=i)continue;
                    bool supply=false;
                    if(route!=null)for(int k=1;k<route.Length;k++)
                        if((route[k-1]==i&&route[k]==j)||(route[k-1]==j&&route[k]==i))supply=true;
                    var l=roads[i,j];
                    bool raid=(i==War.threat&&j==War.origin)||(i==War.origin&&j==War.threat);
                    l.color=supply?Frost:raid?Ember:ours&&War.Owns(j)?Alpha(Sea,.8f):
                        (ours||War.Owns(j))&&page==0?Alpha(Amber,.92f):Alpha(Muted,.52f);
                    if(supplyView)
                    {
                        int pair=(1<<i)|(1<<j);
                        bool connected=(network&pair)==pair;
                        supply=connected;
                        l.color=connected?((cut&pair)!=0?Amber:Ember):Alpha(Steel,.72f);
                    }
                    l.rectTransform.sizeDelta=new Vector2(l.rectTransform.sizeDelta.x,supply||raid?8:4);
                }
            }
            int focus=page==0?region:pickingSource?source:destination;
            current.gameObject.SetActive(focus>=0);
            if(focus>=0)current.anchoredPosition=Coords(focus)+Vector2.up*4;
            RefreshConvoys();
        }
        void DrawBriefing()
        {
            brief=Area(board,"Intelligence",0,0,780,BriefHeight);
            InkShape(brief,Insignia.Plate,Panel,Steel);
            regionArt=ProvinceImage(brief,-233,134,283);
            regionName=Label(brief,"",149,166,433,62,41,Paper,true,TMPro.TextAlignmentOptions.Left);
            regionClass=Label(brief,"",149,114,433,46,25,Muted,false,TMPro.TextAlignmentOptions.Left);
            objective=Label(brief,"",149,73,433,44,24,Amber,true,TMPro.TextAlignmentOptions.Left);
            Line(brief,0,45,720,2,Steel);
            provincePerk=Label(brief,"",0,13,730,43,27,Sea,true);
            regionSummary=Label(brief,"",0,-31,728,44,25,Paper,true);
            regionBonus=Label(brief,"",0,-73,732,45,24,Muted);
            var info=regionInfo=Key(brief,"OpenIntel",-246,-151,235,88,OpenIntelligence);
            Paint(info,Slate,Sea);
            Label(info.rectTransform,"СВОДКА",0,0,214,60,28,Sea,true);
            regionAction=Key(brief,"RegionAction",-76,-151,204,88,()=>{
                if(War.PendingTruck>=0||!War.Owns(region))return;
                if(War.threat==region)OpenRegionBase();
                else BaseRoutes(region,false);
            });
            Paint(regionAction,Slate,Sea);
            regionActionText=Label(regionAction.rectTransform,"",0,0,194,62,25,Sea,true);
            order=Key(brief,"Orders",124,-151,478,88,OrderRegion);
            orderCaption=Label(order.rectTransform,"",0,0,459,70,27,Ink,true);
        }
        void ShowBriefing()
        {
            var node=Place(region);
            // The convoy panel temporarily blocks actions, not the underlying regional forecast.
            bool own=War.Owns(region),defend=War.threat==region,play=War.CanAttack(region)||defend;
            regionName.text=node.Name.ToUpper();
            regionClass.text=node.Terrain;
            for(int i=0;i<CampaignState.Tree.Length;i++)
                if(CampaignState.Tree[i].Region==region && !War.Learned(i))
                    regionClass.text=node.Terrain+"   /   "+War.TechName(i);
            regionArt.texture=ProvinceTexture(region);
            provincePerk.color=own?Sea:Amber;
            provincePerk.text=region==0&&!War.CaravansUnlocked?"Здесь можно строить и улучшать здания":CampaignState.Advantages[region];
            objective.color=defend?Ember:own?Sea:play?Amber:Muted;
            objective.text=defend?"ПОД УДАРОМ":own?"НАШ РЕГИОН":play?"ДОСТУПЕН":"ЗА ФРОНТОМ";
            bool reinforced=War.Reinforced(region);
            if(reinforced)objective.text="СИЛЬНЫЙ ГАРНИЗОН";
            if(!own)objective.text+=EnemyTag(region);
            bool actions=own&&!supplyView&&War.CaravansUnlocked;
            regionAction.gameObject.SetActive(actions);
            regionInfo.rectTransform.anchoredPosition=new Vector2(actions?-278:-246,-151);
            regionInfo.rectTransform.sizeDelta=new Vector2(actions?171:235,88);
            order.rectTransform.anchoredPosition=new Vector2(actions?201:124,-151);
            order.rectTransform.sizeDelta=new Vector2(actions?326:478,88);
            orderCaption.rectTransform.sizeDelta=new Vector2(actions?312:459,70);
            regionActionText.text=defend?(War.HasBase(region)?"К БАЗЕ":"ОСНОВАТЬ"):"КАРАВАНЫ";
            if(own&&!defend)objective.text=War.HasBase(region)?"БАЗА   /   УР. "+War.BaseRank(region):"ОСНОВАНИЕ БАЗЫ БЕСПЛАТНО";
            if(supplyView){ShowNetwork();return;}
            if(play)
            {
                var n=War.Staging(region);
                var power=Match.RegionPressure(War,region);
                string forces=reinforced?(War.team==0?"   /   Копи и 3 лагеря":"   /   Рудник и 2 казармы"):"";
                regionSummary.text=defend?"Удержите штаб 1:45 или уничтожьте штаб врага":
                    $"Враг · {Opponents[War.EnemyPlan(region)]}   /   {Mathf.Max(0,game.Rules.opening+power)} феррита{forces}";
                regionBonus.text=$"Склад «{PlaceName(n)}»    +{War.StockBonus(region)} феррита    +{War.DefenseArmor(region)}% штабу";
                orderCaption.text=(defend?"ЗАЩИТА":CancelsAttack(region)?"СОРВАТЬ АТАКУ":"НАСТУПАТЬ")+"   /   +"+War.Reward(region)+" СПЛАВА";
            }
            else if(own)
            {
                regionSummary.text=$"{(region==0?"Казна":"Склад")}   {War.Stock(region,true)} сплава     /     Феррит   {War.ore[region]} из {War.CapacityAt(region)}";
                regionBonus.text=$"За ход    +{War.Yield(region)} · {CampaignState.Goods(region)}     /     Гарнизон    {War.Retained(region)}";
                orderCaption.text=War.HasBase(region)?"ОТКРЫТЬ БАЗУ":"ОСНОВАТЬ БАЗУ";
            }
            else
            {
                regionSummary.text="Для наступления нужен соседний регион";
                var near=PlaceName(node.Links[0]);
                for(int i=1;i<node.Links.Length;i++)near+=", "+PlaceName(node.Links[i]);
                regionBonus.text="Соседи · "+near;
                orderCaption.text="ПОКАЗАТЬ ЦЕЛЬ";
            }
            Paint(order,defend?Ember:own?Sea:play?Accent:Muted,Paper);
        }
        void OrderRegion()
        {
            if(War.PendingTruck>=0)return;
            if(supplyView){Page(0);return;}
            if(War.CanPlay(region)){game.Operation(region);if(game.Phase==3)UpdateBoard();return;}
            if(!War.Owns(region)){region=War.KeyRegion;UpdateBoard();return;}
            OpenRegionBase();
        }

        void OpenRegionBase()
        {
            if(!War.HasBase(region))
            {
                if(!War.FoundBase(region))return;
                game.SaveChanges();
            }
            if(War.SelectBase(region))Page(2);
        }
    }
}
