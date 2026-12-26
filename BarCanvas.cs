using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static SaturdayTrick.DuelReadout;

namespace SaturdayTrick
{
    // A non-interactive receipt. One deal per reveal even if balance or locale changes.
    internal sealed class CardFlight
    {
        readonly RectTransform root;
        readonly List<RectTransform> cards = new List<RectTransform>();
        int round = -1, rematches = -1;
        float elapsed;
        internal CardFlight(RectTransform parent, bool bar)
        {
            root = Child(parent,"PGST.Draw",0,0,1,1);
            root.anchorMin = root.anchorMax = new Vector2(bar ? .17f : .19f, bar ? .51f : .70f);
            if (!bar) root.localScale = Vector3.one * Mathf.Min(parent.rect.height/1080f,parent.rect.width/1920f);
            root.gameObject.SetActive(false);
        }

        internal void Tick(Duel d, bool hidden, float dt)
        {
            if (root == null) return;
            bool show = !hidden && d != null && d.Phase == Stage.Reveal && d.Draws.Count > 0;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            if (round != d.Round || rematches!=d.Rematches)
            {
                round=d.Round;
                rematches=d.Rematches;
                elapsed=0;
                foreach(var old in cards) UnityEngine.Object.Destroy(old.gameObject);
                cards.Clear();
                for(int i=0;i<d.Draws.Count;i++)
                {
                    var c=d.Draws[i];
                    var tile = Child(root,"Reward",0,0,164,338);
                    cards.Add(tile);
                    Afterglow.Paint(tile,Texture2D.whiteTexture,new Color32(32,12,31,232),false);
                    var sheet=HellBar.Sheet;
                    if (sheet!=null)
                    {
                        var tex=sheet.texture;
                        var r=BarBoard.Tile("card"+(int)c);
                        var face=Afterglow.Paint(Child(tile,"Face",0,44,130,230),tex,
                            c==Card.Liver ? new Color32(147,255,223,255) : Color.white,false);
                        face.uvRect=new Rect((float)r.x/tex.width,1f-(float)(r.y+r.h)/tex.height,
                            (float)r.w/tex.width,(float)r.h/tex.height);
                    }
                    Afterglow.Label(tile,"Name",0,-94,154,42,23,new Color32(255,215,154,255)).text=Tricks.Name(c);
                    Afterglow.Label(tile,"Source",0,-139,154,46,19,Color.white).text=d.DrawSource(i);
                }
            }
            elapsed+=dt;
            root.SetAsLastSibling();
            float step=Mathf.Min(172f,620f/cards.Count);
            for(int i=0;i<cards.Count;i++)
            {
                float t=Mathf.Clamp01((elapsed-.24f-i*.11f)/.46f);
                float left=1-t;
                var r=cards[i];
                r.anchoredPosition=new Vector2((i-(cards.Count-1)*.5f)*step+370*left*left,
                    -140*left+74*Mathf.Sin(Mathf.PI*t));
                float size=t*step/172f;
                r.localScale=new Vector3(size*Mathf.Abs(Mathf.Cos(Mathf.PI*t)),size,1);
                r.localRotation=Quaternion.Euler(0,0,-18*left);
            }
        }
        internal void Dispose() { if(root!=null) UnityEngine.Object.Destroy(root.gameObject); }
    }

