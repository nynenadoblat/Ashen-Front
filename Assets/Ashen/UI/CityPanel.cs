using UnityEngine;
using TextLabel=TMPro.TextMeshProUGUI;
using Align=TMPro.TextAlignmentOptions;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        static readonly Insignia[] CityIcons={
            Insignia.Headquarters,Insignia.Laboratory,Insignia.Foundry,Insignia.Barracks,
            Insignia.Factory,Insignia.Drop,Insignia.Target,Insignia.Crystal
        };
        static readonly Insignia[] DiscoveryIcons={
            Insignia.Crystal,Insignia.Drop,Insignia.Mine,Insignia.Infantry,Insignia.Fortress,
            Insignia.Barracks,Insignia.Engineering,Insignia.Factory,Insignia.Armour
        };
        static readonly string[] Tier={"","I","II","III","IV"};
        enum CityScreen { Yard, Buildings, Research, Squad }
        enum WorkOrder { Build, Upgrade }
        CityScreen cityScreen;
        WorkOrder workOrder;
        bool labelsVisible,fromCatalog;
        int site=-1,discovery;
        bool CityViewOpen=>cityScreen==CityScreen.Yard;
        public bool CityInput=>game.Phase==3 && page==2 && CityViewOpen && War.PendingTruck<0 &&
            !resetPanel.gameObject.activeSelf && !raidLayer.gameObject.activeSelf && !supplyLayer.gameObject.activeSelf;

        RectTransform yard,academy,cityDetails,resetPanel,cityFade,cityDock,cityTools,catalog,squadPage,labels;
        FrontGlyph cityAction,infoMark,restartKey,siteLink,nameToggle;
        FrontGlyph expandKey;
        bool HasExpansion=>War.HasLand(0)||War.HasLand(1)||War.HasLand(2)||War.HasLand(3);
        TextLabel cityName,cityEffect,cityProgress,cityPrice,stageLabel,linkTitle,catalogNote;
        RectTransform catalogTitle,catalogBack;
        readonly FrontGlyph[] plaques=new FrontGlyph[8],lots=new FrontGlyph[8];
        readonly UnityEngine.UI.RawImage[] buildingArt=new UnityEngine.UI.RawImage[8];
        readonly RectTransform[] toolButtons=new RectTransform[3];
        Texture2D facilityAtlas;
        int facilityTeam=-1;
        readonly TextLabel[] lotTitles=new TextLabel[8],buildingNames=new TextLabel[8],
            buildingEffects=new TextLabel[8],buildingPrices=new TextLabel[8];
        readonly FrontGlyph[] filters=new FrontGlyph[3];
        readonly TextLabel[] filterTitles=new TextLabel[3];
        readonly FrontGlyph[] nodesTech=new FrontGlyph[9],iconsTech=new FrontGlyph[9],linksTech=new FrontGlyph[9];
        readonly FrontGlyph[] knownMarks=new FrontGlyph[9];
        readonly TextLabel[] techNames=new TextLabel[9],reqNames=new TextLabel[9];
        UnityEngine.UI.RawImage prototype;

        void CityHome()
        {
            Blueprint.Reset();
            site=-1;
            fromCatalog=false;
            cityScreen=CityScreen.Yard;
            UpdateBoard();
            game.ReturnToYard();
        }
        public void PickCitySite(int index)
        {
            if(!CityInput)return;
            if(index<0){if(site>=0)CityHome();return;}
            InspectSite(index,false);
        }
        void InspectSite(int index,bool catalogOrigin)
        {
            fromCatalog=catalogOrigin;
            if(War.FacilityLevel(index)==0){StartPlan(index);return;}
            site=index;
            cityScreen=CityScreen.Yard;
            UpdateBoard();
        }
        public void PickCityTruck(int model)
        {
            if(!CityInput||!War.CaravansUnlocked)return;
            truckId=model;
            Page(1);
        }
        public void OpenCitySquad()=>ShowCityScreen(CityScreen.Squad);
        void CloseCitySquad()=>CityHome();
        void ShowCityScreen(CityScreen next)
        {
            if(page!=2||War.PendingTruck>=0)return;
            Blueprint.Reset();
            site=-1;
            cityScreen=next;
            UpdateBoard();
        }
        string CityStatus()=>cityScreen switch{
            CityScreen.Squad=>"Общий отряд   ·   Оплата из казны Причала",
            CityScreen.Research=>"Общие технологии   ·   Оплата из казны Причала",
            CityScreen.Buildings=>War.BaseRegion==0?"Казна   ·   "+War.BaseAlloy+" сплава   /   Стройка без расхода хода":
                $"Местный склад   ·   {War.BaseAlloy} сплава   /   {War.ore[War.BaseRegion]} феррита",
            _=>Blueprint.Expanding?"Выберите сторону расширения":
                Blueprint.Placing?"Коснитесь земли или перетащите здание":site<0?(War.CaravansUnlocked?"Выберите здание, машину или отряд":"Выберите здание или отряд"):"По дороге от ворот к зданию едет техника"
        };
        void DrawHeadquarters()
        {
            basePage=Fill(board,"HighCommand");
            basePage.SetSiblingIndex(nav.GetSiblingIndex());
            cityFade=Fill(basePage,"CityFade");
            Fade(cityFade,true,195,.76f);Fade(cityFade,false,195,.78f);
            yard=Area(basePage,"City",0,0,780,756);
            labels=Fill(basePage,"SiteLabels");
            for(int i=0;i<8;i++)
            {
                var plate=plaques[i]=Glyph(labels,Insignia.Plate,0,0,208,44,Alpha(Ink,.93f),Steel);
                lotTitles[i]=Label(plate.rectTransform,"",0,0,198,40,24,Paper,true);
            }
            DrawPortHud();
            DrawDiscoveries();
            DrawBuildingCatalog();
            DrawPlanning();
            squadPage=Area(basePage,"Armory",0,0,780,1040);
            DrawSquad(squadPage);
            cityDetails=Area(basePage,"CityInspector",0,0,780,414);
            var info=Area(cityDetails,"Information",0,-43,780,328);
            InkShape(info,Insignia.Plate,Panel,Steel).raycastTarget=true;
            infoMark=Glyph(info,Insignia.Headquarters,-326,98,70,70,Amber);
            cityName=Label(info,"",-43,99,464,62,38,Paper,true,Align.Left);
            stageLabel=Label(info,"",278,98,176,58,26,Sea,true);
            cityEffect=Label(info,"",0,29,731,53,28,Paper,true);
            cityProgress=Label(info,"",0,-20,731,46,25,Muted);
            cityAction=Key(info,"Invest",0,-99,716,90,Invest);
            cityPrice=Label(cityAction.rectTransform,"",0,0,681,60,29,Ink,true);
            var back=Key(cityDetails,"CloseDetails",-263,166,249,77,()=>{
                if(CityViewOpen && fromCatalog)ShowCityScreen(CityScreen.Buildings);
                else CityHome();
            });
            Label(back.rectTransform,"НАЗАД",0,0,229,53,26,Paper,true);
            relocate=Key(cityDetails,"Relocate",0,166,253,77,()=>StartPlan(site));
            Label(relocate.rectTransform,"ПЕРЕНЕСТИ",0,13,237,36,26,Amber,true);
            Label(relocate.rectTransform,"Бесплатно",0,-18,237,31,22,Paper);
            siteLink=Key(cityDetails,"OpenFacility",263,166,249,77,UseFacility);
            linkTitle=Label(siteLink.rectTransform,"",0,0,230,51,26,Sea,true);
            restartKey=Key(catalog,"ResetCompleted",0,-516,724,76,()=>resetPanel.gameObject.SetActive(true));
            Label(restartKey.rectTransform,"НОВАЯ КАМПАНИЯ",0,0,656,60,26,Paper,true);
            resetPanel=Fill(atlas,"ConfirmCampaignReset");
            InkShape(resetPanel,Insignia.Solid,Alpha(Ink,.87f)).raycastTarget=true;
            var prompt=Area(resetPanel,"NewCampaign",0,0,754,337);
            InkShape(prompt,Insignia.Plate,Panel,Steel).raycastTarget=true;
            Label(prompt,"НАЧАТЬ ЗАНОВО?",0,98,704,62,42,Paper,true);
            Label(prompt,"Пропадут регионы, маршруты и улучшения этой фракции.",0,25,709,58,25,Muted);
            var cancel=Key(prompt,"RetainCampaign",-172,-87,315,93,()=>resetPanel.gameObject.SetActive(false));
            Label(cancel.rectTransform,"ОТМЕНА",0,0,275,60,27,Paper,true);
            var accept=Key(prompt,"EraseCampaign",172,-87,315,93,()=>{game.RestartCampaign();EnterMap();});
            Label(accept.rectTransform,"СБРОСИТЬ",0,0,275,60,27,Ember,true);
        }

        void DrawDiscoveries()
        {
            academy=Area(basePage,"TechTree",0,0,780,756);
            string[] names={"ДОБЫЧА","ВОЙСКА","ТЕХНИКА"};
            for(int column=0;column<3;column++)
            {
                float x=258*(column-1);
                Label(academy,names[column],x,341,240,54,28,Amber,true);
                for(int row=0;row<3;row++)
                {
                    int index=3*column+row;
                    float y=218-row*243;
                    if(row>0)
                    {
                        var link=linksTech[index]=Line(academy,x,y+122,6,71,Steel);
                        var arrow=Glyph(link.rectTransform,Insignia.Play,0,-8,28,28,Paper);
                        arrow.rectTransform.localEulerAngles=new Vector3(0,0,-90);
                    }
                    var key=nodesTech[index]=Key(academy,"Tech"+index,x,y,239,184,()=>{discovery=index;UpdateBoard();});
                    var card=key.rectTransform;
                    knownMarks[index]=Glyph(card,Insignia.Check,86,60,36,36,Sea);
                    iconsTech[index]=Glyph(card,DiscoveryIcons[index],0,48,60,60,Sea);
                    techNames[index]=Label(card,"",0,-10,221,53,29,Paper,true);
                    reqNames[index]=Label(card,"",0,-55,211,43,24,Muted);
                    if(index==CampaignState.Flagship)
                    {
                        prototype=Area(card,"Flagship",0,46,88,88).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                        prototype.raycastTarget=false;
                        iconsTech[index].gameObject.SetActive(false);
                    }
                }
            }
        }

        void DrawBuildingCatalog()
        {
            catalog=Area(basePage,"BuildingCatalog",0,0,780,1120);
            catalogTitle=Label(catalog,"ЗДАНИЯ БАЗЫ",-72,506,585,67,39,Paper,true,Align.Left).rectTransform;
            var close=Key(catalog,"CloseCatalog",342,506,84,80,CityHome);
            catalogBack=close.rectTransform;
            Glyph(close.rectTransform,Insignia.Close,0,0,41,41,Paper);
            string[] orders={"ПОСТРОИТЬ","УЛУЧШИТЬ","РАСШИРИТЬ"};
            for(int i=0;i<3;i++)
            {
                int index=i;
                var key=filters[i]=Key(catalog,"Work"+i,260*(i-1),406,252,85,()=>{
                    if(index==2){fromCatalog=true;ChooseLand();return;}
                    workOrder=(WorkOrder)index;RefreshCatalog();
                });
                filterTitles[i]=Label(key.rectTransform,orders[i],0,0,236,56,28,Paper,true);
            }
            catalogNote=Label(catalog,"",0,319,762,56,26,Muted);
            for(int i=0;i<8;i++)
            {
                int index=i;
                var cell=lots[i]=Key(catalog,"Facility"+i,0,0,770,88,()=>InspectSite(index,true));
                var t=cell.rectTransform;
                var art=buildingArt[i]=Area(t,"Model",-307,0,132,132).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                art.raycastTarget=false;
                art.uvRect=new Rect((i%4)*.25f,(1-i/4)*.5f,.25f,.5f);
                buildingNames[i]=Label(t,"",-53,20,371,42,30,Paper,true,Align.Left);
                buildingEffects[i]=Label(t,"",49,-20,575,39,25,Muted,false,Align.Left);
                buildingPrices[i]=Label(t,"",234,20,190,41,26,Sea,true,Align.Right);
                Glyph(t,Insignia.Arrow,353,3,30,30,Paper);
            }
        }
        WorkOrder OrderFor(int i)=>War.FacilityLevel(i)==0?WorkOrder.Build:WorkOrder.Upgrade;
        bool NoOrders(WorkOrder kind)
        {
            for(int i=0;i<lots.Length;i++)if(OrderFor(i)==kind)return false;
            return true;
        }
        string Benefit(int id,int level)=>id switch{
            0=>"Прочность полевого штаба   +"+15*(level-1)+"%",
            1=>"Скорость исследований в бою   +"+15*(level-1)+"%",
            2=>(War.BaseRegion==0?"Добыча в каждом регионе   +":"Местная добыча   +")+5*level+" за ход",
            3=>"Бойцы на старте операции   +"+(level-1),
            4=>"Скорость выпуска техники   +"+8*level+"%",
            5=>"Феррит на старте операции   +"+25*level,
            6=>(War.BaseRegion==0?"Сплав за каждую победу   +":"Сплав за победу отсюда   +")+10*level,
            _=>"Лимит каждого ресурса на складе   "+((War.BaseRegion==0?CampaignState.DepotLimit:War.Capacity)+50*level)
        };
        void RefreshCatalog()
        {
            if(facilityTeam!=War.team)
            {
                facilityTeam=War.team;
                facilityAtlas=Resources.Load<Texture2D>("Armory/Facilities"+facilityTeam);
                if(!facilityAtlas)throw new System.InvalidOperationException("Нет миниатюр зданий базы");
            }
            for(int i=0;i<filters.Length;i++)
            {
                bool chosen=(int)workOrder==i;
                Paint(filters[i],chosen?Accent:Panel,chosen?Paper:Steel);
                filterTitles[i].color=chosen?Ink:Paper;
            }
            bool more=HasExpansion;
            filters[2].GetComponent<UnityEngine.UI.Button>().interactable=more;
            filterTitles[2].text=more?"РАСШИРИТЬ":"ЗЕМЛЯ ОСВОЕНА";
            filterTitles[2].color=more?Amber:Muted;
            int row=0,count=0;
            for(int i=0;i<lots.Length;i++)if(OrderFor(i)==workOrder)count++;
            float step=wide?Mathf.Min(193,536f/Mathf.Max(1,(count+1)/2)):Mathf.Min(184,752f/Mathf.Max(1,count));
            for(int i=0;i<lots.Length;i++)
            {
                bool visible=OrderFor(i)==workOrder;
                lots[i].gameObject.SetActive(visible);
                if(!visible)continue;
                lots[i].rectTransform.sizeDelta=new Vector2(770,step-8);
                float x=wide&&count>1?(row%2==0?-394:394):0;
                lots[i].rectTransform.anchoredPosition=new Vector2(x,(wide?140:282)-step*(.5f+(wide?row/2:row)));
                row++;
                buildingArt[i].texture=facilityAtlas;
                buildingArt[i].rectTransform.sizeDelta=Vector2.one*Mathf.Min(step-13,133);
                float space=Mathf.Min(step*.16f,28);
                buildingNames[i].rectTransform.anchoredPosition=new Vector2(-53,space);
                buildingEffects[i].rectTransform.anchoredPosition=new Vector2(49,-space);
                buildingPrices[i].rectTransform.anchoredPosition=new Vector2(234,space);
                int level=War.FacilityLevel(i),cost=War.BuildCost(i);
                bool max=level==War.FacilityMax(i);
                buildingNames[i].text=CampaignState.Facilities[i]+(level==0?"":"   "+Tier[level]);
                buildingEffects[i].text=Benefit(i,max?level:level+1);
                buildingPrices[i].text=max?"Максимум":cost+" сплава";
                buildingPrices[i].color=max?Muted:cost>War.BaseAlloy?Ember:Sea;
            }
            catalogNote.text=workOrder==WorkOrder.Build ?
                (row>0?War.BaseRegion==0?"Выберите здание, затем место для него на базе":"Местные бонусы действуют при снабжении из этого региона":"Все здания построены. Перенос доступен в «Улучшить»"):
                "Выберите здание для переноса или улучшения";
        }
        void UseFacility()
        {
            if(cityScreen==CityScreen.Research){InspectSite(CampaignState.Tree[discovery].Facility,false);return;}
            switch(site)
            {
                case 0:region=War.BaseRegion;Page(0);break;
                case 1:ShowCityScreen(CityScreen.Research);break;
                case 3:case 4:OpenCitySquad();break;
                case 2:case 5:case 7:
                    if(War.CaravansUnlocked)BaseRoutes(War.BaseRegion,true);
                    else {region=War.BaseRegion;Page(0);}
                    break;
                default:CityHome();break;
            }
        }
        void ArrangeCity(float top,float available)
        {
            var mid=new Vector2(0,-top*.5f);
            ArrangeSquad();
            catalog.sizeDelta=wide?new Vector2(1580,810):new Vector2(780,1120);
            catalogTitle.anchoredPosition=wide?new Vector2(-475,349):new Vector2(-72,506);
            catalogBack.anchoredPosition=wide?new Vector2(735,349):new Vector2(342,506);
            catalogNote.rectTransform.anchoredPosition=new Vector2(0,wide?174:319);
            restartKey.rectTransform.anchoredPosition=wide?new Vector2(270,349):new Vector2(0,-516);
            for(int i=0;i<filters.Length;i++)
            {
                var key=filters[i].rectTransform;
                key.sizeDelta=new Vector2(wide?476:252,85);
                key.anchoredPosition=new Vector2((wide?500:260)*(i-1),wide?256:406);
            }
            if(cityScreen==CityScreen.Buildings)RefreshCatalog();
            void Fit(RectTransform panel)
            {
                panel.anchoredPosition=mid;
                panel.localScale=Vector3.one*Mathf.Min((safeW-22)/panel.sizeDelta.x,available/panel.sizeDelta.y);
            }
            Fit(squadPage);
            Fit(catalog);
            float dockScale=Mathf.Min(1,(safeW-20)/780);
            ArrangePortHud();
            planPanel.localScale=Vector3.one*dockScale;
            planPanel.anchoredPosition=new Vector2(0,-safeH*.5f+12+150*dockScale);
            float frameW=safeW,frameH=available-136*dockScale;
            float dx=0,dy=mid.y+68*dockScale;
            if(Blueprint.Active)
            {
                if(wide)
                {
                    float size=Mathf.Min(dockScale,safeW*.44f/780);
                    planPanel.localScale=Vector3.one*size;
                    planPanel.anchoredPosition=new Vector2(safeW*.5f-390*size-14,mid.y);
                    frameW=safeW-780*size-38;
                    frameH=available;
                    dx=-390*size-6;
                    dy=mid.y;
                }
                else
                {
                    float size=Mathf.Min(dockScale,available/793);
                    planPanel.localScale=Vector3.one*size;
                    planPanel.anchoredPosition=new Vector2(0,-safeH*.5f+12+150*size);
                    frameH=available-312*size;
                    dy=mid.y+156*size;
                }
            }
            else if(site>=0||cityScreen==CityScreen.Research)
            {
                float ds;
                if(wide)
                {
                    float right=Mathf.Min(safeW*.46f,780);
                    ds=Mathf.Min(right/780,available/414);
                    frameW=safeW-right-48;frameH=available;
                    dx=-right*.5f-5;dy=mid.y;
                    cityDetails.anchoredPosition=new Vector2((safeW-right)*.5f-12,dy);
                }
                else
                {
                    ds=Mathf.Min((safeW-24)/780,available/950);
                    frameH=available-414*ds-10;
                    dy=safeH*.5f-top-frameH*.5f;
                    cityDetails.anchoredPosition=new Vector2(0,-safeH*.5f+12+207*ds);
                }
                cityDetails.localScale=Vector3.one*ds;
            }
            yard.sizeDelta=new Vector2(frameW,frameH);
            yard.anchoredPosition=academy.anchoredPosition=new Vector2(dx,dy);
            academy.localScale=Vector3.one*Mathf.Min((frameW-14)/780,frameH/756);
            bool hasPanel=Blueprint.Active || site>=0;
            bool besideYard=wide && hasPanel;
            cityTools.localScale=Vector3.one*.92f;
            for(int i=0;i<toolButtons.Length;i++)
                toolButtons[i].anchoredPosition=hasPanel?new Vector2((i-1)*86,0):new Vector2(0,(1-i)*86);
            if(besideYard)
            {
                var controls=Blueprint.Active?planPanel:cityDetails;
                cityTools.anchoredPosition=controls.anchoredPosition+
                    Vector2.up*(controls.sizeDelta.y*controls.localScale.y*.5f+52);
            }
            else if(hasPanel)
            {
                cityTools.anchoredPosition=new Vector2(0,dy-frameH*.5f+49);
                yard.sizeDelta=new Vector2(frameW,Mathf.Max(100,frameH-94));
                yard.anchoredPosition+=Vector2.up*47;
            }
            else
            {
                float inset=YardAlert?320:236;
                cityTools.anchoredPosition=new Vector2(safeW*.5f-56,Mathf.Min(safeH*.5f-inset,safeH*.30f));
            }
        }
        void LateUpdate()
        {
            if(PortOverview && suggestedLot>=0)
            {
                var point=game.CityGroundScreen(quickPoint);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(yard,point,null,out var loc);
                var rect=yard.rect;
                var inside=point.z>0 && loc.x>rect.xMin+45 && loc.x<rect.xMax-225 &&
                    loc.y>rect.yMin+60 && loc.y<rect.yMax-68;
                if(inside)lotButton.position=new Vector3(point.x,point.y,0);
                if(lotButton.gameObject.activeSelf!=inside)lotButton.gameObject.SetActive(inside);
            }
            if(!labels || !labels.gameObject.activeInHierarchy)return;
            for(int i=0;i<8;i++)
            {
                Vector3 p=game.CitySiteScreen(i);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(yard,p,null,out var local);
                var bounds=yard.rect;
                bool visible=War.FacilityLevel(i)>0 && p.z>0 && local.x>bounds.xMin && local.x<bounds.xMax &&
                    local.y>bounds.yMin+25 && local.y<bounds.yMax-25;
                var plate=plaques[i].rectTransform;
                if(visible)
                {
                    local.x=Mathf.Clamp(local.x,bounds.xMin+110,bounds.xMax-110);
                    var at=local+yard.anchoredPosition;
                    for(int j=0;j<i;j++)
                    {
                        var other=plaques[j].rectTransform;
                        if(!other.gameObject.activeSelf)continue;
                        var diff=at-other.anchoredPosition;
                        if(Mathf.Abs(diff.x)<211 && Mathf.Abs(diff.y)<47)
                            at.y=other.anchoredPosition.y+(diff.y>0?47:-47);
                    }
                    plate.anchoredPosition=at;
                }
                if(plate.gameObject.activeSelf!=visible)plate.gameObject.SetActive(visible);
            }
        }
        void UpdateHQ()
        {
            bool tech=cityScreen==CityScreen.Research;
            bool idle=CityViewOpen&&site<0&&!Blueprint.Active;
            planPanel.gameObject.SetActive(Blueprint.Active);
            relocate.gameObject.SetActive(!tech);
            UpdatePortHud(idle);
            cityFade.gameObject.SetActive(CityViewOpen);
            yard.gameObject.SetActive(CityViewOpen);
            cityTools.gameObject.SetActive(CityViewOpen);
            labels.gameObject.SetActive(idle&&labelsVisible);
            cityDock.gameObject.SetActive(idle);
            cityDetails.gameObject.SetActive(tech||site>=0);
            academy.gameObject.SetActive(tech);
            restartKey.gameObject.SetActive(War.Owns(CampaignState.Capital));
            catalog.gameObject.SetActive(cityScreen==CityScreen.Buildings);
            squadPage.gameObject.SetActive(cityScreen==CityScreen.Squad);
            if(cityScreen==CityScreen.Squad){RefreshSquad();return;}
            if(cityScreen==CityScreen.Buildings)return;
            if(tech)
            {
                linkTitle.text=CampaignState.Facilities[CampaignState.Tree[discovery].Facility].ToUpper();
                ShowDiscovery();
                return;
            }
            game.ViewCity(yard,site);
            if(Blueprint.Active){RefreshPlan();return;}

            if(idle)
            {
                for(int i=0;i<8;i++)
                {
                    int t=War.FacilityLevel(i);
                    lotTitles[i].text=CampaignState.Facilities[i]+" "+Tier[t];
                    lotTitles[i].color=t>0?Paper:Amber;
                }
                return;
            }
            ShowDistrict();
        }
        void ShowDistrict()
        {
            int level=War.FacilityLevel(site),price=War.BuildCost(site);
            bool max=level==War.FacilityMax(site);
            infoMark.Mark=CityIcons[site];infoMark.color=Amber;
            stageLabel.color=Sea;
            cityName.text=CampaignState.Facilities[site].ToUpper();
            stageLabel.text="УР. "+level+" / "+War.FacilityMax(site);
            linkTitle.text=site switch{0=>"КАРТА МИРА",1=>"ТЕХНОЛОГИИ",3 or 4=>"К ОТРЯДУ",6=>"К БАЗЕ",_=>War.CaravansUnlocked?"КАРАВАНЫ":"КАРТА МИРА"};
            cityEffect.text=(max?"Сейчас   ·   ":"После улучшения   ·   ")+Benefit(site,max?level:level+1);
            cityProgress.text=max?"Достигнут максимальный уровень":"Сейчас   ·   "+Benefit(site,level);
            bool poor=War.BaseAlloy<price;
            if(poor)cityProgress.text="Не хватает "+(price-War.BaseAlloy)+" сплава";
            cityProgress.color=poor?Ember:Muted;
            SetAction(max?"МАКСИМАЛЬНЫЙ УРОВЕНЬ":"УЛУЧШИТЬ   /   "+price+" СПЛАВА",!max&&!poor);
        }
        void SetAction(string caption,bool active)
        {
            cityPrice.text=caption;
            Paint(cityAction,active?Accent:Well,active?Paper:Steel);
            cityPrice.color=active?Ink:Muted;
            cityAction.GetComponent<UnityEngine.UI.Button>().interactable=active;
        }
        void ShowDiscovery()
        {
            prototype.texture=LoadChart("Flagship"+game.Team);
            for(int i=0;i<9;i++)
            {
                bool done=War.Learned(i),ready=War.ResearchLock(i)==null,chosen=discovery==i;
                var color=done?Sea:ready?Amber:Muted;
                if(i%3!=0)linksTech[i].color=War.Learned(i-1)?Sea:Steel;
                Paint(nodesTech[i],chosen?Slate:done?Hex(0x123431):Well,chosen?Amber:done?Sea:Steel);
                knownMarks[i].gameObject.SetActive(done);
                iconsTech[i].color=reqNames[i].color=color;
                techNames[i].text=War.TechName(i);
                techNames[i].color=chosen||done||ready?Paper:Muted;
                reqNames[i].text=done?"Изучено":CampaignState.Tree[i].Price+" сплава";
            }
            var node=CampaignState.Tree[discovery];
            string reason=War.ResearchLock(discovery);
            bool learned=War.Learned(discovery);
            infoMark.Mark=DiscoveryIcons[discovery];infoMark.color=learned?Sea:Amber;
            cityName.text=War.TechName(discovery).ToUpper();
            stageLabel.text=learned?"ИЗУЧЕНО":reason==null?"ДОСТУПНО":"ЗАКРЫТО";
            stageLabel.color=learned?Sea:reason==null?Amber:Muted;
            cityEffect.text=node.Effect;
            cityProgress.text=learned?"Действует во всех следующих операциях":reason??"Доступно для изучения в лаборатории";
            cityProgress.color=learned?Sea:reason==null?Muted:Amber;
            if(learned)SetAction("К БАЗЕ",true);
            else if(reason==null)SetAction("ИЗУЧИТЬ     /     "+node.Price+" СПЛАВА",true);
            else if(discovery%3!=0&&!War.Learned(discovery-1))SetAction("К ПРЕДЫДУЩЕЙ ТЕХНОЛОГИИ",true);
            else if(node.Region>=0&&!War.Owns(node.Region))SetAction("ПОКАЗАТЬ НА КАРТЕ",true);
            else if(!War.ResearchFacility(node))SetAction("К ЗДАНИЮ",true);
            else SetAction("НУЖНО "+node.Price+" СПЛАВА",false);
        }
        void Invest()
        {
            if(game.Phase!=3||page!=2||War.PendingTruck>=0)return;
            if(cityScreen==CityScreen.Research)
            {
                if(War.Learned(discovery)){CityHome();return;}
                var node=CampaignState.Tree[discovery];
                if(discovery%3!=0&&!War.Learned(discovery-1)){discovery--;UpdateBoard();return;}
                if(node.Region>=0&&!War.Owns(node.Region)){region=node.Region;Page(0);return;}
                if(!War.ResearchFacility(node)){InspectSite(node.Facility,false);return;}
                if(!War.Research(discovery))return;
            }
            else
            {
                if(site<0||!CityViewOpen)return;
                if(!War.Build(site))return;
                workOrder=OrderFor(site);
            }
            game.SaveChanges();game.CityBuilt();UpdateBoard();
        }
    }
}
