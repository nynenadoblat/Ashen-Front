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
        RectTransform yard,academy,cityDetails,resetPanel,cityFade;
        FrontGlyph facilityTab,discoveryTab,cityAction,infoMark,restartKey;
        TextLabel cityName,cityEffect,cityProgress,cityPrice,stageLabel,facilityTitle,techTitle;
        readonly FrontGlyph[] plaques=new FrontGlyph[8],placeholders=new FrontGlyph[8];
        readonly TextLabel[] lotTitles=new TextLabel[8],lotLevels=new TextLabel[8];
        readonly FrontGlyph[] nodesTech=new FrontGlyph[9],iconsTech=new FrontGlyph[9],linksTech=new FrontGlyph[9];
        readonly FrontGlyph[] knownMarks=new FrontGlyph[9];
        readonly TextLabel[] techNames=new TextLabel[9],reqNames=new TextLabel[9];
        UnityEngine.UI.RawImage prototype;
        bool techPage;
        int site,discovery;

        void DrawHeadquarters()
        {
            basePage=Fill(board,"HighCommand");
            // Keep the top bar above the city vignette.
            basePage.SetSiblingIndex(nav.GetSiblingIndex());
            cityFade=Fill(basePage,"CityFade");
            Fade(cityFade,true,409,.96f);Fade(cityFade,false,436,.85f);
            yard=Area(basePage,"City",0,0,780,756);
            for(int i=0;i<8;i++)
            {
                int index=i;
                var p=CityLayout.CanvasPoint(i);
                var cell=Area(yard,"Site"+i,p.x,p.y+6,230,193);
                Interactive(InkShape(cell,Insignia.Solid,Color.clear),()=>{site=index;UpdateBoard();});
                placeholders[i]=Glyph(cell,Insignia.Plus,0,-2,53,53,Paper);
                var plate=plaques[i]=Glyph(cell,Insignia.Plate,0,-77,231,47,Ink,Steel);
                lotTitles[i]=Label(plate.rectTransform,"",-21,0,178,44,25,Paper,true);
                lotLevels[i]=Label(plate.rectTransform,"",91,0,40,42,23,Amber,true);
            }
            DrawDiscoveries();
            cityDetails=Area(basePage,"CityInspector",0,0,780,434);
            facilityTab=Key(cityDetails,"Districts",-195,172,382,81,()=>{techPage=false;UpdateBoard();});
            discoveryTab=Key(cityDetails,"Discoveries",195,172,382,81,()=>{techPage=true;UpdateBoard();});
            facilityTitle=Label(facilityTab.rectTransform,"ПОСТРОЙКИ",0,0,352,62,29,Paper,true);
            techTitle=Label(discoveryTab.rectTransform,"",0,0,367,65,29,Paper,true);
            var info=Area(cityDetails,"Information",0,-46,780,337);
            InkShape(info,Insignia.Plate,Panel,Steel);
            infoMark=Glyph(info,Insignia.Headquarters,-326,69,73,73,Amber);
            cityName=Label(info,"",-40,74,470,62,39,Paper,true,Align.Left);
            stageLabel=Label(info,"",287,71,168,56,27,Sea,true);
            cityEffect=Label(info,"",0,9,723,57,28,Paper,true);
            cityProgress=Label(info,"",0,-38,725,46,24,Muted);
            cityAction=Key(info,"Invest",0,-106,716,90,Invest);
            cityPrice=Label(cityAction.rectTransform,"",0,0,675,62,29,Ink,true);
            restartKey=Key(cityDetails,"ResetCompleted",0,-266,714,79,()=>resetPanel.gameObject.SetActive(true));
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

        void ArrangeCity(float top,float available)
        {
            float extra=War.Owns(CampaignState.Capital)?94:0;
            float detailH=434+extra;
            float size,dx,dy,ds;
            if(wide)
            {
                float right=Mathf.Min(safeW*.46f,780);
                ds=Mathf.Min(right/780,available/detailH);
                size=Mathf.Min((safeW-right-48)/780,available/756);
                dx=-right*.5f-5;dy=-top*.5f;
                cityDetails.anchoredPosition=new Vector2((safeW-right)*.5f-12,dy+extra*.5f*ds);
            }
            else
            {
                ds=Mathf.Min((safeW-24)/780,available/(detailH+540));
                float chart=available-detailH*ds-10;
                size=Mathf.Min((safeW-14)/780,chart/756);
                dx=0;dy=safeH*.5f-top-chart*.5f;
                cityDetails.anchoredPosition=new Vector2(0,-safeH*.5f+12+(217+extra)*ds);
            }
            cityDetails.localScale=Vector3.one*ds;
            yard.anchoredPosition=academy.anchoredPosition=new Vector2(dx,dy);
            yard.localScale=academy.localScale=Vector3.one*size;
        }
        void UpdateHQ()
        {
            yard.gameObject.SetActive(!techPage);cityFade.gameObject.SetActive(!techPage);
            academy.gameObject.SetActive(techPage);
            restartKey.gameObject.SetActive(War.Owns(CampaignState.Capital));
            Paint(facilityTab,techPage?Panel:Accent,techPage?Steel:Paper);
            Paint(discoveryTab,techPage?Accent:Panel,techPage?Paper:Steel);
            facilityTitle.color=techPage?Paper:Ink;
            techTitle.color=techPage?Ink:Paper;
            int done=0;
            for(int i=0;i<9;i++)if(War.Learned(i))done++;
            techTitle.text="ТЕХНОЛОГИИ   "+done+"/9";
            if(techPage)ShowDiscovery();
            else ShowDistrict();
        }
        void ShowDistrict()
        {
            game.ViewCity(yard,site);
            for(int i=0;i<8;i++)
            {
                int tier=War.FacilityLevel(i);
                bool chosen=site==i;
                Paint(plaques[i],chosen?Amber:Alpha(Ink,.94f),chosen?Paper:tier>0?Sea:Steel);
                placeholders[i].gameObject.SetActive(tier==0);
                placeholders[i].color=chosen?Amber:Paper;
                lotTitles[i].text=CampaignState.Facilities[i];
                lotTitles[i].color=chosen?Ink:tier==0?Muted:Paper;
                lotLevels[i].text=tier==0?"+":Tier[tier];
                lotLevels[i].color=chosen?Ink:tier==0?Amber:Sea;
            }
            int level=War.FacilityLevel(site),price=War.BuildCost(site);
            bool max=level==War.FacilityMax(site);
            infoMark.Mark=CityIcons[site];infoMark.color=Amber;
            stageLabel.color=Sea;
            cityName.text=CampaignState.Facilities[site].ToUpper();
            stageLabel.text=level==0?"ПЛОЩАДКА":"УР. "+level+" / "+War.FacilityMax(site);
            cityEffect.text=site switch{
                0=>"За каждое улучшение +15% прочности полевого штаба",
                1=>"Полевые исследования на 15% быстрее за улучшение",
                2=>"Промышленность   /   +5 ед. продукции с региона за ход",
                3=>"За каждое улучшение ещё один боец на старте",
                4=>"Конвейер   /   выпуск техники на 8% быстрее за уровень",
                5=>"Снабжение   /   +25 феррита на старте за уровень",
                6=>"Каждый уровень даёт +10 сплава за победу",
                _=>"+50 к вместимости каждого склада за уровень"
            };
            string bonus=site switch{
                0=>"Прочность   +"+(15*(level-1))+"%",1=>"Скорость   +"+(15*War.labRank)+"%",
                2=>"Производство   +"+(5*level)+" за ход",3=>"Дополнительные бойцы   "+War.drills,
                4=>"Выпуск техники   +"+(8*level)+"%",5=>"Стартовый запас   +"+25*level,
                6=>"Доплата за победу   +"+10*level,_=>"Вместимость   "+War.Capacity+" ед."
            };
            cityProgress.color=Muted;
            cityProgress.text=bonus+"     /     "+(max?"Максимальный уровень":War.alloy<price?"Не хватает "+(price-War.alloy)+" сплава":"В казне "+War.alloy);
            string label=max?"ПЕРЕЙТИ К ТЕХНОЛОГИЯМ":(level==0?"ПОСТРОИТЬ":"УЛУЧШИТЬ")+"     /     "+price+" СПЛАВА";
            SetAction(label,max||War.alloy>=price);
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
            else if(War.FacilityLevel(node.Facility)<node.Level)SetAction("К ЗДАНИЮ",true);
            else SetAction("НУЖНО "+node.Price+" СПЛАВА",false);
        }
        void Invest()
        {
            if(game.Phase!=3||page!=2||War.PendingTruck>=0)return;
            if(techPage)
            {
                if(War.Learned(discovery)){techPage=false;UpdateBoard();return;}
                var node=CampaignState.Tree[discovery];
                if(discovery%3!=0&&!War.Learned(discovery-1)){discovery--;UpdateBoard();return;}
                if(node.Region>=0&&!War.Owns(node.Region)){region=node.Region;Page(0);return;}
                if(War.FacilityLevel(node.Facility)<node.Level){site=node.Facility;techPage=false;UpdateBoard();return;}
                if(!War.Research(discovery))return;
            }
            else if(War.FacilityLevel(site)==War.FacilityMax(site)){techPage=true;UpdateBoard();return;}
            else if(!War.Build(site))return;
            game.SaveChanges();game.CityBuilt();UpdateBoard();
        }
    }
}
