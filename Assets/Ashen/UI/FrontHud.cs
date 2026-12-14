using System;
using UnityEngine;
using TMPro;
using UI = UnityEngine.UI;
using TMProLabel = TMPro.TextMeshProUGUI;

namespace Ashen
{
    // The safe frame uses an 810-unit short side. The same tap targets are usable in either orientation.
    public sealed partial class FrontHud : MonoBehaviour
    {
        static readonly Color Paper = Hex(0xF8F3E9), Muted = Hex(0xB1BEC5), Faint = Hex(0x85949A);
        static readonly Color Ink = Hex(0x11191F), Panel = Hex(0x1D292F), Well = Hex(0x10191E);
        static readonly Color Steel = Hex(0x536169), Amber = Hex(0xF6BD61), Ochre = Hex(0xBC8D51);
        static readonly Color Ember = Hex(0xFF805D), Frost = Hex(0x8BE3DF), Ally = Hex(0x8CE2BC);
        static readonly Color[] TeamColor = { Amber, Ember };
        static readonly string[] FactionNames = { "СВЯТЫЕ СЕСТРЫ", "ОРКИ" };
        static readonly string[] Playstyles = { "Элита и технологии", "Число и натиск" };
        static readonly string[] Opponents = { "Натиск", "Экономика", "Технологии" };
        static readonly string[] Level = { "", "I", "II", "III" };

        FrontGame game;
        TMP_FontAsset font;
        RectTransform screen, safe, menu, battle, results, popup, header, choices;
        Rect previousSafe;
        int screenW, screenH, lastPhase = -1, pick;
        bool hidden,flagshipAnnounced;
        float refreshTime, appearTime;
        CanvasGroup reveal;
        readonly FrontGlyph[] factionCards = new FrontGlyph[2], badges = new FrontGlyph[2], ribbons = new FrontGlyph[2];
        readonly TMProLabel[] selection = new TMProLabel[2];
        FrontGlyph playButton, noticePlate;
        int lastIncome, lastMoney, lastSeconds, lastArmy;

        public bool BlocksWorld => game == null || game.Phase != 1 || popup.gameObject.activeSelf;
        Color Accent => TeamColor[game.Team];

        public void Init(FrontGame source)
        {
            if (screen != null) throw new InvalidOperationException("FrontHud.Init вызван повторно");
            game = source ? source : throw new ArgumentNullException(nameof(source));
            Font bytes = Resources.Load<Font>("Ashen/UI/FrontSans");
            if (bytes == null) throw new InvalidOperationException("Не найден шрифт Resources/Ashen/UI/FrontSans.ttf");
            font = TMP_FontAsset.CreateFontAsset(bytes,64,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                1024,1024,AtlasPopulationMode.Dynamic,false);
            font.name = "Ashen Front / Text";
            const string glyphs = " АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?()-%+/×·«»";
            if (!font.TryAddCharacters(glyphs,out string missing) && !string.IsNullOrEmpty(missing))
                throw new InvalidOperationException("Шрифт не содержит символов " + missing);
            screen = Element(transform,"Ashen Front");
            var canvas = screen.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = screen.gameObject.AddComponent<UI.CanvasScaler>();
            scaler.uiScaleMode = UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(810,810);
            scaler.screenMatchMode = UI.CanvasScaler.ScreenMatchMode.Expand;
            screen.gameObject.AddComponent<UI.GraphicRaycaster>();
            safe = Element(screen,"SafeArea");
            menu = Fill(safe,"ChooseFaction");
            battle = Fill(safe,"Command");
            results = Fill(safe,"Report");
            popup = Fill(safe,"Withdraw");
            DrawMenu();
            DrawBattle();
            DrawEscort();
            DrawResults();
            DrawConfirmation();
            DrawCampaign();
            Layout();
            SyncPhase();
        }

