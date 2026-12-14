using UnityEngine;
using TMPro;
using TMProLabel = TMPro.TextMeshProUGUI;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        static readonly string[,] Site =
        {
            {"Цитадель","Рудник","Казармы","Бастион","Мастерские","Архив","Большой цех"},
            {"Твердыня","Копи","Лагерь","Форт","Гараж","Лаборатория","Литейная"}
        };
        static readonly string[,] Output =
        {
            {"Послушница","Стражница","Паладин Ордена","Серафим","Ковчег","Архангел","Сборщик Ордена"},
            {"Рубака","Громила","Железнозуб","Ревун","Крушитель","Исполин","Ломовоз"}
        };
        static readonly string[] Purpose = { "Пехота","Добытчики","Отборная пехота","Элита","Лёгкая техника","Исследования","Тяжёлая техника" };
        static readonly string[] ResearchName = { "Живучесть", "Механизация", "Добыча", "Инженерия", "Обет", "Натиск" };
        static readonly string[] ResearchDesc =
        {
            "+15% здоровья пехоты","+20% урона машин","+15% груза, +10% темпа","+25% к скорости стройки",
            "+15% по зданиям, +8% пехоте","+10% к выпуску пехоты"
        };
        static readonly Insignia[] TechIcons = { Insignia.Fortress,Insignia.Armour,Insignia.Crystal,Insignia.Engineering,Insignia.Tech };
        static readonly string[] Speeds = { "×0","×1","×2","×3" };
        static readonly string[] SlotNames = { "ШТАБ","01","02","03","04","05","06","07","08" };

        RectTransform visible, battleTop, dock, offers, details, reportBody;
        TMProLabel time, funds, income, troops, speed, capText, notice, inspectorHeading;
        TMProLabel selectedName, selectedHP, selectedProd, progressLabel, upgradeLabel, sellLabel, studyLabel;
        FrontGlyph pauseIcon, ownIcon, opponentIcon, capIcon, upgradeButton, sellButton, scienceButton, techBack;
        readonly TMProLabel[] hqHP = new TMProLabel[2];
        readonly Gauge[] hqBar = new Gauge[2];
        readonly Slot[] slots = new Slot[9];
        readonly Offer[] items = new Offer[6];
        Gauge capBar, production;
        bool reviewing;
        int unpauseSpeed=1;
        float noticeEnd;
        int lastSlot=-100, lastKind=-100;

        sealed class Slot
        {
            public FrontGlyph plate, icon;
            public TMProLabel level, id;
            public Gauge progress;
        }
        sealed class Offer
        {
            public FrontGlyph plate, icon, coin;
            public TMProLabel title, hint, price;
            public int cost=-1, tier=-1, key=-1;
        }
        sealed class Gauge
        {
            readonly FrontGlyph value;
            readonly int width;
            public Gauge(RectTransform parent,float x,float y,int w,int h)
            {
                var back=Line(parent,x,y,w,h,Hex(0x37464F));
                value=Line(back.rectTransform,0,0,w,h,Amber);
                var r=value.rectTransform;
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,.5f);
                width=w;
            }
            public void Fill(float fraction,Color c)
            {
                int w=Mathf.RoundToInt(width*Mathf.Clamp01(fraction));
                var r=value.rectTransform;
                if (r.sizeDelta.x!=w) r.sizeDelta=new Vector2(w,r.sizeDelta.y);
                value.color=c;
            }
        }

        void DrawBattle()
        {
            visible=Fill(battle,"Instruments");
            Fade(visible,true,216,.96f);
            Fade(visible,false,160,.78f);
            battleTop=Area(visible,"Telemetry",0,-86,784,160,.5f,1);
            RectTransform resource=Glyph(battleTop,Insignia.Plate,-249,36,274,78,Well,Steel).rectTransform;
            Glyph(resource,Insignia.Crystal,-102,0,47,47,Frost);
            funds=Label(resource,"",-31,10,99,42,36,Paper,true);
            income=Label(resource,"",-35,-20,143,23,17,Frost);
            Line(resource,34,0,2,50,Steel);
            Glyph(resource,Insignia.Infantry,60,0,32,32,Muted);
            troops=Label(resource,"",101,0,60,41,30,Paper,true);
            var clock=Glyph(battleTop,Insignia.Plate,-26,36,154,78,Well,Steel);
            Glyph(clock.rectTransform,Insignia.Time,-50,0,30,30,Muted);
            time=Label(clock.rectTransform,"",15,0,105,58,33,Paper,true);
            speed=Label(Key(battleTop,"Speed",100,36,82,78,Step).rectTransform,"",0,0,75,54,32,Paper,true);
            pauseIcon=Glyph(Key(battleTop,"Pause",190,36,78,78,Pause).rectTransform,Insignia.Pause,0,0,37,37,Paper);
            Glyph(Key(battleTop,"Hide",277,36,76,78,Hide).rectTransform,Insignia.Eye,0,0,44,44,Muted);
            Glyph(Key(battleTop,"Withdraw",355,36,65,78,()=>Confirm(false)).rectTransform,Insignia.Menu,0,0,36,36,Muted);
            for(int i=0;i<3;i++)
            {
                int pos=i;
                var r=Key(battleTop,"Focus"+i,(i-1)*260,-42,252,67,()=>Jump(pos)).rectTransform;
                if (i==1)
                {
                    capIcon=Glyph(r,Insignia.Target,-96,4,37,37,Muted);
                    capText=Label(r,"ФРОНТ",17,5,181,40,24,Paper,true);
                    capBar=new Gauge(r,0,-23,223,5);
                }
                else
                {
                    int side=i/2;
                    var icon=Glyph(r,Insignia.Sisters,-92,3,45,45,Amber);
                    if(i==0) ownIcon=icon; else opponentIcon=icon;
                    Label(r,i==0?"БАЗА":"ВРАГ",-17,5,85,38,24,Paper,true);
                    hqHP[side]=Label(r,"",74,5,84,38,24,Paper);
                    hqBar[side]=new Gauge(r,0,-23,220,5);
                }
            }
            dock=Area(visible,"CommandDeck",0,65,786,100,.5f,0);
            for(int i=0;i<slots.Length;i++)
            {
                int slot=i;
                var s=slots[i]=new Slot();
                s.plate=Key(dock,"Slot"+i,(i-4)*86,0,79,93,()=>SelectSlot(slot));
                var p=s.plate.rectTransform;
                s.icon=Glyph(p,Insignia.Plus,0,12,48,48,Faint);
                s.id=Label(p,SlotNames[i],0,-21,68,25,19,Muted,true);
                s.level=Label(p,"",18,-21,34,25,18,Amber,true);
                s.progress=new Gauge(p,0,-38,55,4);
            }
            DrawOffers();
            DrawDetails();
            var toast=Area(visible,"Notice",0,-221,746,61,.5f,1);
            noticePlate=InkShape(toast,Insignia.Plate,Alpha(Ink,.98f),Ochre);
            notice=Label(toast,"",0,0,702,45,25,Paper,true);
            hiddenRestore=Area(battle,"Restore",0,0,810,100,.5f,1);
            hiddenRestore.anchorMin=new Vector2(0,1);
            hiddenRestore.anchorMax=new Vector2(1,1);
            hiddenRestore.sizeDelta=new Vector2(0,100);
            reveal=hiddenRestore.gameObject.AddComponent<CanvasGroup>();
            Interactive(InkShape(hiddenRestore,Insignia.Solid,Alpha(Ink,.85f)),Show);
            Glyph(hiddenRestore,Insignia.Eye,-340,0,47,47,Paper);
            Label(hiddenRestore,"Коснитесь верхнего края, чтобы вернуть интерфейс",31,0,660,61,25,Paper,true);
        }

        RectTransform hiddenRestore;
        static void ShowObj(Component c,bool on)
        {
            if (c.gameObject.activeSelf!=on) c.gameObject.SetActive(on);
        }
        void Hint(string words)
        {
            notice.text=words;
            noticeEnd=Time.unscaledTime+2.4f;
            ShowObj(noticePlate,true);
        }
        void Hide()
        {
            hidden=true; appearTime=Time.unscaledTime; reveal.alpha=1;
            visible.gameObject.SetActive(false); reveal.gameObject.SetActive(true);
        }
        void Show()
        {
            hidden=false; visible.gameObject.SetActive(true); reveal.gameObject.SetActive(false);
        }
        void Step()
        {
            game.SetSpeed(game.Speed%3+1);
            refreshTime=0;
        }
        void Pause()
        {
            if(game.Speed>0)unpauseSpeed=game.Speed;
            game.SetSpeed(game.Speed==0?unpauseSpeed:0);
            refreshTime=0;
            if (game.Speed==0) Hint("Пауза. Можно строить и улучшать здания.");
        }
        void Jump(int target)
        {
            game.Select(-1);
            game.Focus(target);
            reviewing=false;
            if(target==0) Hint("Чем ближе к своему штабу, тем сильнее пехота.");
            if(target==1) Hint("Удерживайте рудник, чтобы получать больше феррита");
            if(target==2) Hint("На своей территории вражеская пехота сильнее.");
        }
        void SelectSlot(int slot)
        {
            reviewing=false;
            game.Select(slot==game.Selected?-1:slot);
            refreshTime=0;
        }

        void RefreshBattle()
        {
            var f=game.Mine;
            if (lastMoney!=f.Money) { funds.SetText("{0}",f.Money); lastMoney=f.Money; }
            if (lastIncome!=f.Income) { income.SetText("+{0} / 30 с",f.Income); lastIncome=f.Income; }
            if (lastArmy!=f.Alive) { troops.SetText("{0}",f.Alive); lastArmy=f.Alive; }
            int seconds=game.Defending?Mathf.CeilToInt(CampaignState.DefenseSeconds-game.TimePlayed):(int)game.TimePlayed;
            time.color=game.Defending?Amber:Paper;
            if (seconds!=lastSeconds)
            {
                time.SetText("{0:00}:{1:00}",(float)(seconds/60),(float)(seconds%60));
                lastSeconds=seconds;
            }
            speed.text=Speeds[game.Speed];
            speed.color=game.Speed==1?Paper:Amber;
            pauseIcon.Mark=game.Speed==0?Insignia.Play:Insignia.Pause;
            pauseIcon.color=game.Speed==0?Amber:Paper;
            SyncHQ(0,ownIcon,game.Team,f.Slots[0].Health,Ally);
            SyncHQ(1,opponentIcon,1-game.Team,game.Enemy.Slots[0].Health,Ember);
            Color ownerTint=game.Capture>0?Ally:game.Capture<0?Ember:Muted;
            capIcon.color=ownerTint;
            capBar.Fill(Mathf.Abs(game.Capture),ownerTint);
            capText.text=game.Contested?"ФРОНТ · БОЙ":game.Owner==1?"НАШ РУДНИК":game.Owner==-1?"ИХ РУДНИК":"ФРОНТ";
            capText.color=game.Contested?Amber:Paper;
            for(int i=0;i<slots.Length;i++)
            {
                var b=f.Slots[i];
                Slot s=slots[i];
                bool selected=i==game.Selected, empty=b.Kind<0;
                Color tint=selected?Accent:empty?Faint:b.Busy?Frost:Paper;
                Paint(s.plate,selected?Color.Lerp(Ink,Accent,.22f):empty?Well:Panel,selected?Accent:Steel);
                s.icon.Mark=empty?Insignia.Plus:Insignia.Headquarters+b.Kind;
                s.icon.color=tint;
                s.level.text=empty?"":Level[b.Level];
                s.level.color=Accent;
                if (i==0) s.id.fontSizeMax=15;
                ShiftX(s.id.rectTransform,empty?0:i==0?-11:-15);
                ShiftX(s.level.rectTransform,i==0?24:18);
                if (b.Kind==5 && !b.Busy && f.Lab==i) s.progress.Fill(f.StudyProgress,Frost);
                else if (empty) s.progress.Fill(0,Ink);
                else if (b.Busy) s.progress.Fill(b.Progress,Frost);
                else if (b.Health<.96f) s.progress.Fill(b.Health,Ember);
                else s.progress.Fill(b.Unit<0?1:b.Progress,b.Unit<0?Steel:Accent);
            }
            int slot=game.Selected;
            int kind=slot<0?-1:f.Slots[slot].Kind;
            if (slot!=lastSlot || kind!=lastKind || kind!=5) reviewing=false;
            lastSlot=slot; lastKind=kind;
            ShowObj(offers,slot>=0 && (kind<0 || reviewing));
            ShowObj(details,slot>=0 && kind>=0 && !reviewing);
            if (slot<0) return;
            if (offers.gameObject.activeSelf) SyncOffers();
            else SyncDetails();
        }

        static void ShiftX(RectTransform r,float x)
        {
            if (r.anchoredPosition.x!=x) r.anchoredPosition=new Vector2(x,r.anchoredPosition.y);
        }
        readonly int[] hpValue={-1,-1};
        void SyncHQ(int i,FrontGlyph icon,int team,float health,Color tint)
        {
            icon.Mark=Crest(team);
            icon.color=TeamColor[team];
            int hp=Mathf.Clamp(Mathf.CeilToInt(health*100),0,100);
            if(hpValue[i]!=hp)
            {
                hqHP[i].SetText("{0}%",hp);
                hpValue[i]=hp;
            }
            hqBar[i].Fill(health,tint);
        }

        void DrawOffers()
        {
            offers=Area(dock,"Projects",0,221,774,330);
            InkShape(offers,Insignia.Plate,Well,Steel).raycastTarget=true;
            inspectorHeading=Label(offers,"",0,124,570,48,28,Paper,true);
            var close=Key(offers,"Close",342,124,67,61,()=>SelectSlot(-1));
            Glyph(close.rectTransform,Insignia.Close,0,0,34,34,Paper);
            for(int i=0;i<6;i++)
            {
                int id=i;
                Offer o=items[i]=new Offer();
                o.plate=Key(offers,"Project"+i,(i%3-1)*249,31-(i/3)*122,239,113,()=>Order(id));
                var p=o.plate.rectTransform;
                o.icon=Glyph(p,Insignia.Mine,-88,27,41,41,Amber);
                o.title=Label(p,"",22,28,171,34,24,Paper,true);
                o.hint=Label(p,"",0,-3,219,26,20,Muted);
                o.coin=Glyph(p,Insignia.Crystal,-32,-32,22,22,Frost);
                o.price=Label(p,"",13,-32,138,28,22,Frost,true);
            }
            techBack=Key(offers,"Building",249,-91,239,113,()=>{reviewing=false; refreshTime=0;});
            Label(techBack.rectTransform,"К ЗДАНИЮ",0,0,205,54,25,Paper,true);
        }
        void Order(int id)
        {
            if (game.Selected<0) return;
            if (reviewing)
            {
                if (game.Mine.Studying>=0) { Hint("Уже идёт исследование"); return; }
                if (game.Mine.Research[id]>=3) { Hint("Достигнут предельный уровень"); return; }
                if (Affordable(game.TechCost(id))) game.Study(id);
            }
            else if (Affordable(game.Cost(id+1))) game.Buy(id+1);
            refreshTime=0;
        }
        bool Affordable(int expected)
        {
            if (game.Mine.Money>=expected) return true;
            Hint("Не хватает феррита. Дождитесь поставки.");
            return false;
        }
        void SyncOffers()
        {
            ShowObj(techBack,reviewing);
            ShowObj(items[5].plate,!reviewing);
            Faction f=game.Mine;
            if (reviewing)
            {
                if (f.Studying<0) inspectorHeading.text="ИССЛЕДОВАНИЯ";
                else inspectorHeading.SetText("ИССЛЕДОВАНИЕ   {0}%",Mathf.FloorToInt(f.StudyProgress*100));
            }
            else if(lastHeading!=game.Selected || lastReview) inspectorHeading.SetText("ПЛОЩАДКА  {0:00}    /    СТРОИТЕЛЬСТВО",game.Selected);
            lastReview=reviewing; lastHeading=game.Selected;
            for(int i=0;i<(reviewing?5:6);i++)
            {
                Offer o=items[i];
                int pos=i==4?4+game.Team:i;
                int tier=reviewing?f.Research[i]:-1;
                int cost=reviewing?tier>=3?0:game.TechCost(i):game.Cost(i+1);
                bool studying=reviewing && f.Studying==i;
                bool affordable=f.Money>=cost;
                o.icon.Mark=reviewing?TechIcons[i]:Insignia.Mine+i;
                o.icon.color=studying?Frost:Accent;
                if (!reviewing) o.title.text=Site[game.Team,i+1];
                else if (tier!=o.tier || o.key!=pos) o.title.text=ResearchName[pos]+"  "+Level[tier];
                o.tier=tier; o.key=pos;
                o.hint.text=reviewing?ResearchDesc[pos]:Purpose[i+1];
                o.price.color=studying?Frost:tier==3?Ally:affordable?Frost:Muted;
                Paint(o.plate,studying?Color.Lerp(Panel,Frost,.14f):Panel,studying?Frost:affordable?Ochre:Steel);
                ShowObj(o.coin,!studying && tier!=3);
                ShiftX(o.price.rectTransform,studying || tier==3?0:13);
                if (studying) { o.price.text="В РАБОТЕ"; o.cost=-1; }
                else if (tier==3) { o.price.text="ИЗУЧЕНО"; o.cost=-1; }
                else if (o.cost!=cost) { o.price.SetText("{0}",cost); o.cost=cost; }
            }
        }
        bool lastReview;
        int lastHeading=-1;

        void DrawDetails()
        {
            details=Area(dock,"Building",0,172,774,232);
            InkShape(details,Insignia.Plate,Well,Steel).raycastTarget=true;
            selectedName=Label(details,"",-157,74,401,47,32,Paper,true,TextAlignmentOptions.Left);
            selectedHP=Label(details,"",175,74,192,36,24,Ally,true,TextAlignmentOptions.Right);
            Glyph(Key(details,"Close",342,74,67,61,()=>SelectSlot(-1)).rectTransform,Insignia.Close,0,0,34,34,Paper);
            selectedProd=Label(details,"",-128,22,462,37,23,Muted,false,TextAlignmentOptions.Left);
            progressLabel=Label(details,"",225,22,255,37,23,Frost,true,TextAlignmentOptions.Right);
            production=new Gauge(details,0,-8,714,6);
            upgradeButton=Key(details,"Upgrade",-229,-63,275,73,Improve);
            upgradeLabel=Label(upgradeButton.rectTransform,"",0,0,244,42,24,Ink,true);
            sellButton=Key(details,"Sell",263,-63,206,73,()=>Confirm(true));
            sellLabel=Label(sellButton.rectTransform,"",0,0,182,45,23,Ember,true);
            scienceButton=Key(details,"Science",34,-63,230,73,()=>{reviewing=true; refreshTime=0;});
            studyLabel=Label(scienceButton.rectTransform,"",0,0,209,43,23,Frost,true);
        }

        void Improve()
        {
            if (game.Selected<0) return;
            Building b=game.Mine.Slots[game.Selected];
            if (b.Busy || b.Level>=3) return;
            if (game.Mine.Lab==game.Selected) {Hint("Дождитесь завершения исследования"); return;}
            if (Affordable(game.UpgradeCost(game.Selected))) game.Upgrade();
            refreshTime=0;
        }

        int lastPanelKey=-1, lastHp=-1, pctDone=-1;
        void SyncDetails()
        {
            int i=game.Selected;
            Faction f=game.Mine;
            Building b=f.Slots[i];
            int hp=Mathf.CeilToInt(b.Health*100);
            if (lastHp!=hp) { selectedHP.SetText("Прочность  {0}%",hp); lastHp=hp; }
            selectedHP.color=hp<=30?Ember:Ally;
            bool science=b.Kind==5;
            bool studying=science && f.Lab==i && !b.Busy;
            bool canUpgrade=b.Level<3 && !b.Busy && !studying;
            int cost=canUpgrade?game.UpgradeCost(i):0;
            ShowObj(scienceButton,science && !b.Busy);
            ShowObj(sellButton,i>0 && !studying);
            bool canPay=canUpgrade && cost<=f.Money;
            Paint(upgradeButton,canPay?Accent:Panel,canPay?Paper:Steel);
            upgradeLabel.color=canPay?Ink:Muted;
            studyLabel.text=studying?"ХОД РАБОТ":"ИССЛЕДОВАТЬ";
            int key=(((game.Team*10+i)*10+b.Kind)*10+b.Level)*100+(b.Busy?50:0)+f.Studying+1;
            if (key!=lastPanelKey)
            {
                lastPanelKey=key;
                selectedName.text=Site[game.Team,b.Kind]+"   /   "+Level[b.Level];
                selectedProd.text=b.Busy?"Строительство":science?studying?ResearchName[f.Studying==4?4+game.Team:f.Studying]:"Улучшения для всей армии":
                    b.Kind==1?"Перевозка феррита":b.Kind==6 && b.Level<3?"Тяжёлая техника · с III ур. шагоходы":Purpose[b.Kind];
                if (!canUpgrade) upgradeLabel.text=b.Level>=3?"МАКС. УРОВЕНЬ":"В РАБОТЕ";
                else upgradeLabel.SetText("УЛУЧШИТЬ   {0}",cost);
                if (i>0) sellLabel.SetText("СНОС   +{0}",game.Refund(i));
                pctDone=-1;
            }
            float progress=studying?f.StudyProgress:b.Progress;
            if (b.Busy || studying)
            {
                int done=Mathf.FloorToInt(progress*100);
                if (pctDone!=done) {progressLabel.SetText("{0}%",done); pctDone=done;}
            }
            else progressLabel.text=b.Unit>=0?Output[game.Team,b.Unit]:b.Kind==1?"Добыча":"Готово";
            production.Fill(b.Busy || studying || b.Unit>=0?progress:b.Health,b.Busy || studying?Frost:Accent);
        }
    }
}
