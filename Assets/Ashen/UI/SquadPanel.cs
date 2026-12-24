using UnityEngine;
using Caption = TMPro.TextMeshProUGUI;
using Portrait = UnityEngine.UI.RawImage;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        static readonly string[] SquadNames = { "ПЕХОТА", "ЭЛИТА", "ТЕХНИКА" };
        static readonly string[,] EquipmentNames =
        {
            { "Багряный панцирь", "Солнечный диск", "Латы ордена", "Клинки света", "Бронепояс", "Ионные пушки" },
            { "Шипованный доспех", "Трёхстволка", "Стальной панцирь", "Парные стволы", "Стальные экраны", "Огненные пушки" }
        };
        readonly FrontGlyph[] squadCards = new FrontGlyph[3], gearCards = new FrontGlyph[2];
        readonly Portrait[] squadIcons = new Portrait[3], squadFigures = new Portrait[2];
        readonly Caption[] squadCounts = new Caption[3], gearTitles = new Caption[2], gearCosts = new Caption[2];
        readonly Caption[] squadHp = new Caption[2], squadPower = new Caption[2];
        FrontGlyph gearApply;
        Caption squadFaction, squadRole, gearAfter, gearHint, gearApplyLabel, gearPrompt, gearPayment;
        RectTransform gearDialog, squadTitle, squadBack, comparison;
        CampaignState squadOwner;
        Texture2D squadAtlas;
        int squadGroup, squadSlot;

        static Portrait SquadPortrait(Transform parent, float x, float y, float size)
        {
            var image = Area(parent,"Portrait",x,y,size,size).gameObject.AddComponent<Portrait>();
            image.raycastTarget = false;
            return image;
        }

        void DrawSquad(RectTransform parent)
        {
            InkShape(Fill(parent,"Armory"), Insignia.Plate, Ink, Steel).raycastTarget = true;
            squadTitle=Label(parent,"ОТРЯД",-278,463,172,60,42,Paper,true).rectTransform;
            squadFaction = Label(parent,"",1,463,347,50,26,Muted,true);
            var back = Key(parent,"LeaveSquad",281,463,182,80,CloseCitySquad);
            squadBack=back.rectTransform;
            Label(back.rectTransform,"К БАЗЕ",0,0,160,54,29,Paper,true);

            for (int i = 0; i < 3; i++)
            {
                int group = i;
                var key = squadCards[i] = Key(parent,"Squad"+i,251*(i-1),337,239,136,() =>
                {
                    squadGroup = group;
                    squadSlot = War.Gear(group,0) == 1 && War.Gear(group,1) == 0 ? 1 : 0;
                    RefreshSquad();
                });
                var card = key.rectTransform;
                squadIcons[i] = SquadPortrait(card,-60,0,112);
                Label(card,SquadNames[i],49,21,126,48,26,Paper,true);
                squadCounts[i] = Label(card,"",49,-21,126,42,26,Sea,true);
            }

            var view = comparison = Area(parent,"Comparison",0,52,742,402);
            InkShape(view,Insignia.Plate,Well,Slate);
            squadRole = Label(view,"",0,160,690,58,33,Paper,true);
            Label(view,"СЕЙЧАС",-239,106,221,38,23,Muted,true);
            gearAfter = Label(view,"",239,106,241,38,23,Amber,true);
            Glyph(view,Insignia.Arrow,0,2,50,50,Steel);
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? -239 : 239;
                squadFigures[i] = SquadPortrait(view,x,-7,195);
                squadHp[i] = Label(view,"",x,-124,211,48,32,Paper,true);
                squadPower[i] = Label(view,"",x,-171,211,48,32,Paper,true);
            }
            Line(view,0,-97,679,2,Slate);
            Label(view,"Прочность",0,-124,216,44,27,Muted);
            Label(view,"Базовая атака",0,-171,216,44,27,Muted);

            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                var key = gearCards[i] = Key(parent,"Equipment"+i,i==0?-189:189,-237,366,144,() =>
                {
                    squadSlot = slot;
                    RefreshSquad();
                });
                var card = key.rectTransform;
                Glyph(card,i==0?Insignia.Armour:Insignia.Target,-141,37,37,37,Amber);
                string bonus = i==0 ? "БРОНЯ  +"+CampaignState.ArmourPercent+"%" : "ОРУЖИЕ  +"+CampaignState.WeaponPercent+"%";
                Label(card,bonus,10,38,247,41,24,Muted,true);
                gearTitles[i] = Label(card,"",0,-2,338,42,29,Paper,true);
                gearCosts[i] = Label(card,"",0,-43,334,38,24,Sea,true);
            }
            gearHint = Label(parent,"",0,-355,738,57,26,Muted);
            gearApply = Key(parent,"ApplyEquipment",0,-446,740,101,ApplyGear);
            gearApplyLabel = Label(gearApply.rectTransform,"",0,0,692,69,31,Ink,true);

            gearDialog = Fill(parent,"ConfirmEquipment");
            InkShape(gearDialog,Insignia.Solid,Alpha(Ink,.86f)).raycastTarget = true;
            var dialog = Area(gearDialog,"Purchase",0,0,741,376);
            InkShape(dialog,Insignia.Plate,Panel,Steel);
            Label(dialog,"КУПИТЬ И НАДЕТЬ?",0,128,680,68,39,Paper,true);
            gearPrompt = Label(dialog,"",0,55,676,63,31,Amber,true);
            gearPayment = Label(dialog,"",0,-6,676,58,28,Paper);
            var cancel = Key(dialog,"Cancel",-174,-103,328,94,RefreshSquad);
            Label(cancel.rectTransform,"ОТМЕНА",0,0,302,58,28,Paper,true);
            var buy = Key(dialog,"Purchase",174,-103,328,94,ConfirmGear);
            Paint(buy,Amber,Paper);
            Label(buy.rectTransform,"ПОДТВЕРДИТЬ",0,0,304,58,28,Ink,true);
            gearDialog.gameObject.SetActive(false);
        }

        void ArrangeSquad()
        {
            squadPage.sizeDelta=wide?new Vector2(1550,724):new Vector2(780,1040);
            squadTitle.anchoredPosition=wide?new Vector2(-659,300):new Vector2(-278,463);
            squadFaction.rectTransform.anchoredPosition=wide?new Vector2(-342,300):new Vector2(1,463);
            squadBack.anchoredPosition=wide?new Vector2(660,300):new Vector2(281,463);
            for(int i=0;i<3;i++)
                squadCards[i].rectTransform.anchoredPosition=new Vector2(251*(i-1)-(wide?382:0),wide?170:337);
            comparison.anchoredPosition=wide?new Vector2(-382,-124):new Vector2(0,52);
            for(int i=0;i<2;i++)
            {
                var card=gearCards[i].rectTransform;
                card.anchoredPosition=wide?new Vector2(389,160-160*i):new Vector2(i==0?-189:189,-237);
                card.sizeDelta=new Vector2(wide?720:366,144);
            }
            gearHint.rectTransform.anchoredPosition=wide?new Vector2(389,-145):new Vector2(0,-355);
            gearApply.rectTransform.anchoredPosition=wide?new Vector2(389,-274):new Vector2(0,-446);
        }

        void ShowKit(Portrait image, int group, int armour, int weapon)
        {
            // Each class occupies one row. Equipment order is standard, weapon, armour, both.
            image.texture = squadAtlas;
            image.uvRect = new Rect((2*armour+weapon)*.25f,(2-group)/3f,.25f,1f/3);
        }

        void RefreshSquad()
        {
            gearDialog.gameObject.SetActive(false);
            if (squadOwner != War)
            {
                squadOwner = War;
                squadGroup = squadSlot = 0;
                squadAtlas = Resources.Load<Texture2D>("Armory/Company"+War.team);
            }
            squadFaction.text = FactionNames[War.team];
            for (int i = 0; i < 3; i++)
            {
                bool selected = i == squadGroup;
                Paint(squadCards[i],selected?Slate:Panel,selected?Accent:Steel);
                int armour = War.Gear(i,0), weapon = War.Gear(i,1);
                ShowKit(squadIcons[i],i,armour,weapon);
                squadCounts[i].text = (armour+weapon)+" / 2";
                squadCounts[i].color = armour+weapon>0?Sea:Muted;
            }

            int kind = squadGroup*2;
            Profile unit = game.Rules.units[6*War.team+kind];
            squadRole.text = unit.role.ToUpper();
            int current = War.Gear(squadGroup,squadSlot);
            gearAfter.text = current==0?"С УЛУЧШЕНИЕМ":"БЕЗ УЛУЧШЕНИЯ";
            for (int i = 0; i < 2; i++)
            {
                int level = i==0?current:1-current;
                ShowKit(squadFigures[i],squadGroup,squadSlot==0?level:War.Gear(squadGroup,0),
                    squadSlot==1?level:War.Gear(squadGroup,1));
                Profile preview = War.PreviewGear(unit,kind,squadSlot,level);
                squadHp[i].text = preview.health.ToString("0.##");
                squadPower[i].text = preview.power.ToString("0.##");
                Color change = level==1?Sea:Ember;
                squadHp[i].color = i==1 && squadSlot==0?change:Paper;
                squadPower[i].color = i==1 && squadSlot==1?change:Paper;
                bool selected = i==squadSlot;
                Paint(gearCards[i],selected?Slate:Panel,selected?Accent:Steel);
                gearTitles[i].text = EquipmentNames[War.team,squadGroup*2+i];
                bool owned = War.HasGear(squadGroup,i);
                gearCosts[i].text = !owned ? War.GearPrice(squadGroup,i)+" сплава" :
                    War.Gear(squadGroup,i)==1 ? "Надето" : "На складе";
                gearCosts[i].color = owned?Sea:Amber;
            }
            int cost = War.GearPrice(squadGroup,squadSlot);
            bool bought = War.HasGear(squadGroup,squadSlot);
            bool canApply = War.PendingTruck<0 && (bought || War.alloy>=cost);
            gearHint.text = squadGroup switch
            {
                0 => "Для всей обычной пехоты в боях за регионы",
                1 => "Для всей элитной пехоты в боях за регионы",
                _ => "Для всей боевой техники, включая флагман"
            };
            gearApplyLabel.text = War.PendingTruck>=0 ? "ЗАВЕРШИТЕ ОБОРОНУ КАРАВАНА" :
                !canApply ? "НЕ ХВАТАЕТ "+(cost-War.alloy)+" СПЛАВА" :
                !bought ? "КУПИТЬ И НАДЕТЬ   /   "+cost+" СПЛАВА" :
                current==1 ? "СНЯТЬ   /   БЕСПЛАТНО" : "НАДЕТЬ   /   БЕСПЛАТНО";
            gearApply.GetComponent<UnityEngine.UI.Button>().interactable = canApply;
            Paint(gearApply,canApply?Accent:Slate,canApply?Paper:Steel);
            gearApplyLabel.color = canApply?Ink:Paper;
        }

        void ApplyGear()
        {
            if (game.Phase!=3 || War!=squadOwner || War.PendingTruck>=0) return;
            if (War.HasGear(squadGroup,squadSlot))
            {
                if (War.SetGear(squadGroup,squadSlot,1-War.Gear(squadGroup,squadSlot))) SaveGear();
                return;
            }
            int price = War.GearPrice(squadGroup,squadSlot);
            if (price>War.alloy) { RefreshSquad(); return; }
            gearPrompt.text = SquadNames[squadGroup]+"   /   "+gearTitles[squadSlot].text;
            gearPayment.text = "Цена "+price+" сплава. Останется "+(War.alloy-price)+".";
            gearDialog.gameObject.SetActive(true);
        }

        void ConfirmGear()
        {
            if (!gearDialog.gameObject.activeInHierarchy || game.Phase!=3 || War!=squadOwner) return;
            if (War.BuyGear(squadGroup,squadSlot)) SaveGear();
            else RefreshSquad();
        }

        void SaveGear()
        {
            gearDialog.gameObject.SetActive(false);
            game.SaveChanges();
            UpdateBoard();
        }
    }
}
