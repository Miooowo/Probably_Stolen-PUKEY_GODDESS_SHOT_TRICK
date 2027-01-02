using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static SaturdayTrick.DuelReadout;

namespace SaturdayTrick
{
    // The inventory scans every raycast hit for a TreeNodeRender, including
    // hits behind ordinary UI graphics. Reject those hits at the inventory root.
    public sealed class CounterInputFilter : MonoBehaviour, ICanvasRaycastFilter
    {
        internal RectTransform modal, card;
        internal RectTransform[] targets;
        internal Canvas surface;
        internal int suppressUntil=-1;
        internal bool shopOnly;

        public bool IsRaycastLocationValid(Vector2 point, Camera eventCamera)
        {
            if(shopOnly && (HellBar.DebugOpen || SoulInput.YieldToMenu()))return true;
            if(Time.frameCount<=suppressUntil)return false;
            if (modal != null && modal.gameObject.activeInHierarchy) return false;
            if (surface == null) return true;
            var cam = surface.renderMode == RenderMode.ScreenSpaceOverlay ? null : surface.worldCamera;
            if(targets!=null)foreach(var t in targets)
                if(t!=null && t.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(t,point,cam))
                    return false;
            return card == null || !card.gameObject.activeInHierarchy || !RectTransformUtility.RectangleContainsScreenPoint(card,point,cam);
        }
    }