        void OnDestroy()
        {
            if (!font) return;
            foreach (var atlas in font.atlasTextures) if (atlas) Destroy(atlas);
            if (font.material) Destroy(font.material);
            Destroy(font);
        }

        void Layout()
        {
            screenW = Screen.width;
            screenH = Screen.height;
            previousSafe = Screen.safeArea;
            Rect a = previousSafe;
            if (a.width<1 || a.height<1) a = new Rect(0,0,Mathf.Max(1,screenW),Mathf.Max(1,screenH));
            float units = 810 / Mathf.Min(a.width,a.height);
            float parentUnits = 810f / Mathf.Max(1,Mathf.Min(screenW,screenH));
            safe.anchorMin = safe.anchorMax = new Vector2(.5f,.5f);
            safe.pivot = new Vector2(.5f,.5f);
            safe.sizeDelta = a.size * units;
            safe.localScale = Vector3.one * (parentUnits/units);
            safe.anchoredPosition = (a.center - new Vector2(screenW*.5f,screenH*.5f))*parentUnits;
            bool tall = safe.sizeDelta.y > 1010;
            header.anchoredPosition = new Vector2(0,tall?-164:-109);
            choices.anchoredPosition = new Vector2(0,tall?277:229);
            header.localScale = Vector3.one * (tall?1f:.92f);
            // More breathing room on tall phones. The inspector always opens directly over the nine slots.
            battleTop.anchoredPosition = new Vector2(0, tall?-99:-86);
            dock.anchoredPosition = new Vector2(0,tall?82:62);
            hiddenRestore.anchoredPosition = new Vector2(0,tall?-63:-50);
            if(game.Phase==3)ArrangeMap();
        }

        void Update()
        {
            if (!screen) return;
            if (previousSafe!=Screen.safeArea || screenW!=Screen.width || screenH!=Screen.height) Layout();
            if (game.Phase!=lastPhase) SyncPhase();
            if (game.Phase==3) {UpdateConvoyMap();return;}
            if (game.Phase==1)
            {
                if(game.Escorting)
                {
                    if(Time.unscaledTime>=refreshTime)RefreshEscort();
                    return;
                }
                if (hidden)
                {
                    reveal.alpha=Mathf.Clamp01((appearTime+2.5f-Time.unscaledTime)*3);
                    return;
                }
                if (Time.unscaledTime >= refreshTime || game.Selected!=lastSlot)
                {
                    refreshTime=Time.unscaledTime+.085f;
                    RefreshBattle();
                    if(!flagshipAnnounced&&game.Session.FlagshipDeployed)
                    {
                        flagshipAnnounced=true;
                        Hint("Флагман «"+War.TechName(CampaignState.Flagship)+"» прибыл на базу");
                    }
                }
                if (noticePlate.gameObject.activeSelf && Time.unscaledTime>=noticeEnd) noticePlate.gameObject.SetActive(false);
            }
            else
            {
                float u=Mathf.SmoothStep(0,1,(Time.unscaledTime-appearTime)*3f);
                if (game.Phase==0)
                {
                    choices.localScale=Vector3.one*(.97f+.03f*u);
                    ribbons[pick].color=Color.Lerp(TeamColor[pick],Paper,.23f+.2f*Mathf.Sin(Time.unscaledTime*3));
                }
                else reportBody.localScale=Vector3.one*(.94f+.06f*u);
            }
        }

