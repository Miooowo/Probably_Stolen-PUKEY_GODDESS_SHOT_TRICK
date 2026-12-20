using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SaturdayTrick.Afterglow;
using static SaturdayTrick.DuelReadout;
using static SaturdayTrick.HellBarLayout;

namespace SaturdayTrick
{
    [DefaultExecutionOrder(-950)]
    public sealed partial class HellBarView : MonoBehaviour
    {
        RectTransform panel, stage;
        BarCanvas board;
        RectTransform viewport, exit;
        CounterInputFilter filter;
        TextMeshProUGUI back;
        Language? language;
        float approach;
        float atCounter;
        internal GameObject Panel => panel.gameObject;

        internal static HellBarView Create(Sprite room, Sprite femme)
        {
            var root = new GameObject("PGST.HellBar", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var view = root.AddComponent<HellBarView>();
            try { view.Build(room, femme); return view; }
            catch { view.Close(); throw; }
        }

        static Image Face(RectTransform r, Color color, bool hit = false)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = hit;
            return img;
        }

        void Build(Sprite room, Sprite femme)
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            panel = Child(transform, "Hell Bar", 0, 0, 0, 0);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            Panel.SetActive(false);
            Face(panel, Color.black, true);
            Shield(panel);
            viewport = Child(panel, "Viewport", 0, 0, Width, Height);
            viewport.gameObject.AddComponent<RectMask2D>();
            stage = Child(viewport, "Stage", 0, 0, Width, Height);
            var bg = Face(stage, Color.white, true);
            bg.sprite = room;
            Click(bg, () => HellBar.Act(BarAction.Back)).transition = Selectable.Transition.None;
            var figure = Face(Child(stage, "Femme", ActorX, ActorY, ActorW, ActorH), Color.white, true);
            figure.sprite = femme;
            Click(figure, () => HellBar.Act(BarAction.Talk));
            BuildTalk(viewport);
            BuildReturn(viewport);
            var windows = RenderHandler.current != null ? RenderHandler.current.windowRootObject : null;
            if (windows != null)
            {
                filter = windows.AddComponent<CounterInputFilter>();
                filter.shopOnly = true;
                filter.modal = panel;
            }
        }

        void BuildReturn(RectTransform viewport)
        {
            var r = Child(viewport, "Return", BackX, BackY, BackW, BackH);
            exit = r;
            Click(Face(r, new Color32(24, 6, 19, 222), true), HellBar.Return);
            var gold = new Color32(242, 195, 154, 255);
            foreach (int side in new[] { -1, 1 })
            {
                Face(Child(r, "Rule", 0, side * 37, 234, 2), gold);
                var line = Child(r, "Chevron", -83, side * 7, 22, 4);
                line.localRotation = Quaternion.Euler(0, 0, side * 45);
                Face(line, gold);
            }
            var gem = Child(r, "Gem", 117, 0, 12, 12);
            gem.localRotation = Quaternion.Euler(0, 0, 45);
            Face(gem, gold);
            back = Label(r, "Title", 14, 1, 168, 60, 33, new Color32(255, 242, 229, 255));
            back.fontStyle = FontStyles.Bold;
            back.enableWordWrapping = false;
        }

        void Update()
        {
            bool show = HellBar.Ready();
            if (!enabled) return;
            if (Panel.activeSelf != show) Panel.SetActive(show);
            if (!show) return;
            var visit = HellBar.Visit;
            if (visit.Table != null)
            {
                if (board == null)
                {
                    dialogue.gameObject.SetActive(false);
                    exit.gameObject.SetActive(false);
                    stage.gameObject.SetActive(false);
                    board = new BarCanvas(viewport,visit.Table);
                }
                board.Render();
                return;
            }
            float dt = Mathf.Min(.08f, Time.unscaledDeltaTime);
            approach = Mathf.MoveTowards(approach, visit.Page == BarPage.Entrance ? 0 : 1, dt / .42f);
            var pose = HellBarLayout.Camera(approach);
            stage.localScale = new Vector3(pose.zoom, pose.zoom, 1);
            stage.anchoredPosition = new Vector2(pose.x, pose.y);
            if (visit.Page == BarPage.Approaching && approach == 1)
            {
                atCounter += dt;
                if (atCounter >= .24f) HellBar.Act(BarAction.Arrive);
            }
            else atCounter = 0;
            RefreshDialogue(visit, dt);
        }

        internal void Close()
        {
            enabled = false;
            gameObject.SetActive(false);
            Release();
            Destroy(gameObject);
        }

        void Release()
        {
            if (filter == null) return;
            filter.suppressUntil = Time.frameCount;
            filter.modal = null;
            Destroy(filter);
            filter = null;
        }

        void OnDestroy() => Release();
    }
}