    internal sealed class BarChoiceHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        internal System.Action<bool> change;
        public void OnPointerEnter(PointerEventData e) => change?.Invoke(true);
        public void OnPointerMove(PointerEventData e) => change?.Invoke(true);
        void OnDisable() => change?.Invoke(false);
        public void OnPointerExit(PointerEventData e) => change?.Invoke(false);
    }

    // Keep one set of canvas elements for the visit. Repaint on a move, locale
    // change, balance change or coin flip, not on every Update.
    internal sealed class BarCanvas
    {
        readonly BarDuel table;
        readonly BarPlayback playback;
        readonly Image accelerator;
        int pointerSlot = -1;
        (BarMove move,int index) hover=(BarMove.None,-1);
        readonly BarBoard layout = new BarBoard();
        readonly RectTransform root;
        readonly List<RawImage> art = new List<RawImage>();
        readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        readonly List<Image> inputs = new List<Image>();
        int revision = -1, cash;
        Language language;
        bool heads;

        internal BarCanvas(RectTransform parent, BarDuel table)
        {
            this.table = table;
            root = Child(parent,"Hell Bar Duel",0,0,1920,1080);
            root.localScale = Vector3.one * (HellBarLayout.Width/1920f);
            playback=new BarPlayback(table,HellBar.Play);
            accelerator=Child(root,"Accelerate",0,0,1920,1080).gameObject.AddComponent<Image>();
            accelerator.color=Color.clear;
            Afterglow.Click(accelerator,playback.Accelerate).transition=Selectable.Transition.None;
            accelerator.gameObject.SetActive(false);
        }

        static Color32 Tint(uint n) => new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,(byte)(n>>24));

        static void Place(Graphic graphic,BarBoard.Part p)
        {
            var r=graphic.rectTransform;
            r.anchoredPosition=new Vector2(p.X-960,540-p.Y);
            r.sizeDelta=new Vector2(p.W,p.H);
            r.localRotation=Quaternion.Euler(0,0,p.Angle);
            r.SetAsLastSibling();
            if (!graphic.gameObject.activeSelf) graphic.gameObject.SetActive(true);
            graphic.color=Tint(p.Tint);
        }

        static void Hide<T>(List<T> list,int from) where T:Graphic
        {
            for(int i=from;i<list.Count;i++) list[i].gameObject.SetActive(false);
        }

        void DrawImage(BarBoard.Part p,int index)
        {
            if (index==art.Count) art.Add(Afterglow.Paint(Child(root,"Art",0,0,1,1),null,Color.white,false));
            var img=art[index];
            img.uvRect = new Rect(0,0,1,1);
            if (p.Bottle != 0)
            {
                var bottle=ModEntry.Bottles[p.Bottle/10];
                if(bottle == null)
                {
                    img.texture=HellBar.Sheet.texture;
                    p.Art="cup";
                }
                else
                {
                    img.texture=bottle.texture;
                    float k=Mathf.Min((float)p.W / img.texture.width,(float)p.H / img.texture.height);
                    int height=Mathf.RoundToInt(img.texture.height*k);
                    p.Y+=(p.H-height)/2;
                    p.H=height;
                    p.W=Mathf.RoundToInt(img.texture.width*k);
                }
            }
            if (p.Art=="stage") img.texture=HellBar.DuelStage.texture;
            else if (p.Art=="solid") img.texture=Texture2D.whiteTexture;
            else if (p.Art=="pink") img.texture=HellBar.Pink.texture;
            else if (p.Art=="ash") img.texture=HellBar.Ash.texture;
            else if (p.Art=="strip") img.texture=HellBar.Strip.texture;
            else if (p.Art!=null)
            {
                var rect=BarBoard.Tile(p.Art);
                var tex=HellBar.Sheet.texture;
                img.texture=tex;
                img.uvRect=new Rect((float)rect.x/tex.width,1f-(float)(rect.y+rect.h)/tex.height,
                    (float)rect.w/tex.width,(float)rect.h/tex.height);
            }
            Place(img,p);
        }

        void DrawLabel(BarBoard.Part p,int index)
        {
            if(index==labels.Count)
            {
                var label=Afterglow.Label(root,"Value",0,0,1,1,34,Color.white);
                label.fontStyle=FontStyles.Bold;
                labels.Add(label);
            }
            var t=labels[index];
            var fonts=FontLoader.Instance;
            if (fonts!=null)
            {
                var font=p.Serif ? fonts.notoSerif_Bold ?? fonts.notoSerif : fonts.simplifiedChineseFont;
                if (font!=null && font!=t.font) t.font=font;
            }
            t.fontSizeMax=t.fontSize=p.Size;
            t.enableWordWrapping=p.H>=p.Size*2;
            t.text=p.Text;
            Place(t,p);
        }

        void DrawInput(BarBoard.Part p,int index)
        {
            if (index==inputs.Count)
            {
                int slot=index;
                var surface=Child(root,"Action",0,0,1,1).gameObject.AddComponent<Image>();
                var button=Afterglow.Click(surface,()=>Press(slot));
                button.transition=Selectable.Transition.None;
                // Use the same raycast target for hover and click, including rotated buttons.
                var pointer=surface.gameObject.AddComponent<BarChoiceHover>();
                pointer.change=over=>
                {
                    if (over) pointerSlot=slot;
                    else if (pointerSlot==slot) pointerSlot=-1;
                };
                inputs.Add(surface);
                actions.Add(default);
            }
            if (pointerSlot==index && (actions[index].Action!=p.Action || actions[index].Index!=p.Index))
                pointerSlot=-1;
            actions[index]=p;
            p.Tint=0; // Hit surface only. BarBoard owns hover feedback.
            Place(inputs[index],p);
        }

        readonly List<BarBoard.Part> actions = new List<BarBoard.Part>();
        void Press(int index)
        {
            if (HellBar.Visit?.Table!=table || revision!=table.Revision) return;
            var p=actions[index];
            playback.Press(p.Action,p.Index,PlayerStore.Instance.playerCash);
        }

        internal void Render()
        {
            var d=table.Match;
            float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
            d.AdvanceCoin(dt);
            bool playing=playback.Busy;
            if(playing)
            {
                if(Input.GetKeyDown(KeyCode.Space)) playback.Accelerate();
                playback.Tick(dt,PlayerStore.Instance.playerCash);
            }
            // The input pool can be rebound to different moves between decisions.
            if (playing || revision!=table.Revision) pointerSlot=-1;
            var pointed=(move:BarMove.None,index:-1);
            if (pointerSlot>=0)
            {
                var action=actions[pointerSlot];
                pointed=(action.Action,action.Index);
            }

            if(!playing && revision==table.Revision && language==Loc.Current &&
               cash==PlayerStore.Instance.playerCash && heads==d.Heads && hover==pointed) return;
            hover=pointed;
            revision=table.Revision;
            heads=d.Heads;
            cash=PlayerStore.Instance.playerCash;
            language=Loc.Current;
            layout.Draw(table,cash,playback,hover.move,hover.index);
            int a=0,b=0,c=0;
            foreach(var p in layout.Parts)
            {
                if(p.Action!=BarMove.None) DrawInput(p,c++);
                else if(p.Text!=null) DrawLabel(p,b++);
                else DrawImage(p,a++);
            }
            Hide(art,a);Hide(labels,b);Hide(inputs,c);
            if(accelerator.gameObject.activeSelf!=playback.Busy)
                accelerator.gameObject.SetActive(playback.Busy);
            if(playback.Busy) accelerator.rectTransform.SetAsLastSibling();
        }
    }
}
