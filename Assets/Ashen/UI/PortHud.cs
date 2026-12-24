using UnityEngine;
using Caption = TMPro.TextMeshProUGUI;
using Align = TMPro.TextAlignmentOptions;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        RectTransform portHeader, portLab, lotButton;
        FrontGlyph portEmblem;
        static readonly int[] SuggestedOrder={5,2,4,7,6};
        Caption portName,portProgress,portMetal,portSource;
        readonly RectTransform[] portKeys=new RectTransform[4],portArt=new RectTransform[4],portWords=new RectTransform[4];
        int suggestedLot=-1;
        Vector2Int quickPoint;
        bool useQuickPoint;
        bool YardAlert=>game.SaveProblem!=null || War.threat>=0 || PortOverview&&supplyReceipt!=null;
        bool PortOverview=>game && game.Phase==3 && page==2 && CityViewOpen && !Blueprint.Active && site<0;

        void OpenBuildings()
        {
            workOrder=NoOrders(WorkOrder.Build)?WorkOrder.Upgrade:WorkOrder.Build;
            ShowCityScreen(CityScreen.Buildings);
        }

        void DrawPortHud()
        {
            lotButton=Area(basePage,"QuickBuild",0,0,68,68);
            var lotSign=InkShape(lotButton,Insignia.Plate,Ink,Amber);
            Interactive(lotSign,()=>{OpenBuildings();useQuickPoint=true;});
            Glyph(lotButton,Insignia.Plus,0,0,48,48,Amber);

            portHeader=Area(basePage,"PortStatus",0,0,432,94,.0f,1);
            nameToggle=Key(portHeader,"Names",-91,0,250,92,()=>{
                labelsVisible=!labelsVisible;
                UpdateHQ();
            });
            portEmblem=Glyph(nameToggle.rectTransform,Insignia.Sisters,-82,2,61,65,Amber);
            portName=Label(nameToggle.rectTransform,"",37,17,163,40,31,Amber,true,Align.Left);
            portProgress=Label(nameToggle.rectTransform,"",36,-19,162,35,21,Paper,false,Align.Left);
            var cash=Glyph(portHeader,Insignia.Plate,129,0,164,92,Ink,Steel);
            Glyph(cash.rectTransform,Insignia.Alloy,-47,0,51,51,Amber);
            portMetal=Label(cash.rectTransform,"",27,16,95,40,32,Paper,true);
            portSource=Label(cash.rectTransform,"Сплав",27,-19,98,32,22,Muted,true);

            var research=Key(basePage,"Discoveries",0,0,234,77,()=>ShowCityScreen(CityScreen.Research));
            portLab=research.rectTransform;
            Paint(research,Ink,Steel);
            Glyph(portLab,Insignia.Laboratory,-87,0,42,42,Amber);
            Label(portLab,"Технологии",21,0,170,46,25,Paper,true);

            cityTools=Area(basePage,"Camera",0,0,80,248);
            var zin=Key(cityTools,"ZoomIn",0,86,76,76,()=>game.CityZoom(.8f));
            Glyph(zin.rectTransform,Insignia.Plus,0,0,43,43,Paper);
            var zout=Key(cityTools,"ZoomOut",0,0,76,76,()=>game.CityZoom(1.25f));
            Line(zout.rectTransform,0,0,34,5,Paper);
            var all=Key(cityTools,"CityOverview",0,-86,76,76,()=>{
                if(Blueprint.Active)game.CityOverview();
                else if(site>=0){CityHome();game.CityOverview();}
                else game.FramePerimeter();
            });
            Glyph(all.rectTransform,Insignia.Target,0,0,45,45,Paper);
            toolButtons[0]=zin.rectTransform;toolButtons[1]=zout.rectTransform;toolButtons[2]=all.rectTransform;
            foreach(var t in toolButtons)Paint(t.GetComponent<FrontGlyph>(),Alpha(Ink,.93f),Steel);

            baseSupply=Key(basePage,"BaseSupply",0,0,202,66,OpenSupply);
            Paint(baseSupply,Ink,Sea);
            Label(baseSupply.rectTransform,"Ход без боя",0,0,188,50,24,Sea,true);
            expandKey=Key(basePage,"ExpandBase",0,0,184,66,OpenExpansion);
            Paint(expandKey,Ink,Sea);
            Label(expandKey.rectTransform,"Расширить",0,0,171,50,24,Ally,true);

            cityDock=Area(basePage,"BaseActions",0,0,780,114);
            void Command(int i,string name,string text,Insignia icon,System.Action act)
            {
                var key=Key(cityDock,name,0,0,184,109,act);
                portKeys[i]=key.rectTransform;
                bool main=i==3;
                Paint(key,main?Amber:Panel,main?Paper:Steel);
                portArt[i]=Glyph(key.rectTransform,icon,0,20,46,46,main?Ink:Amber).rectTransform;
                portWords[i]=Label(key.rectTransform,text,0,-27,172,43,26,main?Ink:Paper,true).rectTransform;
            }
            Command(0,"Buildings","Стройка",Insignia.Hammer,OpenBuildings);
            Command(1,"Squad","Отряд",Insignia.Shield,OpenCitySquad);
            Command(2,"PortCaravans","Караваны",Insignia.Caravan,()=>BaseRoutes(War.BaseRegion,true));
            Command(3,"WorldMap","Карта мира",Insignia.MapAdvance,()=>{region=War.BaseRegion;Page(0);});
        }

        void OpenExpansion()
        {
            fromCatalog=false;
            ChooseLand();
        }

        void ArrangePortHud()
        {
            float edge=16;
            portHeader.anchoredPosition=new Vector2(216+edge,-47-edge);
            portLab.anchoredPosition=new Vector2(safeW*.5f-edge-117,safeH*.5f-edge-39);
            expandKey.rectTransform.anchoredPosition=new Vector2(safeW*.5f-109,wide?-safeH*.165f:-safeH*.224f);
            baseSupply.rectTransform.anchoredPosition=new Vector2(-safeW*.5f+118,expandKey.rectTransform.anchoredPosition.y);
            float w=Mathf.Min(1190,safeW-26);
            bool landscape=w>1010;
            float h=landscape?94:109;
            cityDock.sizeDelta=new Vector2(w,h);
            cityDock.anchoredPosition=new Vector2(0,-safeH*.5f+edge+h*.5f);
            bool freight=War.CaravansUnlocked;
            int count=freight?4:3;
            float k=w/count;
            portKeys[2].gameObject.SetActive(freight);
            for(int i=0,slot=0;i<4;i++)
            {
                if(i==2&&!freight)continue;
                portKeys[i].anchoredPosition=new Vector2(k*(slot++-(count-1)*.5f),0);
                portKeys[i].sizeDelta=new Vector2(k-10,h);
                portArt[i].anchoredPosition=landscape?new Vector2(-90,0):new Vector2(0,21);
                portWords[i].anchoredPosition=landscape?new Vector2(26,0):new Vector2(0,-28);
                portWords[i].sizeDelta=new Vector2(k-(landscape?84:20),44);
            }
        }

        void UpdatePortHud(bool idle)
        {
            useQuickPoint=false;
            portHeader.gameObject.SetActive(CityViewOpen);
            portLab.gameObject.SetActive(idle);
            nameToggle.GetComponent<UnityEngine.UI.Button>().interactable=idle;
            baseSupply.gameObject.SetActive(idle);
            expandKey.gameObject.SetActive(idle&&HasExpansion);
            lotButton.gameObject.SetActive(false);
            suggestedLot=-1;
            if(!CityViewOpen)return;
            portEmblem.Mark=War.team==0?Insignia.Sisters:Insignia.Orks;
            portEmblem.color=Accent;
            Paint(nameToggle,Ink,labelsVisible&&idle?Sea:Steel);
            portName.text=PlaceName(War.BaseRegion).ToUpper();
            portProgress.text="База · ур. "+War.Rank;
            portSource.text=War.BaseRegion==0?"Казна":"Склад";
            portMetal.text=War.BaseAlloy.ToString();
            if(idle && !labelsVisible)
            {
                foreach(int i in SuggestedOrder)if(War.FacilityLevel(i)==0){suggestedLot=i;break;}
                if(suggestedLot>=0)quickPoint=War.SuggestSite(suggestedLot);
            }
        }
    }
}