    public sealed class CounterSurface : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        internal Action<bool> Hover;
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData data) => Hover?.Invoke(false);
        private void OnDisable() => Hover?.Invoke(false);
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData data)
        {
            Hover?.Invoke(true);
            if (OverlayHandler.current != null) OverlayHandler.current.HideTooltip();
        }
    }

    internal sealed class ChallengePanel
    {
        private CounterInputFilter filter;
        private Canvas surface;
        private RectTransform canvas, panel, veil, intro, leader, summary;
        private TextMeshProUGUI title, body, totals, payout, subtitle;
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[3];
        private Vector2 origin;
        private bool showIntro, present;
        private Texture2D paper, brush;
        private Button ok;
        private Duel coin;
        private float offset;
        private static readonly Color Ink = new Color32(27,15,28,255);
        private static readonly Color Pink = new Color32(255,60,158,255);
        private static readonly Color Chalk = new Color32(251,241,247,255);

        private TextMeshProUGUI Type(Transform parent, string name, float x, float y, float w, float h,
            float pt, Color color, bool left = false)
        {
            var t = Child(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            var f = FontLoader.Instance;
            if (f != null && f.simplifiedChineseFont != null) t.font = f.simplifiedChineseFont;
            t.raycastTarget = false;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(pt, Loc.Current == Language.English ? 11 : 13);
            t.fontSizeMax = pt;
            t.fontSize = pt;
            t.enableWordWrapping = false;
            t.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            t.color = color;
            return t;
        }

        // Reproducible ragged paper and broad brush strokes. No shared Unity
        // random state, no extra external font, and no per-frame texture work.
        internal static Texture2D Surface(bool band)
        {
            const int w=640;
            int h = band ? 40 : 180;
            var px = new Color32[w*h];
            var r = new System.Random(812);
            int l=0, right=0;
            for (int y=0;y<h;y++)
            {
                if (y%3==0)
                {
                    l = band ? r.Next(38) : r.Next(3);
                    right = band ? r.Next(38) : r.Next(3);
                }
                for (int x=0;x<w;x++)
                {
                    int u = Math.Min(x,w-1-x);
                    int v = Math.Min(y,h-1-y);
                    int edge = Math.Min(x-l,w-1-x-right);
                    if (band)
                    {
                        if (edge>=0 && v>=r.Next(2)) px[y*w+x]=new Color32(255,255,255,(byte)(248-r.Next(10)));
                        continue;
                    }
                    int nick = (x+97*(y>h/2?1:0))%149;
                    float dist = Mathf.Min(edge, v-(nick<8?8-nick:0),u+v-7);
                    if (dist<0) continue;
                    float noise = Mathf.PerlinNoise(x*.018f,y*.031f);
                    int tone = (int)(12+21*(1f-(float)y/h)+14*noise+r.Next(4));
                    px[y*w+x]=dist<1.6f ? new Color32(172,144,157,200) :
                        new Color32((byte)(tone+6),(byte)tone,(byte)(tone+8),237);
                }
            }
            var tex = new Texture2D(w,h,TextureFormat.RGBA32,false)
                { name=band?"PGST.Brush":"PGST.Paper", filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false,true);
            return tex;
        }

        private RawImage Paint(RectTransform rect, Texture2D tex, Color color)
        {
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = tex;
            image.color = color;
            return image;
        }

        internal void Build(RectTransform parent, Action accept)
        {
            canvas = parent;
            leader = DialogUIManager.Instance.dialogChoiceBubbles[0].transform as RectTransform;
            if (leader != null) origin = leader.anchoredPosition;
            paper = Surface(false);
            brush = Surface(true);
            panel = Child(canvas,"PGST.Challenge",0,0,608,152);
            surface = canvas.GetComponent<Canvas>();
            Paint(panel,paper,Color.white).raycastTarget = true;
            panel.gameObject.AddComponent<StoreUI>();
            panel.gameObject.AddComponent<CounterSurface>();
            titleBand=Child(panel,"Rose stroke",0,44,352,29);
            Paint(titleBand,brush,new Color32(255,28,137,255));
            preview=Child(panel,"Gift",0,125,608,88);
            Paint(preview,paper,Color.white);
            gift=Type(preview,"Source",0,0,564,76,21,Chalk,true);
            preview.gameObject.SetActive(false);
            var badge=Child(panel,"Guide badge",-218,44,150,37);
            var fill=Paint(badge,brush,new Color32(255,154,201,255));
            guideTab=Type(badge,"Guide tab",0,0,135,36,16,Ink);
            guideTab.fontStyle=FontStyles.Bold;
            guideTab.raycastTarget=true;
            guidePanel=Child(panel,"Round guide",0,264,744,322);
            Paint(guidePanel,paper,Color.white);
            guideHeading=Type(guidePanel,"Selection",0,125,630,33,19,Pink);
            guideList=Type(guidePanel,"Drinks",0,84,630,40,19,Chalk);
            guideLevels=Type(guidePanel,"Levels",0,36,630,37,20,Pink);
            for(int i=0;i<12;i++)
                guideRanks[i]=Type(guidePanel,"Card "+i,(i/4-1)*238,-5-i%4*36,232,33,17,Chalk);
            guidePanel.gameObject.SetActive(false);
            guideTab.gameObject.AddComponent<CounterSurface>().Hover=visible=>{
                if(fill!=null)fill.color=visible ? Pink : new Color32(255,154,201,255);
                if(guidePanel!=null)guidePanel.gameObject.SetActive(visible);
            };
            title = Type(panel,"Title",0,44,234,31,21,Ink);
            title.fontStyle = FontStyles.Bold;
            body = Type(panel,"Rule",0,-18,548,86,21,Chalk,true);
            summary = Child(panel,"Bonus",0,0,608,152);
            for (int i=0;i<3;i++)
                names[i] = Type(summary,"Bottle "+i,(i-1)*188,7,183,32,19,Chalk);
            Paint(Child(summary,"Line",0,-12,551,1),brush,new Color32(255,214,228,103));
            totals = Type(summary,"Math",-69,-40,412,40,19,Chalk,true);
            payout = Type(summary,"Credits",202,-39,140,51,34,Chalk);
            payout.fontStyle = FontStyles.Bold;
            subtitle = Type(panel,"Caption",0,-46,548,36,19,Chalk,true);
            veil = Child(canvas,"PGST.FirstVisit",0,0,0,0);
            veil.anchorMin = Vector2.zero; veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var dim = veil.gameObject.AddComponent<Image>();
            dim.color = new Color32(5,1,7,184);
            dim.raycastTarget = true;
            veil.gameObject.AddComponent<StoreUI>();
            veil.gameObject.AddComponent<CounterSurface>();
            intro = Child(veil,"Invitation",0,0,880,324);
            Paint(intro,paper,Color.white);
            Paint(Child(intro,"White stroke",0,96,438,48),brush,Chalk);
            var heading = Type(intro,"Title",0,96,395,52,26,Ink);
            heading.fontStyle = FontStyles.Bold;
            heading.text = Loc.T("俄罗斯轮盘赌豪饮生存战");
            var hint = Type(intro,"Help",0,-28,744,174,25,Chalk,true);
            hint.lineSpacing = 18;
            hint.enableWordWrapping = true;
            hint.text = Loc.T("从 3 只酒杯中选择你的命运吧。灌醉恶魔，让她吐出灵魂就算你赢；你吐了就算输。\n") +
                Loc.T("两人同时醉倒，免费重赛。");
            var button = Child(intro,"OK",0,-209,350,54);
            var face = Paint(button,brush,Chalk);
            face.raycastTarget = true;
            ok = button.gameObject.AddComponent<Button>();
            ok.targetGraphic = face;
            var colors = ok.colors;
            colors.highlightedColor = new Color32(255,105,173,255);
            colors.pressedColor = Pink;
            ok.colors = colors;
            ok.onClick.AddListener(() => accept());
            var caption = Type(button,"Label",0,0,300,50,31,Ink);
            caption.text = Loc.T("确定");
            caption.fontStyle = FontStyles.Bold;
            veil.gameObject.SetActive(false);
        }

        private RectTransform guidePanel, titleBand;
        private TextMeshProUGUI guideTab,guideHeading,guideList,guideLevels;
        private readonly TextMeshProUGUI[] guideRanks=new TextMeshProUGUI[12];

        private void RefreshGuide(Duel d,bool show)
        {
            guideTab.transform.parent.gameObject.SetActive(show);
            titleBand.sizeDelta=new Vector2(show?254:352,29);
            title.rectTransform.sizeDelta=new Vector2(show?234:298,31);
            if(!show){guidePanel.gameObject.SetActive(false);return;}
            guideTab.text=Loc.T("酒单与卡级 · 悬停");
            guideHeading.text=d.RackHint;
            guideList.text=d.RoundBottle(0)+"    /    "+d.RoundBottle(1)+"    /    "+d.RoundBottle(2);
            guideLevels.text=Loc.T("酒诡卡等级");
            for(int i=0;i<guideRanks.Length;i++)
            {
                var card=(Card)(i+1);
                guideRanks[i].text=Tricks.Name(card)+"  "+d.RankInfo(card);
            }
        }

        private RectTransform preview;
        private TMPro.TextMeshProUGUI gift;
        private int previewSlot=-1;
        internal void Preview(Duel d,int slot)
        {
            if(preview==null || previewSlot==slot)return;
            previewSlot=slot;
            string info=d.GiftPreview(slot);
            gift.text=info;
            preview.gameObject.SetActive(info.Length>0);
        }

        internal void Present(Duel d, bool tutorial, bool hand)
        {
            Preview(d,-1);
            present = d.Phase != Stage.Left;
            showIntro = tutorial;
            RefreshGuide(d,!tutorial && !hand && !d.CoinPending &&
                (d.Phase==Stage.Bottles || d.Phase==Stage.Cups));
            coin = d.CoinPending ? d : null;
            bool rule = d.Phase == Stage.Rule;
            summary.gameObject.SetActive(!hand && !rule);
            body.gameObject.SetActive(hand || rule);
            subtitle.gameObject.SetActive(rule);
            if (!present) return;
            if (rule)
            {
                title.text = Loc.T("梵诡   ") + d.Pending.Name;
                body.rectTransform.anchoredPosition = new Vector2(0,-3);
                body.rectTransform.sizeDelta = new Vector2(548,59);
                body.color = Pink;
                body.enableWordWrapping = true;
                body.text = d.Pending.Effect;
                subtitle.text = Loc.F("更改规则   {0} 点                       接受   免费", d.RulePrice);
            }
            else if (hand)
            {
                title.text = Loc.T("酒诡   手牌") + $"  {d.Hand.Count}/{d.HandLimit}" + (d.Minimum>0 ? Loc.T("   醉酒度 ≥ ")+d.Minimum :
                    d.Tax>0 ? Loc.F("   每张 {0} 点", d.Tax) : d.Allowed!=Card.None ? Loc.T("   限 ")+Tricks.Name(d.Allowed) : "");
                body.rectTransform.anchoredPosition = new Vector2(0,-18);
                body.rectTransform.sizeDelta = new Vector2(548,88);
                body.color = Chalk;
                string lines = "";
                for(int i=d.HandPage;i<Math.Min(d.Hand.Count,d.HandPage+d.PageSize);i++)
                {
                    lines += (lines.Length>0?"\n":"")+"<color=#FF83B5>"+d.SlotLabel(i)+"</color>    "+d.SlotEffect(i);
                }
                body.enableWordWrapping = false;
                body.text = lines;
            }
            else
            {
                bool choosing = d.Phase == Stage.Cups;
                bool reveal = !choosing && d.Phase != Stage.Bottles;
                title.text = d.Phase==Stage.Tie ? Loc.T("平局 · 免费重赛") : d.BackRoom ? Loc.T("超醉   今夜可前往梵的房门") :
                    d.Overkill?Loc.T("超醉胜利  ·  Overkill"):d.Phase==Stage.Win && !d.Practice?Loc.T("胜利"):reveal ? Loc.T("挑战结算") : d.ChallengeTitle;
                for (int i=0;i<3;i++)
                {
                    string slot = i==0?Loc.T("左"):i==1?Loc.T("中"):Loc.T("右");
                    if (reveal) slot = i==d.MyCup||i==d.FirstCup?(d.Skipped?Loc.T("碎"):Loc.T("你")):i==d.HerCup||i==d.ExtraCup?Loc.T("梵"):Loc.T("余");
                    else if(choosing && i==d.FirstCup)slot=Loc.T("已选");
                    string math=d.CupFormula(i);
                    string name=d.Visible(i)?d.VisibleBottle(i).Name:Loc.T("？");
                    string value=math.Length>0?math:d.StrengthAt(i).ToString();
                    string separator=math.Length>0 || Loc.Current==Language.English ? "\n" : "  ";
                    names[i].text = (reveal || choosing ? slot+"  ":"") + name +
                        (d.StrengthKnown(i)?separator+"<color=#FFDC92><b>"+value+"</b></color>":"");
                }
                totals.text = d.LastBonus>0 ? CounterNotes.Payout(d) :
                    Loc.F("基础 {0}   同类 ×{1}   特殊酒 {2}   ", d.Points, d.Multiplier, d.Specials)+(d.Powers.Income==2?Loc.T("守财奴 ×2"):Loc.F("剧情等级 {0}", d.Story));
                payout.text = d.Phase!=Stage.Bottles && d.LastBonus==0
                    ? Loc.F("已到账 +{0}",d.Reward)
                    : Loc.T("<size=52%><color=#FF75AE>信用点</color></size>  +") + (d.LastBonus>0 ? d.LastBonus : d.Reward);
            }
        }

        private void BindInventory()
        {
            var windows = RenderHandler.current != null ? RenderHandler.current.windowRootObject : null;
            if (filter != null && filter.gameObject == windows) return;
            UnbindInventory();
            if (windows == null || canvas.IsChildOf(windows.transform)) return;
            filter = windows.AddComponent<CounterInputFilter>();
            filter.modal = veil;
            filter.card = panel;
            filter.surface = surface;
        }

        private void UnbindInventory()
        {
            if (filter == null) return;
            filter.modal = filter.card = null;
            filter.surface = null;
            Object.Destroy(filter);
            filter = null;
        }

        private void Shift(float y)
        {
            if (leader == null || Mathf.Approximately(y,offset)) return;
            // The game's scaler recomputes every following row from the first row.
            leader.anchoredPosition = origin - new Vector2(0,y);
            offset = y;
            DialogUIManager.Instance?.ApplyBubbleScale();
        }

        internal void Tick(bool paused)
        {
            if (canvas == null || panel == null || veil == null) return;
            bool active = present && !paused;
            if (panel.gameObject.activeSelf != active) panel.gameObject.SetActive(active);
            if (veil.gameObject.activeSelf != (active && showIntro))
            {
                veil.gameObject.SetActive(active && showIntro);
                if (active && showIntro && OverlayHandler.current != null)
                    OverlayHandler.current.HideTooltip();
            }
            if (!active) { Shift(0); return; }
            if(coin!=null && coin.CoinPending)
            {
                coin.AdvanceCoin(Time.unscaledDeltaTime);
                title.text=coin.CoinPreview;
            }
            BindInventory();
            Vector2 size = canvas.rect.size;
            if (size.y <= 0 || size.x <= 0) return;
            intro.localScale = Vector3.one * Mathf.Min(size.y/1080f,size.x/1080f);
            if (showIntro)
            {
                ok.interactable = DialogUIManager.Instance.dialogChoiceBubbles[0].gameObject.activeInHierarchy;
                veil.SetAsLastSibling();
            }
            // Bottom of the frame just above the shifted first choice. Use the
            // actual canvas coordinates, including pillarboxing and UI scale.
            float top = -.11f * size.y, scale = 1, choiceScale = 2;
            if (leader != null && leader.parent != null)
            {
                var toCanvas = canvas.worldToLocalMatrix * leader.parent.localToWorldMatrix;
                scale = Mathf.Abs(toCanvas.MultiplyVector(Vector3.up).y);
                if (scale <= .001f) return;
                top = canvas.InverseTransformPoint(leader.position).y + offset * scale - canvas.rect.center.y;
                choiceScale = Mathf.Abs(leader.localScale.y)*scale;
            }
            var box = new CounterGeometry(size.x,size.y,top,choiceScale);
            Shift(box.Drop/scale);
            panel.localScale = Vector3.one*box.Scale;
            panel.anchoredPosition = new Vector2(box.X,box.Y);
            guidePanel.anchoredPosition=new Vector2(Mathf.Max(-534f,388f-(size.x*.5f+box.X)/box.Scale),264f);
        }

        internal void Dispose()
        {
            UnbindInventory();
            Shift(0);
            if (panel != null) { panel.gameObject.SetActive(false); Object.Destroy(panel.gameObject); }
            if (veil != null) { veil.gameObject.SetActive(false); Object.Destroy(veil.gameObject); }
            if (paper != null) Object.Destroy(paper);
            if (brush != null) Object.Destroy(brush);
        }
    }
}
