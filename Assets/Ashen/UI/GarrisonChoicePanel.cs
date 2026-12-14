using UnityEngine;
using TextLabel=TMPro.TextMeshProUGUI;
using Button=UnityEngine.UI.Button;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        RectTransform garrisonPanel;
        TextLabel garrisonTitle,garrisonHint,garrisonCount,garrisonAcceptText;
        FrontGlyph garrisonAccept;
        readonly FrontGlyph[] garrisonKeys=new FrontGlyph[9],garrisonSymbols=new FrontGlyph[9],garrisonMarks=new FrontGlyph[9];
        readonly TextLabel[] garrisonLabels=new TextLabel[9],garrisonRoles=new TextLabel[9];
        int choiceRegion,choiceMask;
        Match choiceBattle;
        bool choiceWriteFailed;

        bool CanChooseGarrison=>game.Phase==2&&War!=null&&game.Won&&!game.Defending&&
            game.LastRegion==game.Mission&&War.CanChoosePair(game.Mission,game.Session);

        void DrawGarrisonChoice()
        {
            garrisonPanel=Fill(results,"GarrisonPicker");
            InkShape(garrisonPanel,Insignia.Solid,Alpha(Ink,.84f)).raycastTarget=true;
            var panel=Area(garrisonPanel,"GarrisonPanel",0,0,772,782);
            InkShape(panel,Insignia.Plate,Well,Steel);
            Glyph(panel,Insignia.Fortress,-317,328,65,65,Amber);
            garrisonTitle=Label(panel,"",-25,333,492,67,40,Paper,true);
            garrisonCount=Label(panel,"",294,332,140,54,34,Sea,true);
            Label(panel,"При обороне здания начнут с I уровня на тех же местах.",0,271,712,49,25,Muted);
            for(int i=1;i<=8;i++)
            {
                int slot=i;
                var key=garrisonKeys[i]=Key(panel,"GarrisonSlot"+i,i%2==1?-182:182,
                    178-113*((i-1)/2),350,101,()=>ToggleGarrison(slot));
                var cell=key.rectTransform;
                garrisonSymbols[i]=Glyph(cell,Insignia.Mine,-132,0,58,58,Muted);
                garrisonLabels[i]=Label(cell,"",5,20,210,46,29,Paper,true);
                garrisonRoles[i]=Label(cell,"",5,-22,219,40,22,Muted);
                garrisonMarks[i]=Glyph(cell,Insignia.Check,140,0,42,42,Sea);
            }
            garrisonHint=Label(panel,"",0,-246,711,47,25,Muted,true);
            var cancel=Key(panel,"CancelGarrison",-213,-319,284,88,CancelGarrison);
            Label(cancel.rectTransform,"ОТМЕНА",0,0,257,56,28,Paper,true);
            garrisonAccept=Key(panel,"ConfirmGarrison",151,-319,408,88,CommitGarrison);
            garrisonAcceptText=Label(garrisonAccept.rectTransform,"",0,0,379,62,29,Ink,true);
            garrisonPanel.gameObject.SetActive(false);
        }

        void OpenGarrisonChoice()
        {
            if(!CanChooseGarrison||garrisonPanel.gameObject.activeSelf)return;
            choiceRegion=game.Mission;
            choiceBattle=game.Session;
            choiceMask=War.GarrisonSlots(choiceRegion);
            choiceWriteFailed=false;
            garrisonTitle.text="ГАРНИЗОН   /   "+PlaceName(choiceRegion).ToUpper();
            reportBody.gameObject.SetActive(false);
            garrisonPanel.gameObject.SetActive(true);
            RefreshGarrisonChoice();
        }

        bool ViewingGarrison=>garrisonPanel.gameObject.activeSelf&&choiceBattle==game.Session&&
            game.Mission==choiceRegion&&CanChooseGarrison;

        void ToggleGarrison(int slot)
        {
            if(!ViewingGarrison)return;
            int bit=1<<slot;
            if((CampaignState.GarrisonCandidates(game.Mine)&bit)==0)return;
            if((choiceMask&bit)==0&&CampaignState.GarrisonCount(choiceMask)==2)
            {
                garrisonHint.color=Amber;
                garrisonHint.text="Сначала снимите отметку с одного из двух зданий.";
                return;
            }
            choiceMask^=bit;
            RefreshGarrisonChoice();
        }

        void RefreshGarrisonChoice()
        {
            int eligible=CampaignState.GarrisonCandidates(game.Mine);
            int count=CampaignState.GarrisonCount(choiceMask);
            for(int i=1;i<=8;i++)
            {
                var b=game.Mine.Slots[i];
                bool pickable=(eligible&(1<<i))!=0,chosen=(choiceMask&(1<<i))!=0;
                bool built=b.Kind>=1&&b.Kind<=6;
                var key=garrisonKeys[i];
                key.GetComponent<Button>().interactable=pickable;
                Paint(key,chosen?Hex(0x123431):pickable?Panel:Ink,chosen?Sea:pickable?Steel:Slate);
                var symbol=garrisonSymbols[i];
                symbol.Mark=pickable?Insignia.Headquarters+b.Kind:Insignia.Lock;
                symbol.color=chosen?Sea:pickable?Amber:Faint;
                garrisonMarks[i].Mark=chosen?Insignia.Check:Insignia.Plus;
                garrisonMarks[i].color=chosen?Sea:pickable?Muted:Color.clear;
                garrisonLabels[i].text=SlotNames[i]+"   "+(built?Site[game.Team,b.Kind]:"Свободно");
                garrisonLabels[i].color=pickable?Paper:Faint;
                garrisonRoles[i].text=pickable?Purpose[b.Kind]:!built?"Нет здания":b.Busy?"В работе":"Разрушено";
                garrisonRoles[i].color=chosen?Sea:pickable?Muted:Faint;
            }
            bool ready=count==2;
            garrisonCount.text=count+" / 2";
            garrisonCount.color=ready?Sea:Amber;
            garrisonHint.text=ready?"Для замены снимите отметку и выберите другое здание.":"Выберите два здания для обороны.";
            garrisonHint.color=ready?Muted:Amber;
            garrisonAccept.GetComponent<Button>().interactable=ready;
            Paint(garrisonAccept,ready?Accent:Panel,ready?Paper:Steel);
            garrisonAcceptText.color=ready?Ink:Muted;
            garrisonAcceptText.text=choiceWriteFailed?"ПОВТОРИТЬ ЗАПИСЬ":"СОХРАНИТЬ";
        }

        void CommitGarrison()
        {
            if(!ViewingGarrison||!War.TryGarrisonPair(choiceRegion,choiceBattle,choiceMask,out int pair))return;
            int previous=War.garrison[choiceRegion];
            if(pair!=previous||game.PendingSave)
            {
                War.garrison[choiceRegion]=pair;
                if(!game.SaveChanges())
                {
                    War.garrison[choiceRegion]=previous;
                    choiceWriteFailed=true;
                    garrisonHint.color=Ember;
                    garrisonHint.text="Сбой записи. Повторите попытку или отмените выбор.";
                    garrisonAcceptText.text="ПОВТОРИТЬ ЗАПИСЬ";
                    return;
                }
            }
            CloseGarrison();
        }

        void CancelGarrison()
        {
            if(!ViewingGarrison)return;
            // Restore the original snapshot if a failed PlayerPrefs write staged the new pair.
            if(choiceWriteFailed)game.SaveChanges();
            CloseGarrison();
        }

        void CloseGarrison()
        {
            garrisonPanel.gameObject.SetActive(false);
            reportBody.gameObject.SetActive(true);
            choiceBattle=null;
            RefreshResults();
        }
    }
}
