using UnityEngine;
using LabelText=TMPro.TextMeshProUGUI;

namespace Ashen
{
    // Nothing in a draft enters the campaign or its save until the player confirms.
    internal sealed class CityDraft
    {
        public int Item {get;private set;}=-1;
        public int Direction {get;private set;}=-1;
        public Vector2Int Point {get;private set;}
        public string Error {get;private set;}
        public bool Placing=>Item>=0;
        public bool Expanding=>Direction>=0;
        public bool Active=>Placing || Expanding;
        public readonly CityRoads Roads=new CityRoads();
        readonly Vector2Int[] centers=new Vector2Int[8];

        public RectInt Bounds(CampaignState city)=>city.ExpandedBounds(Direction);
        public void Reset(){Item=Direction=-1;Error=null;}
        public void SelectSide(int side){Item=-1;Direction=side;Error=null;}
        public void Start(CampaignState city,int index)
        {
            Item=index;Direction=-1;
            Position(city,city.SuggestSite(index));
        }
        public void Position(CampaignState city,Vector2Int point)
        {
            var area=city.CityBounds;
            Point=new Vector2Int(Mathf.Clamp(point.x,area.xMin,area.xMax),Mathf.Clamp(point.y,area.yMin,area.yMax));
            Error=city.PreviewSite(Item,Point,Roads,centers);
        }
    }

    public sealed partial class FrontHud
    {
        internal readonly CityDraft Blueprint=new CityDraft();
        static readonly string[] Compass={"СЕВЕР","ВОСТОК","ЮГ","ЗАПАД"};
        static readonly Vector2Int[] GridStep={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
        readonly FrontGlyph[] sideKeys=new FrontGlyph[4];
        readonly LabelText[] sideNames=new LabelText[4];
        readonly FrontGlyph[] sideArrows=new FrontGlyph[4];
        FrontGlyph commitSite,relocate;
        RectTransform planPanel;
        LabelText planTitle,planHint,commitText;
        int moveFrom=-1;

        void DrawPlanning()
        {
            planPanel=Area(basePage,"Planning",0,0,780,300);
            InkShape(planPanel,Insignia.Plate,Ink,Steel).raycastTarget=true;
            planTitle=Label(planPanel,"",0,114,746,47,31,Paper,true);
            planHint=Label(planPanel,"",0,67,748,45,26,Sea);
            for(int i=0;i<4;i++)
            {
                int dir=i;
                var key=sideKeys[i]=Key(planPanel,"Direction"+i,(i-1.5f)*189,0,180,76,()=>{
                    if(Blueprint.Expanding)SelectBorder(dir);
                    else if(Blueprint.Placing)MoveBlueprint(Blueprint.Point+GridStep[dir]);
                });
                sideArrows[i]=Glyph(key.rectTransform,Insignia.Upgrade,-62,0,37,37,Paper);
                sideArrows[i].rectTransform.localEulerAngles=Vector3.forward*(game.CityDirection(GridStep[i])-90);
                sideNames[i]=Label(key.rectTransform,"",16,0,135,50,24,Paper,true);
            }
            var cancel=Key(planPanel,"CancelProject",-245,-95,265,86,CancelPlan);
            Label(cancel.rectTransform,"ОТМЕНА",0,0,238,51,27,Paper,true);
            commitSite=Key(planPanel,"ConfirmProject",135,-95,480,86,CommitPlan);
            commitText=Label(commitSite.rectTransform,"",0,0,455,62,28,Ink,true);
        }
        void StartPlan(int id)
        {
            if(War.PendingTruck>=0)return;
            moveFrom=War.FacilityLevel(id)>0?id:-1;
            Blueprint.Start(War,id);
            if(moveFrom<0&&useQuickPoint)Blueprint.Position(War,quickPoint);
            site=-1;cityScreen=CityScreen.Yard;
            UpdateBoard();
            game.FrameBlueprint(Blueprint.Point);
        }
        void SelectBorder(int dir)
        {
            if(!War.HasLand(dir)||War.PendingTruck>=0)return;
            moveFrom=-1;
            Blueprint.SelectSide(dir);
            site=-1;cityScreen=CityScreen.Yard;
            UpdateBoard();
            game.CityOverview();
        }
        void ChooseLand()
        {
            for(int i=0;i<4;i++)if(War.HasLand(i)){SelectBorder(i);return;}
        }
        internal void MoveBlueprint(Vector2Int point)
        {
            if(!Blueprint.Placing||point==Blueprint.Point)return;
            Blueprint.Position(War,point);
            RefreshPlan();
        }
        void CancelPlan()
        {
            Blueprint.Reset();
            if(moveFrom>=0)InspectSite(moveFrom,fromCatalog);
            else if(fromCatalog)ShowCityScreen(CityScreen.Buildings);
            else CityHome();
        }
        void CommitPlan()
        {
            if(!CityInput||!Blueprint.Active||Blueprint.Error!=null)return;
            int id=Blueprint.Item;
            if(id>=0)
            {
                if(!War.PlaceBuilding(id,Blueprint.Point))return;
            }
            else if(!War.ExpandCity(Blueprint.Direction))return;
            Blueprint.Reset();
            game.SaveChanges();
            if(id>=0)
            {
                workOrder=WorkOrder.Upgrade;
                InspectSite(id,false);
            }
            else CityHome();
            game.CityBuilt();
        }
        void RefreshPlan()
        {
            bool land=Blueprint.Expanding;
            int id=Blueprint.Item;
            bool move=!land&&War.FacilityLevel(id)>0;
            int cost=land?CampaignState.LandPrice:move?0:War.BuildCost(id);
            bool unchanged=move&&Blueprint.Point==War.CityPosition(id);
            var area=Blueprint.Bounds(War);
            planTitle.text=land?"ГРАНИЦА   /   "+Compass[Blueprint.Direction]+"   ·   "+area.width+" × "+area.height+" м":
                (move?"ПЕРЕНОС   /   ":"СТРОЙКА   /   ")+CampaignState.Facilities[id].ToUpper();
            planHint.text=land?"Выделена новая полоса земли шириной "+CampaignState.LandStep+" м":
                Blueprint.Error??(unchanged?"Коснитесь нового места или перетащите здание":
                "Автодорога от ворот   ·   "+(Blueprint.Roads.Path(id).Count+1)+" м   ·   Бесплатно");
            planHint.color=Blueprint.Error!=null?Ember:land?Amber:Sea;
            for(int i=0;i<4;i++)
            {
                bool active=!land||War.HasLand(i),chosen=land&&i==Blueprint.Direction;
                sideKeys[i].GetComponent<UnityEngine.UI.Button>().interactable=active;
                sideNames[i].text=land?Compass[i]:"1 м";
                sideNames[i].color=sideArrows[i].color=chosen?Ink:active?Paper:Muted;
                Paint(sideKeys[i],chosen?Amber:active?Panel:Well,chosen?Paper:Steel);
            }
            bool enabled=!unchanged&&Blueprint.Error==null&&War.BaseAlloy>=cost;
            commitSite.GetComponent<UnityEngine.UI.Button>().interactable=enabled;
            commitText.text=War.BaseAlloy<cost?"НЕ ХВАТАЕТ "+(cost-War.BaseAlloy)+" СПЛАВА":
                move?"ПЕРЕНЕСТИ БЕСПЛАТНО":(land?"РАСШИРИТЬ":"ПОСТРОИТЬ")+"   /   "+cost+" СПЛАВА";
            commitText.color=enabled?Ink:Muted;
            Paint(commitSite,enabled?Accent:Well,enabled?Paper:Steel);
        }
    }
}
