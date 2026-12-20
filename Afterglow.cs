using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SaturdayTrick.DuelReadout;

namespace SaturdayTrick
{
    public sealed class PlushTouch : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        internal Action take;
        public void OnPointerEnter(PointerEventData e)=>take?.Invoke();
        public void OnPointerClick(PointerEventData e)=>take?.Invoke();
    }

    [DefaultExecutionOrder(-1000)]
    public sealed class Afterglow : MonoBehaviour
    {
        static Afterglow current;
        readonly ShopLayout layout=new ShopLayout();
        readonly GameItemElement[] host=new GameItemElement[3];
        readonly RectTransform[] targets=new RectTransform[4];
        readonly int[] ids=new int[3], savedHosts=new int[3];
        readonly Vector2[] fallback=new Vector2[3];
        readonly List<GameItemElement> candidates=new List<GameItemElement>();
        readonly System.Random rng=new System.Random();
        RectTransform root,canvas,veil,card;
        Canvas surface;
        CounterInputFilter filter;
        TextMeshProUGUI title,details,wallet,action,toast,laterText,rejectText;
        Button buy;
        Texture2D flame,paper,brush;
        static readonly Color Ink=new Color32(35,12,34,255), Rose=new Color32(255,109,175,255);
        int selected=-1,rx,ry;
        bool bunny,ready,refreshOffers;
        float refresh,remain;
        static Camera Lens(Canvas c)=>c.renderMode==RenderMode.ScreenSpaceOverlay?null:c.worldCamera;

        internal static void Ensure()
        {
            if(current!=null || !PlayerStore.HasInstance || ModHelper.IsGameOver() || !SoulStore.Waiting)return;
            current=new GameObject("PGST.ShopSouls").AddComponent<Afterglow>();
        }
        internal static void Stop()
        {
            if(current==null)return;
            var old=current;
            current=null;
            old.enabled=false;
            old.Clear();
            Destroy(old.gameObject);
        }
        void Clear()
        {
            if(filter!=null){filter.modal=null;filter.targets=null;Destroy(filter);filter=null;}
            if(root!=null){root.gameObject.SetActive(false);Destroy(root.gameObject);root=null;}
            if(flame!=null)Destroy(flame);
            if(paper!=null)Destroy(paper);
            if(brush!=null)Destroy(brush);
            flame=paper=brush=null;
        }
        void OnDestroy(){if(current==this)current=null;Clear();}

        // Tiny pixel wisps with a tinted halo. One shared texture for all hosts.
        internal static Texture2D Wisp()
        {
            string[] rows={
                "         o      ","        owo     ","       owwwo    ","      owwwo     ",
                "   o  owwwo  o  ","  owoowwwwwoowo "," owwwwwwwwwwwwo "," owwwwwwwwwwwwo ",
                "owwwwwwwwwwwwwwo","owwwddwwwwddwwwo","owwwddwwwwddwwwo","owwwddwwwwddwwwo",
                "owwwwwwwwwwwwwwo"," owwwwwwwwwwwwo ","  owowwwwwwowo  ","   o oowwoo o   ",
                "       oo       "
            };
            var tex=new Texture2D(20,21,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[20*21];
            for(int y=0;y<21;y++)for(int x=0;x<20;x++){
                int dx=x-10,dy=y-9;
                int a=Math.Max(0,115-dx*dx-dy*dy);
                px[y*20+x]=new Color32(255,255,255,(byte)a);
            }
            for(int j=0;j<rows.Length;j++)for(int i=0;i<rows[j].Length;i++){
                char c=rows[j][i];
                if(c!=' ')px[(18-j)*20+i+2]=c=='w'?new Color32(255,255,255,255):
                    c=='d'?new Color32(35,4,43,255):new Color32(99,54,112,255);
            }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
        }
        static Color Hue(int i)=>i==Souls.Gold?new Color32(255,218,101,255):
            i==Souls.Silver?new Color32(211,222,255,255):i<7?Rose:
            i<14?new Color32(114,249,247,255):new Color32(206,165,255,255);

        internal static TextMeshProUGUI Label(RectTransform parent,string name,float x,float y,float w,float h,float pt,Color c)
        {
            var t=Child(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(FontLoader.Instance!=null && FontLoader.Instance.simplifiedChineseFont!=null)
                t.font=FontLoader.Instance.simplifiedChineseFont;
            t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;t.color=c;
            t.enableAutoSizing=true;t.fontSizeMax=t.fontSize=pt;t.fontSizeMin=14;
            return t;
        }
        internal static RawImage Paint(RectTransform r,Texture2D tex,Color color,bool hit=true)
        {
            var image=r.gameObject.AddComponent<RawImage>();
            image.texture=tex;image.color=color;image.raycastTarget=hit;
            return image;
        }
        internal static void Shield(RectTransform r)
        {
            r.gameObject.AddComponent<StoreUI>();
            r.gameObject.AddComponent<CounterSurface>();
        }
        internal static Button Click(Graphic face,Action callback)
        {
            var b=face.gameObject.AddComponent<Button>();
            b.navigation=new Navigation {mode=Navigation.Mode.None};
            b.targetGraphic=face;
            var colors=b.colors;
            colors.highlightedColor=new Color32(255,206,227,255);
            colors.pressedColor=Rose;
            b.colors=colors;
            b.onClick.AddListener(()=>callback());
            return b;
        }

        void Build(Canvas parent)
        {
            surface=parent;
            canvas=(RectTransform)parent.transform;
            root=Child(canvas,"PGST.Find",0,0,0,0);
            root.gameObject.SetActive(false);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
            root.offsetMin=root.offsetMax=Vector2.zero;
            flame=Wisp();paper=ChallengePanel.Surface(false);brush=ChallengePanel.Surface(true);
            for(int i=0;i<3;i++)
            {
                ids[i]=SoulStore.Slot(i);
                savedHosts[i]=SoulStore.Read("host"+i,-1);
                int n=i;
                var r=targets[i]=Child(root,"Soul "+i,0,0,50,53);
                Shield(r);
                Click(Paint(r,flame,Hue(ids[i])),()=>Inspect(n));
                r.gameObject.SetActive(ids[i]>=0);
                fallback[i]=new Vector2(.42f+i*.08f,.36f);
            }
            rx=SoulStore.Read("x");ry=SoulStore.Read("y");
            var plush=targets[3]=Child(root,"PGST.Rabbit",0,0,102,102);
            Shield(plush);
            var art=plush.gameObject.AddComponent<Image>();
            art.sprite=CustomUIManager.Instance.GetModSprite(ModEntry.Id,"pgst_rabbit",true);
            art.preserveAspect=true;
            plush.gameObject.AddComponent<PlushTouch>().take=Take;
            bunny=SoulStore.Read("bunny")>0 && art.sprite!=null;
            plush.gameObject.SetActive(bunny);
            toast=Label(root,"Found",0,0,190,52,27,new Color32(255,226,124,255));
            toast.fontStyle=FontStyles.Bold;
            toast.gameObject.SetActive(false);
            veil=Child(root,"PGST.SoulInspect",0,0,0,0);
            veil.anchorMin=Vector2.zero;veil.anchorMax=Vector2.one;
            veil.offsetMin=veil.offsetMax=Vector2.zero;
            veil.gameObject.AddComponent<Image>().color=new Color32(10,4,15,168);
            Shield(veil);
            card=Child(veil,"Offer",0,0,622,324);
            Paint(card,paper,Color.white,false);
            Paint(Child(card,"Stroke",0,101,384,50),brush,Rose,false);
            title=Label(card,"Name",0,101,349,50,28,Ink);title.fontStyle=FontStyles.Bold;
            details=Label(card,"Effect",0,19,555,91,23,Color.white);
            wallet=Label(card,"Balance",0,-46,520,36,19,Rose);
            var left=Child(card,"Leave",-190,-105,176,49);
            Click(Paint(left,brush,Color.white),CloseOffer);
            laterText=Label(left,"Caption",0,0,148,42,23,Ink);
            var reject=Child(card,"Decline",0,-105,164,49);
            Click(Paint(reject,brush,new Color32(196,177,204,255)),Decline);
            rejectText=Label(reject,"Caption",0,0,140,42,21,Ink);
            var right=Child(card,"Buy",190,-105,176,49);
            buy=Click(Paint(right,brush,Rose),Buy);
            action=Label(right,"Caption",0,0,148,42,23,Ink);
            veil.gameObject.SetActive(false);
            ready=true;
        }

        static bool CanAct()=>PlayerStore.HasInstance && !ModHelper.IsGameOver() &&
            PlayerStore.Instance.storeState==PlayerStore.StoreState.OPEN &&
            !NightRoom.Active && !ModHelper.IsOutsideStore() && !SoulInput.YieldToMenu() &&
            (ItemMouseDragHandler.current==null || !ItemMouseDragHandler.current.IsDraggingItem) &&
            (DialogUIManager.Instance==null || DialogUIManager.Instance.currentDialog==null);
        void Take()
        {
            if(!bunny || selected>=0 || !CanAct() || !SoulStore.Collect())return;
            if(filter!=null)filter.suppressUntil=Time.frameCount+1;
            bunny=false; targets[3].gameObject.SetActive(false);
            refreshOffers |= SoulStore.Read("bunny")>0;
            Feedback(Loc.T("＋50 信用点"));
        }
        void Feedback(string text)
        {
            remain=1.6f;
            toast.text=text;
            toast.gameObject.SetActive(true);
        }
        void Inspect(int slot)
        {
            if(selected>=0 || !CanAct() || ids[slot]<0)return;
            int id=ids[slot];
            var book=SoulStore.Load();
            selected=slot;
            laterText.text=Loc.T("先放着");
            rejectText.text=Loc.T("拒绝并遣散");
            title.text=book.Name(id);
            details.text=book.Effect(id);
            veil.gameObject.SetActive(true);
            Balance();
        }
        int lastCash=-1;
        void Balance()
        {
            int price=Souls.Price(ids[selected]);
            int cash=lastCash=PlayerStore.Instance.playerCash;
            wallet.text=Loc.F("持有 {0} 信用点", cash);
            buy.interactable=price==0 || cash>=price;
            action.text=price==0?Loc.T("免费领取"):cash>=price?Loc.F("购买   {0} 点", price):Loc.F("不足 {0} 点", price);
        }
        void CloseOffer(){
            if(selected>=0 && filter!=null)filter.suppressUntil=Time.frameCount+1;
            selected=-1;veil.gameObject.SetActive(false);
        }
        void Decline()
        {
            if(selected<0 || !CanAct())return;
            int slot=selected;
            if(SoulStore.Decline(slot,ids[slot]))DismissOffer(slot,Loc.T("灵魂已消散"));
        }
        void Buy()
        {
            if(selected<0 || !CanAct())return;
            int slot=selected,id=ids[slot];
            string name=SoulStore.Load().Name(id);
            if(!SoulStore.Buy(slot,id,StoreStation.GetDayCounter())){Balance();return;}
            DismissOffer(slot,Loc.F("获得 {0}", name));
        }
        void DismissOffer(int slot,string message)
        {
            ids[slot]=-1;host[slot]=null;
            targets[slot].gameObject.SetActive(false);
            refreshOffers |= ids[0]<0 && ids[1]<0 && ids[2]<0 && SoulStore.Waiting;
            CloseOffer();Feedback(message);
        }
        Vector2 Local(Vector2 point)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,point,Lens(surface),out var local);
            return local-canvas.rect.center;
        }
        bool Locate(GameItemElement item,out Vector2 point)
        {
            point=default;
            if(item==null || item.middle==null)return false;
            var r=item.rectTransform;
            if(r==null || !r.gameObject.activeInHierarchy)return false;
            var c=r.GetComponentInParent<Canvas>();
            if(c==null || !c.rootCanvas.isActiveAndEnabled)return false;
            point=Local(RectTransformUtility.WorldToScreenPoint(Lens(c.rootCanvas),r.TransformPoint(r.rect.center)));
            return point.x>=layout.Left && point.x<=layout.Right && point.y>=layout.Bottom && point.y<=layout.Top;
        }
        void FindHosts()
        {
            candidates.Clear();
            foreach(var item in PlayerStore.Instance.FindAllItem())
                if(item is GameItemElement e && Locate(e,out _))candidates.Add(e);
            for(int i=0;i<3;i++){
                host[i]=null;
                if(ids[i]<0 || savedHosts[i]<=0)continue;
                for(int j=0;j<candidates.Count;j++)
                    if(candidates[j].uniqueId==savedHosts[i]){
                        host[i]=candidates[j];candidates.RemoveAt(j);break;
                    }
            }
            for(int i=0;i<3 && candidates.Count>0;i++)
            {
                if(ids[i]<0 || host[i]!=null)continue;
                int j=rng.Next(candidates.Count);
                var h=host[i]=candidates[j];
                candidates.RemoveAt(j);
                // Only request the game's persistent ID for a chosen host.
                savedHosts[i]=h.GetUniqueID();
                SoulStore.Write("host"+i,savedHosts[i]);
            }
        }
        void Bind()
        {
            var windows=RenderHandler.current!=null?RenderHandler.current.windowRootObject:null;
            if(filter!=null && filter.gameObject==windows)return;
            if(filter!=null){filter.targets=null;filter.modal=null;Destroy(filter);filter=null;}
            if(windows==null || canvas.IsChildOf(windows.transform))return;
            filter=windows.AddComponent<CounterInputFilter>();
            filter.shopOnly=true;
            filter.surface=surface;filter.modal=veil;filter.targets=targets;
        }

        // ResolveEscape scans every active direct child of the paper canvas.
        // A persistent marker there would consume Back on every frame it reappears.
        static Canvas ShopCanvas()
        {
            var ui=StoreUIManager.Instance;
            var paper=ui.paperUICanvasObject;
            var menu=ui.escapeUIManager!=null?ui.escapeUIManager.menuPanel:null;
            foreach(var c in new[]{ui.primaryCanvas,ui.secondaryCanvas,ui.additionalCanvas})
            {
                if(c==null || !c.isActiveAndEnabled || c.GetComponent<GraphicRaycaster>()==null)continue;
                if(paper!=null && c.transform.IsChildOf(paper.transform))continue;
                if(menu!=null && c.transform.IsChildOf(menu.transform))continue;
                return c;
            }
            return null;
        }

        void Suspend()
        {
            if(filter!=null)filter.suppressUntil=-1;
            if(root==null || !root.gameObject.activeSelf)return;
            var events=EventSystem.current;
            var focus=events!=null?events.currentSelectedGameObject:null;
            if(focus!=null && focus.transform.IsChildOf(root) && !events.alreadySelecting)
                events.SetSelectedGameObject(null);
            selected=-1;
            veil.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        void Update()
        {
            // Observe Back without consuming it or toggling the game's menu.
            if(ready && SoulInput.YieldToMenu())Suspend();
        }
        void LateUpdate()
        {
            try{UpdateShop();}
            catch(Exception e){Debug.LogWarning(Loc.T("[SaturdayTrick] 灵魂暂留存档，下次开店重试。")+e);Stop();}
        }
        void UpdateShop()
        {
            if(!CanAct() || EmporiumEntry.Instance==null || CustomUIManager.Instance==null)
            {
                Suspend();
                return;
            }
            if(ready && root==null){Clear();ready=false;selected=-1;}
            if(!ready)
            {
                var parent=ShopCanvas();
                if(parent==null)return;
                Build(parent);
                var escape=StoreUIManager.Instance.escapeUIManager;
                if(escape!=null && escape.menuPanel!=null){
                    var layer=escape.menuPanel.transform;
                    while(layer!=null && layer.parent!=canvas)layer=layer.parent;
                    if(layer!=null)root.SetSiblingIndex(layer.GetSiblingIndex());
                }
            }
            Rect area=Screen.safeArea;
            if(area.width<=0 || area.height<=0)area=new Rect(0,0,Screen.width,Screen.height);
            var lo=Vector2.Max(Local(area.min),-.5f*canvas.rect.size);
            var hi=Vector2.Min(Local(area.max),.5f*canvas.rect.size);
            if(lo.x>=hi.x || lo.y>=hi.y){root.gameObject.SetActive(false);return;}
            layout.Resize(lo.x,lo.y,hi.x,hi.y);
            layout.Rabbit(rx,ry);
            float scale=layout.Scale;
            if(!root.gameObject.activeSelf){refresh=0;root.gameObject.SetActive(true);}
            Bind();
            if(selected<0 && (refresh-=Time.unscaledDeltaTime)<=0){FindHosts();refresh=.55f;}
            if(selected>=0 && lastCash!=PlayerStore.Instance.playerCash)Balance();
            card.localScale=Vector3.one*scale;card.anchoredPosition=(lo+hi)*.5f;
            for(int i=0;i<4;i++)
            {
                if(!targets[i].gameObject.activeSelf){layout.X[i]=float.NegativeInfinity;continue;}
                if(i<3)
                {
                    if(!Locate(host[i],out var pos))
                        pos=lo+Vector2.Scale(fallback[i],hi-lo);
                    layout.Attach(i,pos.x,pos.y+30*scale,bunny);
                }
                targets[i].localScale=Vector3.one*scale;
                targets[i].anchoredPosition=new Vector2(layout.X[i],layout.Y[i]+scale*4*Mathf.Sin(3*Time.unscaledTime+2*i));
            }
            if(remain>0)
            {
                remain-=Time.unscaledDeltaTime;
                toast.rectTransform.anchoredPosition=new Vector2((lo.x+hi.x)/2,hi.y-(80+15*remain)*scale);
                toast.rectTransform.localScale=Vector3.one*scale;
                if(remain<=0)toast.gameObject.SetActive(false);
            }
            if(remain<=0 && selected<0 && refreshOffers){Stop();Ensure();return;}
            if(remain<=0 && !bunny && ids[0]<0 && ids[1]<0 && ids[2]<0)Stop();
        }
    }
}
