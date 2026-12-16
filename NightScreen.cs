using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static SaturdayTrick.DuelReadout;
using static SaturdayTrick.Afterglow;

namespace SaturdayTrick
{
    // The top-level canvas receives clicks from the full-screen veil.
    // Skip and OK have their own buttons and consume their own clicks.
    [DefaultExecutionOrder(-950)]
    public sealed class NightScreen : MonoBehaviour, IPointerClickHandler
    {
        internal GameObject Panel => layer.gameObject;
        RectTransform layer,film,card,skip,controls,arrow;
        Image backdrop,shade,veil;
        RawImage soul,light;
        TextMeshProUGUI caption,title,body,okText,hintText,skipText,previewText;
        Language? shownLanguage;
        CanvasGroup dialogue;
        CounterInputFilter filter;
        Texture2D paper,brush,flame,glow,frame;
        float shotTime,lineTime;
        NightPhase last;
        NightShot shot=(NightShot)(-1);
        bool test,disposed;
        static readonly Color Rose=new Color32(255,123,166,255);
        static readonly Color Ink=new Color32(29,12,25,255);
        static readonly Color Pearl=new Color32(255,241,245,255);
        static readonly Color Blush=new Color32(235,12,90,255);

        internal static NightScreen Create(bool test,bool memoOnly=false)
        {
            var obj=new GameObject("PGST.Night",typeof(RectTransform),typeof(Canvas),
                typeof(CanvasScaler),typeof(GraphicRaycaster));
            var view=obj.AddComponent<NightScreen>();
            try{view.Build(test,memoOnly);return view;}
            catch{view.Close();throw;}
        }

        static RectTransform Fill(RectTransform parent,string name)
        {
            var r=Child(parent,name,0,0,0,0);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            return r;
        }

        static Image Block(RectTransform r,Color color,bool hit=false)
        {
            var img=r.gameObject.AddComponent<Image>();
            img.color=color;img.raycastTarget=hit;
            return img;
        }

        static Texture2D Halo()
        {
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var px=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float u=(x-63.5f)/63.5f,v=(y-63.5f)/63.5f;
                float a=Mathf.Clamp01(1-u*u-v*v);
                px[x+size*y]=new Color32(255,255,255,(byte)(255*a*a));
            }
            tex.SetPixels32(px);tex.Apply(false,true);return tex;
        }

        void Build(bool preview,bool memoOnly)
        {
            test=preview;
            var c=GetComponent<Canvas>();
            c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=31000;
            var scaler=GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            layer=Fill((RectTransform)transform,"PGST.NightPanel");
            layer.gameObject.SetActive(false);
            veil=Block(layer,Color.black,true);
            Shield(layer);

            paper=ChallengePanel.Surface(false);brush=ChallengePanel.Surface(true);
            if(!memoOnly)BuildFilm();
            card=Child(layer,"Notice",0,24,796,253);
            Paint(card,paper,Color.white,false);
            Paint(Child(card,"Brush",0,69,410,48),brush,Pearl,false);
            title=Label(card,"Title",0,69,362,47,26,Ink);
            title.fontStyle=FontStyles.Bold;
            body=Label(card,"Body",0,-30,665,132,25,Pearl);
            body.alignment=TextAlignmentOptions.MidlineLeft;
            var ok=Child(card,"Confirm",0,-176,346,56);
            Click(Paint(ok,brush,Blush),NightRoom.Confirm);
            okText=Label(ok,"OK",0,0,200,52,26,Color.white);
            okText.fontStyle=FontStyles.Bold;
            card.gameObject.SetActive(false);
        }

