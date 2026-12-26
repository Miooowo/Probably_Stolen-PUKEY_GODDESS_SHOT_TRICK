using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SaturdayTrick
{
    // Use the same physical raycast layer as the counter bell. Only the three
    // glasses accept a click, and only while the matching vanilla options are live.
    public sealed class CounterGlass : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal Action<int> select;
        internal int index;
        internal bool hover;
        internal Collider2D plane;
        internal Collider volume;
        internal bool available;
        internal void EnablePick(bool active)
        {
            if (plane != null) plane.enabled = active;
            if (volume != null) volume.enabled = active;
            available = active;
            if (!active) hover = false;
        }
        public void OnPointerEnter(PointerEventData e) { hover = available; }
        public void OnPointerExit(PointerEventData e) { hover = false; }
        public void OnPointerClick(PointerEventData e)
        {
            if (available && e.button == PointerEventData.InputButton.Left) select?.Invoke(index);
        }
    }

    internal sealed class CounterView
    {
        private readonly DuelReadout hud = new DuelReadout();
        private readonly ChallengePanel panel = new ChallengePanel();
        private CardFlight flight;
        private Duel current;
        private bool inspecting, tutorial;
        private readonly Sprite[] bottles = new Sprite[13];
        private readonly Dictionary<Art, Sprite> art = new Dictionary<Art, Sprite>();
        private readonly List<Texture2D> pixels = new List<Texture2D>();
        private readonly SpriteRenderer[] pieces = new SpriteRenderer[3];
        private readonly CounterGlass[] glass = new CounterGlass[3];
        private GameObject tray;
        private SpriteRenderer guest;
        private Sprite normal, tipsy, pact, defeat;
        private float time;
        private int mine, first, hers, extra;
        private bool reveal, pouring;

        internal void Build(Sprite reactions, Action<int> select, Action confirm)
        {
            hud.Build();
            panel.Build(hud.CanvasRoot,confirm);
            flight = new CardFlight(hud.CanvasRoot,false);
            var actor = StoreClientMono.Instance;
            if (actor == null || actor.image == null) return;
            guest = actor.image;
            normal = guest.sprite;
            var lost = ModEntry.DefeatPortrait();
            if(lost!=null)
            {
                defeat=Sprite.Create(lost.texture,lost.rect,new Vector2(.5f,.66f),
                    Mathf.Max(lost.rect.width/1.80f,lost.rect.height/1.76f),0,SpriteMeshType.FullRect);
            }
            if (reactions != null)
            {
                var rect = reactions.rect;
                rect.width *= .5f;
                Sprite Frame() => Sprite.Create(reactions.texture, rect, new Vector2(.5f,.66f),
                    Mathf.Max(rect.width / 1.80f,rect.height / 1.76f), 0, SpriteMeshType.FullRect);
                tipsy = Frame();
                rect.x += rect.width;
                pact = Frame();
            }

            var bell = Object.FindFirstObjectByType<StoreBell>();
            tray = new GameObject("PGST.Counter");
            tray.transform.SetParent(guest.transform, false);
            tray.layer = guest.gameObject.layer;
            // Fix the tray at the counter lip, independent of the client's idle animation.
            tray.transform.localPosition = new Vector3(0, -1.145f, -.06f);
            tray.transform.SetParent(guest.transform.parent, true);
            var baseRenderer = Piece("Tray", -1);
            baseRenderer.sprite = Icon(Art.Tray);
            baseRenderer.transform.localScale = new Vector3(3.05f,.52f,1);
            baseRenderer.transform.localPosition = new Vector3(0,-.17f,.01f);
            for (int i = 0; i < 3; i++)
            {
                pieces[i] = Piece("Glass " + i, i);
                var hit = pieces[i].gameObject;
                hit.layer = bell == null ? tray.layer : bell.gameObject.layer;
                var pick = glass[i] = hit.AddComponent<CounterGlass>();
                pick.index = i;
                pick.select = select;
                if (bell != null && bell.GetComponent<Collider>() != null)
                {
                    var collider = hit.AddComponent<BoxCollider>();
                    collider.size = new Vector3(.38f,.43f,.028f);
                    pick.volume = collider;
                }
                else
                {
                    var collider = hit.AddComponent<BoxCollider2D>();
                    collider.size = new Vector2(.38f,.43f);
                    pick.plane = collider;
                }
                pick.EnablePick(false);
            }
        }

        private SpriteRenderer Piece(string name, int order)
        {
            var obj = new GameObject(name);
            obj.layer = tray.layer;
            obj.transform.SetParent(tray.transform,false);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = guest.sortingLayerID;
            // The vanilla counter is drawn at 7 and the bell at 10.
            sr.sortingOrder = guest.sortingOrder + (order < 0 ? 6 : 7);
            return sr;
        }

        private Sprite Icon(Art key)
        {
            if (art.TryGetValue(key,out var icon)) return icon;
            var data = Glassware.Paint(key);
            int side = data.GetLength(0);
            var rgba = new Color32[side*side];
            for (int y=0;y<side;y++) for (int x=0;x<side;x++)
            {
                int c = data[x,y];
                if (c >= 0) rgba[(side-1-y)*side+x] = new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
            }
            var tex = new Texture2D(side,side,TextureFormat.RGBA32,false)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,name="PGST."+key};
            pixels.Add(tex);
            tex.SetPixels32(rgba);
            tex.Apply(false,true);
            icon = Sprite.Create(tex,new Rect(0,0,side,side),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            art.Add(key,icon);
            return icon;
        }

        private Sprite BottleArt(Bottle drink)
        {
            int n = drink.Id / 10;
            if (bottles[n] != null) return bottles[n];
            var raw = ModEntry.Bottles[n];
            if (raw == null && CustomUIManager.Instance != null)
                raw = CustomUIManager.Instance.GetModSprite(ModEntry.Id,drink.Key,true);
            if (raw == null) return Icon(drink.Strong ? Art.Strong : Art.Mild);
            var r = raw.rect;
            // Same footprint as the previous bottles (43 visible pixels at 100 PPU).
            // Keep the neck of the right-hand bottle below the native dialogue.
            raw.texture.filterMode = FilterMode.Bilinear;
            return bottles[n] = Sprite.Create(raw.texture,r,new Vector2(.5f,.51f),
                Mathf.Max(r.height/.43f,r.width/.37f),0,SpriteMeshType.FullRect);
        }

        internal void Present(Duel d, string receipt, bool intro, bool hand)
        {
            current=d;
            inspecting=hand;
            tutorial=intro;
            hud.Present(d);
            panel.Present(d,intro,hand);
            if (tray == null) return;
            time = 0;
            mine = d.Skipped ? -1 : d.MyCup;
            first=d.FirstCup;
            hers = d.HerCup;
            extra = d.ExtraCup;
            reveal = hers >= 0;
            pouring = d.Phase == Stage.Bottles;
            if (guest != null && normal != null)
            {
                if ((d.Phase == Stage.Win || (d.Phase==Stage.Left && d.Wins>0)) && defeat != null) guest.sprite = defeat;
                else if (d.Phase == Stage.Perdition && pact != null) guest.sprite = pact;
                else if (d.Guest * 5 >= d.GuestLimit * 3 && tipsy != null) guest.sprite = tipsy;
                else guest.sprite = normal;
            }
            tray.SetActive(d.Phase != Stage.Left && d.Phase != Stage.Rule);
            if (!tray.activeSelf) return;
            for (int i=0;i<3;i++)
            {
                var b = d.VisibleBottle(i);
                pieces[i].sprite = pouring ? BottleArt(b) : Icon(!d.Visible(i) ?
                    Art.Secret : b.Strong ? Art.RedCup : Art.BlueCup);
                glass[i].EnablePick(false);
            }
            Tick(false,false,0);
        }

        internal void Tick(bool paused, bool allowPick, float dt)
        {
            hud.Tick(paused,dt);
            panel.Tick(paused);
            flight?.Tick(current,paused || inspecting,dt);
            if (tray == null || !tray.activeSelf) return;
            if (!paused) time += dt;
            int hovered=-1;
            for (int i=0;i<3;i++)
            {
                var pick = glass[i];
                bool preview=pouring && !paused && !inspecting && !tutorial && current.At(i).Gift!=Card.None;
                bool enabled=preview || (allowPick && first!=i);
                if (pick.available != enabled) pick.EnablePick(enabled);
                if(preview && pick.hover)hovered=i;
                float rise = pick.hover ? .066f : 0;
                float zoom = pick.hover ? 1.10f : 1f;
                float tilt = 0;
                float offset = 0;
                var piece = pieces[i];
                bool own=i==mine || i==first;
                if (reveal && (own || i == hers || i == extra))
                {
                    float lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - (own ? .10f : 0f)) / .83f));
                    rise += lift * (own ? .22f : .45f) + .026f;
                    offset = (own ? .12f : -.12f) * lift;
                    tilt = (own ? -17f : 25f) * lift;
                    zoom += lift * (own ? .35f : .05f);
                }
                else if(!reveal && i==first) rise+=.12f;
                else if (!reveal) rise += .06f * (1f - Mathf.Clamp01((time - i * .04f) / .2f));
                piece.transform.localPosition = new Vector3((i - 1) * .425f + offset, rise, 0);
                piece.transform.localRotation = Quaternion.Euler(0,0,tilt);
                piece.transform.localScale = new Vector3(zoom,zoom,1);
                piece.color = pick.hover ? new Color32(255,157,200,255) :
                    reveal && !own && i != hers && i != extra ? new Color32(160,139,166,185) : Color.white;
            }
            panel.Preview(current,hovered);
        }

        internal void Dispose()
        {
            if (guest != null && normal != null && (guest.sprite == tipsy || guest.sprite == pact || guest.sprite==defeat))
                guest.sprite = normal;
            if (tray != null) { tray.SetActive(false); Object.Destroy(tray); }
            if (tipsy != null) Object.Destroy(tipsy);
            if (pact != null) Object.Destroy(pact);
            if (defeat != null) Object.Destroy(defeat);
            foreach (var sprite in art.Values) Object.Destroy(sprite);
            foreach (var bottle in bottles) if (bottle != null) Object.Destroy(bottle);
            foreach (var tex in pixels) Object.Destroy(tex);
            flight?.Dispose();
            hud.Dispose();
            panel.Dispose();
        }

        internal static GameObject ShowEnding(Sprite image)
        {
            var ui = GameOverUIManager.Instance;
            if (ui == null || ui.uiPanel == null) return null;
            var panel = ui.uiPanel.transform;
            var slot = panel.Find("Art");
            image.texture.filterMode = FilterMode.Bilinear;
            var artSlot = slot != null ? slot.GetComponent<Image>() : null;
            var rect = DuelReadout.Child(artSlot != null ? slot : panel, "PGST.Perdition",0,0,0,0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (artSlot != null)
            {
                rect.gameObject.AddComponent<PerditionBackdrop>().Replace(artSlot,image);
                return rect.gameObject;
            }
            // On other game versions put the image above the frame but below its text.
            rect.SetAsFirstSibling();
            rect.anchorMin = new Vector2(.08f,.36f);
            rect.anchorMax = new Vector2(.92f,.95f);
            var picture = rect.gameObject.AddComponent<Image>();
            picture.sprite = image;
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            rect.gameObject.AddComponent<PerditionBackdrop>();
            return rect.gameObject;
        }
    }

    // Lives on a private child. Never destroy the host's Art, panel or buttons.
    public sealed class PerditionBackdrop : MonoBehaviour
    {
        private Image slot;
        private Sprite previous, injected;
        private bool keepAspect;
        private Image.Type mode;
        internal void Replace(Image target, Sprite art)
        {
            slot = target;
            previous = target.overrideSprite == target.sprite ? null : target.overrideSprite;
            keepAspect = target.preserveAspect;
            mode = target.type;
            injected = art;
            target.type = Image.Type.Simple;
            target.preserveAspect = true;
            target.overrideSprite = art;
        }
        private void Restore()
        {
            if (slot != null && slot.overrideSprite == injected)
            {
                slot.overrideSprite = previous;
                slot.preserveAspect = keepAspect;
                slot.type = mode;
            }
            slot = null;
        }
        private void OnDisable()
        {
            Restore();
            Destroy(gameObject);
        }
        private void OnDestroy() => Restore();
    }
}