        void SyncPhase()
        {
            lastPhase=game.Phase;
            appearTime=Time.unscaledTime;
            menu.gameObject.SetActive(lastPhase==0);
            battle.gameObject.SetActive(lastPhase==1);
            results.gameObject.SetActive(lastPhase==2);
            atlas.gameObject.SetActive(lastPhase==3);
            popup.gameObject.SetActive(false);
            if(lastPhase==3)EnterMap();
            if (lastPhase==0) Pick(pick);
            if (lastPhase==1)
            {
                lastIncome=lastMoney=lastSeconds=lastArmy=lastSlot=lastPanelKey=-100;
                unpauseSpeed=1;flagshipAnnounced=false;
                hidden=false;
                visible.gameObject.SetActive(!game.Escorting);
                reveal.gameObject.SetActive(false);
                noticePlate.gameObject.SetActive(false);
                escortRoot.gameObject.SetActive(game.Escorting);
                if(game.Escorting){BeginEscort();return;}
                RefreshBattle();
                Hint(game.War==null?"Нажмите «+» внизу, чтобы построить первое здание.":
                    game.Defending?"Оборона. Сохраните штаб до конца отсчёта.":
                    CampaignState.Map[game.Mission].Name+" · Противник — "+Opponents[game.Tactic].ToLower());
            }
            if (lastPhase==2) RefreshResults();
        }

        void DrawMenu()
        {
            // Long transparent washes preserve the real-time 3D valley in the middle of the screen.
            Fade(menu,true,436,.95f);
            Fade(menu,false,590,.99f);
            header = Area(menu,"Wordmark",0,-144,756,212,.5f,1);
            Label(header,"П Л А Н Е Т А    Г Е Ф Е С Т",0,85,490,28,19,Amber);
            Glyph(header,Insignia.Title,0,8,713,96,Paper,Amber);
            Label(header,"Захватите столицу планеты",0,-83,620,42,29,Paper);
            choices=Area(menu,"Factions",0,235,768,434,.5f,0);
            Line(choices,-280,186,184,2,Ochre); Line(choices,280,186,184,2,Ochre);
            Label(choices,"ВЫБЕРИТЕ ФРАКЦИЮ",0,186,374,32,21,Paper,true);
            for(int i=0;i<2;i++)
            {
                int item=i;
                float dx=i==0?-193:193;
                FrontGlyph plate = Key(choices,"Faction"+i,dx,32,372,222,()=>Pick(item));
                factionCards[i]=plate;
                var p=plate.rectTransform;
                badges[i]=Glyph(p,Crest(i),0,43,105,105,TeamColor[i]);
                ribbons[i]=Glyph(p,Insignia.Solid,0,-108,277,5,TeamColor[i]);
                selection[i]=Label(p,FactionNames[i],0,-33,348,38,30,Paper,true);
                Label(p,Playstyles[i],0,-73,342,35,24,Muted);
                Glyph(p,Insignia.Check,148,81,30,30,TeamColor[i]).gameObject.name="Chosen";
            }
            playButton=Key(choices,"Campaign",-148,-153,464,104,()=>OpenMap(pick));
            Label(playButton.rectTransform,"КАМПАНИЯ",0,0,344,64,36,Ink,true);
            Glyph(playButton.rectTransform,Insignia.Arrow,184,0,36,36,Ink);
            var quick=Key(choices,"Deploy",240,-153,282,104,()=>StartMatch(pick));
            Label(quick.rectTransform,"БЫСТРЫЙ БОЙ",0,0,256,64,27,Paper,true);
            menuError=Label(choices,"",0,231,768,42,24,Ember,true);
        }

        void Pick(int side)
        {
            menuError.text="";
            pick=side;
            for(int i=0;i<2;i++)
            {
                bool on=i==side;
                Paint(factionCards[i],on?Color.Lerp(Ink,TeamColor[i],.15f):Well,on?TeamColor[i]:Steel);
                badges[i].color=on?TeamColor[i]:Color.Lerp(TeamColor[i],Muted,.42f);
                selection[i].color=on?Paper:Muted;
                ribbons[i].gameObject.SetActive(on);
                factionCards[i].transform.Find("Chosen").gameObject.SetActive(on);
            }
            Paint(playButton,TeamColor[pick],Paper);
        }

        void StartMatch(int team)
        {
            pick=team;
            game.Begin(team);
            SyncPhase();
        }

