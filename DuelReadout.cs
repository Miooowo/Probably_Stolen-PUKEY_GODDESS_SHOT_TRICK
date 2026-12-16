using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SaturdayTrick
{
    // A non-interactive child of the store canvas. Coordinates below are in 720p units.
    internal sealed class DuelReadout
    {
        private static readonly Color Rose = new Color32(255,131,171,255);
        private static readonly Color Mint = new Color32(139,247,226,255);
        private RectTransform root, canvas;
        internal RectTransform CanvasRoot => canvas;
        private Texture2D plate;
        private Column femme, you;
        private Vector2 lastSize;
        private TMP_FontAsset font;
        private TextMeshProUGUI progress;


        internal static RectTransform Child(Transform parent, string name, float x, float y, float w, float h)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var r = (RectTransform)obj.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        public void Build()
        {
            var bubbles = DialogUIManager.Instance.clientBubble;
            var native = bubbles != null ? bubbles.GetComponentInParent<Canvas>(true) : null;
            canvas = (native != null ? native.rootCanvas : StoreUIManager.Instance.primaryCanvas).transform as RectTransform;
            root = Child(canvas, "PGST.Drunkenness", 0, 0, 284, 210);
            root.anchorMin = root.anchorMax = new Vector2(1f, .56f);
            root.SetAsFirstSibling();
            if (FontLoader.Instance != null)
                font = FontLoader.Instance.notoSerif_Bold ?? FontLoader.Instance.notoSerif;
            var bg = root.gameObject.AddComponent<RawImage>();
            bg.raycastTarget = false;
            bg.texture = plate = Backing();
            var line = Child(root, "Rose", -21, 0, 3.2f, 136).gameObject.AddComponent<Image>();
            line.raycastTarget = false;
            line.color = new Color32(193,114,141,205);
            femme = new Column(this, "梵", -68, -2);
            you = new Column(this, "你", 26, 2);
            progress = Label("", -20,-82,15,212,.97f);
            progress.color = Mint;
            Fit();
        }

        // Soft falloff on both edges, a shallow perspective slope and two tapered hairlines.
        private static Texture2D Backing()
        {
            const int w = 568, h = 420;
            var pixels = new Color32[w*h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = i * .5f, y = j * .5f - 105f;
                float edge = 93f + .050f * x - Mathf.Abs(y);
                float opacity = Mathf.Clamp01(edge) * Mathf.Clamp01((284f - x) / 85f);
                byte tone = (byte)(18f * Mathf.Clamp01(1f - x / 100f));
                var pixel = new Color32((byte)(6 + tone), 2, (byte)(7 + tone / 3), (byte)(235 * opacity));
                float sx = Mathf.Abs(x - (x < 121f ? 74f : 168f));
                float sy = y + (x < 121f ? 23f : 19f);
                if (sx < 31 && (Mathf.Abs(sy) < .68f || (sy < 0 && sx - sy < 4.5f)))
                {
                    byte c = (byte)(55 + 135 * (1f - sx / 31f));
                    pixel = new Color32(c, c, c, 255);
                }
                pixels[j*w+i] = pixel;
            }
            var tex = new Texture2D(w,h,TextureFormat.RGBA32,false)
                { name = "PGST.Ink", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            return tex;
        }

        private TextMeshProUGUI Label(string caption, float x, float y, float pt, float width, float squeeze)
        {
            var tr = Child(root, caption, x, y, width, pt * 1.65f);
            var text = tr.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.raycastTarget = false;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = pt;
            text.color = Color.white;
            text.text = caption;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            tr.localScale = new Vector3(squeeze,1,1);
            return text;
        }

        private sealed class Column
        {
            private readonly TextMeshProUGUI number, diff, heading;
            private readonly string headingKey;
            private readonly float x, y;
            private readonly TextMeshProUGUI limit;
            private int max;
            private readonly Jump jump = new Jump();
            private int shown;

            internal Column(DuelReadout hud, string name, float x, float y)
            {
                this.x = x;
                this.y = y;
                headingKey = name;
                heading = hud.Label(Loc.T(name),x,y+55,15,88,1f);
                heading.enableAutoSizing = true;
                heading.fontSizeMin = 10;
                heading.fontSizeMax = 15;
                if (FontLoader.Instance != null && FontLoader.Instance.simplifiedChineseFont != null)
                    heading.font = FontLoader.Instance.simplifiedChineseFont;
                heading.rectTransform.localRotation = Quaternion.Euler(0,0,2.4f);
                number = hud.Label("0",x,y+14,63,145,.76f);
                limit = hud.Label("",x,y-46,34,116,.80f);
                diff = hud.Label("",x,y+80,26,118,.92f);
                var shadow = diff.gameObject.AddComponent<Shadow>();
                shadow.effectColor = Color.black;
                shadow.effectDistance = new Vector2(1,-2);
            }

            internal void Change(int value, int cap, float delay)
            {
                heading.text = Loc.T(headingKey).ToUpperInvariant();
                if (max != cap)
                {
                    max = cap;
                    limit.text = cap.ToString();
                    number.color = shown >= cap ? Rose : Color.white;
                }
                if (jump.Target == value) return;
                jump.Set(value, delay);
                diff.text = (jump.Delta > 0 ? "+" : "") + jump.Delta;
                diff.color = Color.clear;
            }

            internal void Tick(float dt)
            {
                if (!jump.Active) return;
                jump.Step(dt);
                if (shown != jump.Value)
                {
                    shown = jump.Value;
                    number.text = shown.ToString();
                }
                bool up = jump.Delta > 0;
                Color ink = up ? Rose : Mint;
                int dir = up ? 1 : -1;
                float pop = jump.Pulse;
                number.color = Color.Lerp(shown >= max ? Rose : Color.white, ink, pop);
                number.rectTransform.anchoredPosition = new Vector2(x, y + 14 + dir * pop * 7f);
                number.rectTransform.localScale = new Vector3(shown>=100 ? .60f : .76f, 1, 1) * (1 + pop * .17f);
                ink.a = jump.Opacity;
                diff.color = ink;
                float f = jump.Travel;
                diff.rectTransform.anchoredPosition = up
                    ? new Vector2(x, y + 76f + 32f * f * (2f - f))
                    : new Vector2(x-54f, y + 9f - 54f * f * (2f - f));
                diff.rectTransform.localScale = Vector3.one * (.92f + .27f * pop);
            }
        }

        private void Fit()
        {
            Vector2 size = canvas.rect.size;
            if (size == lastSize) return;
            lastSize = size;
            float k = Mathf.Min(size.y / 720f, size.x / 1040f);
            root.localScale = Vector3.one * k;
            root.anchoredPosition = new Vector2(-Mathf.Max(144f * k, .186f * size.x), 0);
        }

        public void Present(Duel duel)
        {
            femme.Change(duel.Guest, duel.GuestLimit, .035f);
            you.Change(duel.Player, duel.PlayerLimit, .135f);
            progress.text = duel.ProgressText;
            progress.color = duel.LevelUp ? Rose : Mint;
        }

        public void Tick(bool paused, float dt)
        {
            if (root == null) return;
            if (root.gameObject.activeSelf == paused) root.gameObject.SetActive(!paused);
            if (paused) return;
            Fit();
            femme.Tick(dt);
            you.Tick(dt);
        }

        public void Dispose()
        {
            if (root != null) { root.gameObject.SetActive(false); Object.Destroy(root.gameObject); }
            if (plate != null) Object.Destroy(plate);
        }
    }
}
