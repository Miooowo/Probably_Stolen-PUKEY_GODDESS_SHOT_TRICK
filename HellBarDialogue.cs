using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SaturdayTrick.Afterglow;
using static SaturdayTrick.DuelReadout;
using static SaturdayTrick.HellBarLayout;

namespace SaturdayTrick
{
    public sealed partial class HellBarView
    {
        RectTransform dialogue, toast, totals;
        TextMeshProUGUI speech, shadow, level, gain, values, proceed;
        Image challenge, sip, closeup;
        TextMeshProUGUI challengeLabel, sipLabel;
        BarPage? lastPage;
        float pageTime;
        static readonly Color Ink = new Color32(42, 18, 33, 255);

        static TextMeshProUGUI BarText(RectTransform parent, string name, float x, float y,
            float w, float h, float size, Color color)
        {
            var label = Label(parent, name, x, y, w, h, size, color);
            label.fontStyle = FontStyles.Bold;
            label.enableWordWrapping = false;
            return label;
        }

        void BuildTalk(RectTransform viewport)
        {
            dialogue = Child(viewport, "Conversation", 0, 0, Width, Height);
            var bg = Face(dialogue, Color.white, true);
            bg.sprite = HellBar.Focus;
            Click(bg, () =>
            {
                if (lastPage == BarPage.Toast) FinishToast();
                else if (lastPage == BarPage.Choices) HellBar.Act(BarAction.Back);
            }).transition = Selectable.Transition.None;
            closeup = Face(Child(dialogue, "Portrait", FaceX, FaceY, FaceW, FaceH), Color.white);
            closeup.sprite = HellBar.Portrait;
            var ribbon = Child(dialogue, "Ribbon", RibbonX, RibbonY, RibbonW, RibbonH);
            Face(ribbon, Color.white).sprite = HellBar.Strip;
            level = BarText(ribbon, "Level", 0, 0, RibbonW - 44, RibbonH, 29, Ink);
            shadow = BarText(dialogue, "Text shadow", LineX+3, LineY-4, LineW, LineH, 40, Color.black);
            speech = BarText(dialogue, "Line", LineX, LineY, LineW, LineH, 40, Color.white);
            speech.fontStyle = shadow.fontStyle = FontStyles.Bold | FontStyles.Italic;
            challenge = Choice("Challenge", ChallengeY, BarAction.Challenge, out challengeLabel);
            sip = Choice("Sip", SipY, BarAction.Sip, out sipLabel);

            totals = Child(dialogue, "Current drinks", 0, ValueY, ValueW, ValueH);
            Face(totals, new Color32(25, 4, 20, 215));
            values = BarText(totals, "Drinks", 0, 0, ValueW-20, ValueH, 33, Color.white);
            toast = Child(dialogue, "Toast", 0, SipY, ChoiceW, ChoiceH);
            Face(toast, Color.white).sprite = HellBar.Pink;
            gain = BarText(toast, "Gain", 0, 6, ChoiceW-38, ChoiceH, 36, Color.white);
            var hint = Child(toast, "Hint", 0, -211, 390, 52);
            Face(hint, new Color32(25, 4, 20, 200));
            proceed = BarText(hint, "Continue", 0, 0, 370, 50, 28, Color.white);
            dialogue.gameObject.SetActive(false);
        }

        Image Choice(string name, float y, BarAction action, out TextMeshProUGUI label)
        {
            var box = Child(dialogue, name, 0, y, ChoiceW, ChoiceH);
            var image = Face(box, Color.white, true);
            Click(image, () => HellBar.Act(action)).transition = Selectable.Transition.None;
            label = BarText(box, "Choice", 0, 6, ChoiceW - 48, ChoiceH, 40, Color.white);
            var hover=box.gameObject.AddComponent<BarChoiceHover>();
            hover.change=over=>Highlight(image,over);
            Highlight(image,false);
            return image;
        }

        static void Highlight(Image image,bool over)
        {
            if (image==null) return;
            image.sprite=over?HellBar.Pink:HellBar.Ash;
            image.color=over?Color.white:new Color32(51,45,48,255);
        }

        void FinishToast()
        {
            if (pageTime >= .25f) HellBar.Act(BarAction.Continue);
        }

        void RefreshDialogue(BarVisit visit, float dt)
        {
            pageTime = visit.Page == lastPage ? pageTime + dt : 0;
            if (lastPage == BarPage.Toast && Input.GetKeyDown(KeyCode.Space)) FinishToast();
            bool changed = visit.Page != lastPage;
            if (!changed && language == Loc.Current) return;
            if (changed) pageTime = 0;
            lastPage = visit.Page;
            language = Loc.Current;
            back.text = Loc.T("返回当铺");
            bool choices = visit.Page == BarPage.Choices;
            bool toasting = visit.Page == BarPage.Toast;
            // Keep the smiling counter actor in view for the toast and its exit.
            bool smiling = toasting || visit.Match.Player > 0;
            closeup.sprite = smiling ? HellBar.Smiling : HellBar.Portrait;
            closeup.preserveAspect = smiling;
            closeup.rectTransform.anchoredPosition = new Vector2(smiling ? Width*.29f : FaceX,FaceY);
            dialogue.gameObject.SetActive(choices || toasting);
            if (!dialogue.gameObject.activeSelf) return;
            level.text = visit.Round;
            speech.text = shadow.text = visit.Line;
            challengeLabel.text = Loc.T("和梵一决胜负");
            sipLabel.text = Loc.T("小饮一杯");
            gain.text = Loc.T("醉酒度    梵 +1    你 +1");
            values.text = visit.Values;
            proceed.text = Loc.T("点击或按空格继续");
            challenge.gameObject.SetActive(choices);
            sip.gameObject.SetActive(visit.CanSip);
            toast.gameObject.SetActive(toasting);
            totals.gameObject.SetActive(toasting || visit.Match.Player > 0);
            if (changed) { Highlight(challenge,false); Highlight(sip,false); }
        }
    }
}