        // Building blocks
        static Insignia Crest(int side) => side==0 ? Insignia.Sisters : Insignia.Orks;
        static Color Hex(int rgb) => (Color)new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color Alpha(Color c,float a) => new Color(c.r,c.g,c.b,a);
        static RectTransform Element(Transform parent,string name)
        {
            var child=new GameObject(name,typeof(RectTransform));
            child.layer=5; // UI
            var r=(RectTransform)child.transform;
            r.SetParent(parent,false);
            return r;
        }

        static RectTransform Fill(Transform parent,string name)
        {
            var r=Element(parent,name);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMax=r.offsetMin=Vector2.zero;
            return r;
        }

        static RectTransform Area(Transform parent,string name,float x,float y,float width,float height,
            float ax=.5f,float ay=.5f)
        {
            var r=Element(parent,name);
            r.anchorMin=r.anchorMax=new Vector2(ax,ay);
            r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(width,height);
            r.anchoredPosition=new Vector2(x,y);
            return r;
        }

        static void Paint(FrontGlyph image,Color c,Color outline)
        {
            image.color=c; image.Edge=outline;
        }
        static FrontGlyph InkShape(RectTransform rect,Insignia kind,Color color,Color edge=default)
        {
            var mark=rect.gameObject.AddComponent<FrontGlyph>();
            mark.raycastTarget=false;
            mark.Mark=kind;
            Paint(mark,color,edge);
            return mark;
        }
        static FrontGlyph Glyph(Transform parent,Insignia kind,float x,float y,float w,float h,Color c,Color edge=default)
            => InkShape(Area(parent,kind.ToString(),x,y,w,h),kind,c,edge);
        static FrontGlyph Line(Transform parent,float x,float y,float w,float h,Color c)
            => Glyph(parent,Insignia.Solid,x,y,w,h,c);
        static void Fade(Transform parent,bool high,float h,float a)
        {
            var r=Element(parent,"Grade");
            float anchor=high?1:0;
            r.anchorMin=new Vector2(0,anchor); r.anchorMax=new Vector2(1,anchor);
            r.pivot=new Vector2(.5f,anchor);
            r.sizeDelta=new Vector2(0,h);
            r.anchoredPosition=Vector2.zero;
            Color c=Hex(0x070D12);
            InkShape(r,Insignia.Fade,Alpha(c,high?0:a),Alpha(c,high?a:0));
        }
        static FrontGlyph Key(Transform parent,string name,float x,float y,float w,float h,Action press)
        {
            var r=Area(parent,name,x,y,w,h);
            FrontGlyph bg=InkShape(r,Insignia.Plate,Panel,Steel);
            Interactive(bg,press);
            return bg;
        }
        static void Interactive(FrontGlyph bg,Action press)
        {
            bg.raycastTarget=true;
            var b=bg.gameObject.AddComponent<UI.Button>();
            b.targetGraphic=bg;
            b.navigation=new UI.Navigation{mode=UI.Navigation.Mode.None};
            var colors=b.colors;
            colors.highlightedColor=new Color(1f,.95f,.85f);
            colors.pressedColor=new Color(.68f,.68f,.68f);
            colors.fadeDuration=.075f;
            b.colors=colors;
            b.onClick.AddListener(()=>press());
        }
        TMProLabel Label(Transform parent,string value,float x,float y,float w,float h,float size,Color color,
            bool bold=false,TextAlignmentOptions alignment=TextAlignmentOptions.Center)
        {
            var r=Area(parent,value.Length>0?value.Replace('/','·'):"Counter",x,y,w,h);
            var text=r.gameObject.AddComponent<TMProLabel>();
            text.font=font;
            text.raycastTarget=false;
            text.color=color;
            text.textWrappingMode=TextWrappingModes.NoWrap;
            text.enableAutoSizing=true;
            text.fontSize=size;
            text.fontSizeMax=size;
            text.fontSizeMin=size*.71f;
            text.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            text.alignment=alignment;
            text.overflowMode=TextOverflowModes.Truncate;
            text.text=value;
            return text;
        }
    }
}