        void BuildFilm()
        {
            flame=Wisp();glow=Halo();frame=NightFrame.Create();
            film=Child(layer,"Film",0,0,1600,900);
            var stage=Child(film,"Picture",0,0,1472,828);
            backdrop=Block(Fill(stage,"CG"),Color.white);
            backdrop.preserveAspect=true;
            light=Paint(Child(stage,"Halo",0,-83,540,540),glow,Blush,false);
            soul=Paint(Child(stage,"Soul",0,-83,190,200),flame,Rose,false);
            shade=Block(Fill(stage,"Fade"),Color.black);

            // The first three illustrations have their own black matte above the subject.
            var text=Child(stage,"Dialogue",0,266,1140,116);
            dialogue=text.gameObject.AddComponent<CanvasGroup>();
            caption=Label(text,"Line",0,0,1120,112,31,Pearl);
            caption.fontStyle=FontStyles.Bold;
            caption.lineSpacing=7;
            Paint(Fill(film,"Inlay"),frame,Color.white,false);

            controls=Fill(stage,"Controls");
            var hint=Child(controls,"Advance",-573,-367,270,48);
            Block(hint,new Color32(12,5,14,195));
            hintText=Label(hint,"Hint",-13,0,222,44,21,new Color32(240,214,224,255));
            arrow=Child(hint,"Arrow",108,0,20,16);
            for(int row=0;row<4;row++)
                Block(Child(arrow,"Pixel",0,5-row*3,21-row*6,3),Rose);

            skip=Child(controls,"Skip",622,-367,172,48);
            Block(skip,new Color32(184,143,158,210));
            var face=Block(Child(skip,"Button",0,0,168,44),new Color32(17,7,18,235),true);
            Click(face,NightRoom.Skip);
            skipText=Label(skip,"Caption",0,0,146,42,23,Pearl);
            if(test){
                var badge=Child(controls,"Preview",-630,367,154,42);
                Block(badge,new Color32(18,6,16,215));
                previewText=Label(badge,"Title",0,0,148,40,20,Rose);
            }
            film.gameObject.SetActive(false);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && last==NightPhase.Film)
                NightRoom.Advance();
        }

        void SetShot(NightReel.Cut cut)
        {
            shot=cut.Shot;
            shotTime=0;
            bool spirit=shot==NightShot.Soul;
            if(cut.ArtKey!=null){
                var loader=CustomUIManager.Instance;
                Sprite Art(string key)=>loader==null?null:loader.GetModSprite(ModEntry.Id,key,true);
                var art=Art(cut.ArtKey);
                if(art==null){
                    Debug.LogWarning(Loc.T("[SaturdayTrick] 缺少后屋插画 ")+cut.ArtKey);
                    art=(shot==NightShot.Chains?Art("pgst_night_04"):null)
                        ?? Art("pgst_night_01") ?? Art("pgst_midnight") ?? Art("pgst_room");
                }
                backdrop.sprite=art;
            }
            // Hold the final image under the fading black matte for the silent beat.
            backdrop.gameObject.SetActive(!spirit && backdrop.sprite!=null);
            light.gameObject.SetActive(spirit);
            soul.gameObject.SetActive(spirit);
            skip.gameObject.SetActive(!spirit && shot!=NightShot.Dark);
            if(spirit)TableController.Cue("soul");
        }

        void DrawFilm(NightReel.Cut cut)
        {
            // A new line on the same still does not flash the picture. The hand
            // close-up keeps the preceding text visible throughout the cut.
            if(cut.Shot!=shot)SetShot(cut);
            if(caption.text!=cut.Line){
                caption.text=cut.Line;
                lineTime=0;
            }
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            shotTime+=dt;lineTime+=dt;
            float fade=shot==NightShot.Soul ? .62f : shot==NightShot.Sofa ? .45f : .24f;
            bool dark=shot==NightShot.Dark;
            float alpha=dark ? Mathf.SmoothStep(0,1,shotTime/.58f) : 1-Mathf.SmoothStep(0,1,shotTime/fade);
            shade.color=new Color(0,0,0,alpha);
            dialogue.alpha=Mathf.SmoothStep(0,1,(lineTime-(dark ? .4f : 0))/.19f);
            arrow.anchoredPosition=new Vector2(108,3*Mathf.Sin(lineTime*4));
            if(shot==NightShot.Soul){
                float a=Mathf.Sin(shotTime*2.5f);
                soul.rectTransform.anchoredPosition=new Vector2(0,-83+10*a);
                light.color=new Color(1,.04f,.47f,.4f+.08f*a);
            }
        }

        void Bind()
        {
            var windows=RenderHandler.current!=null?RenderHandler.current.windowRootObject:null;
            if(filter!=null && filter.gameObject==windows)return;
            if(filter!=null){filter.modal=null;Destroy(filter);filter=null;}
            if(windows==null)return;
            filter=windows.AddComponent<CounterInputFilter>();
            filter.shopOnly=true;
            filter.modal=layer;
        }

        internal void Hide(){if(Panel.activeSelf)Panel.SetActive(false);}

        internal void Blackout()
        {
            // Cover the native location stage while its own blackscreen fades.
            if(film.gameObject.activeSelf)film.gameObject.SetActive(false);
            if(card.gameObject.activeSelf)card.gameObject.SetActive(false);
            if(!Panel.activeSelf)Panel.SetActive(true);
            last=NightPhase.Closed;
        }

        internal void Show(NightPhase phase,NightReel.Cut cut)
        {
            Bind();
            if(last!=phase || shownLanguage!=Loc.Current){
                shownLanguage=Loc.Current;
                okText.text=Loc.T("确定");
                if(hintText!=null)hintText.text=Loc.T("点击或按空格继续");
                if(skipText!=null)skipText.text=Loc.T("跳过");
                if(previewText!=null)previewText.text=Loc.T("F9  ·  预演");
                last=phase;
                bool memo=phase==NightPhase.Memo;
                if(film!=null)film.gameObject.SetActive(!memo);
                card.gameObject.SetActive(phase!=NightPhase.Film);
                veil.color=memo?new Color32(11,2,13,170):Color.black;
                if(phase!=NightPhase.Film){
                    if(!memo){
                        controls.gameObject.SetActive(false);
                        dialogue.alpha=0;
                        shade.color=new Color(0,0,0,.8f);
                    }
                    title.text=memo?NightReel.MemoTitle:NightReel.UnlockTitle+(test?Loc.T("  ·  测试"):"");
                    body.text=memo?NightReel.MemoText:test?NightReel.PreviewText:NightReel.UnlockText;
                }
            }
            if(phase==NightPhase.Film)DrawFilm(cut);
            if(!Panel.activeSelf)Panel.SetActive(true);
        }

        void Update()
        {
            try{NightRoom.Tick();}
            catch(Exception e){
                Debug.LogWarning(Loc.T("[SaturdayTrick] 后屋剧情已中止。")+e);
                NightRoom.Recover(this);
            }
        }

        void Release()
        {
            if(disposed)return;
            disposed=true;
            if(filter!=null){
                // Keep the release of the final OK off the underlying inventory.
                filter.suppressUntil=Time.frameCount;
                filter.modal=null;
                Destroy(filter);
            }

            foreach(var tex in new[]{paper,brush,glow,flame,frame})if(tex!=null)Destroy(tex);
        }

        internal void Close()
        {
            enabled=false;
            gameObject.SetActive(false);
            Release();
            Destroy(gameObject);
        }

        void OnDestroy(){Release();}
    }
}
