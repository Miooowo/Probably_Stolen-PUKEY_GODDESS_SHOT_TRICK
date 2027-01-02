using UnityEngine;

namespace SaturdayTrick
{
    internal static class HellBar
    {
        internal const string Id = ModEntry.Id + ".hell_bar";
        const string Scene = "pgst_bar", Actor = "pgst_bar_femme", MapCard = "pgst_bar_card";
        static DelegateAfterhourLocation location;
        static Sprite scene, actor, card;
        internal static Sprite Smiling => actor;
        internal static Sprite Focus, Portrait, Pink, Ash, Strip;
        internal static Sprite DuelStage, Sheet;
        static int playedFrame;
        static bool leaving;
        static System.Func<Duel> createDuel;
        internal static BarVisit Visit { get; private set; }
        static HellBarView view;
        static int day;

        static System.Action refreshDebug;
        internal static bool DebugOpen => CustomUIManager.Instance != null && CustomUIManager.Instance.IsOpen("debug_panel");

        internal static void RegisterDebugCards()
        {
            var visit=Visit;
            if (visit==null) return;
            foreach (Card card in System.Enum.GetValues(typeof(Card)))
            {
                if (card==Card.None) continue;
                ModHelper.AddDebugFunction(ModEntry.Id,ModHelper.DEBUG_CATEGORY_SPAWN,
                    Loc.F("酒诡 / {0}",Tricks.Name(card)),()=>{
                        if (Visit!=visit || leaving || !PlayerStore.HasInstance || ModHelper.IsGameOver() ||
                            MapUIManager.Instance==null || MapUIManager.Instance.Current!=location ||
                            MapUIManager.Instance.IsInTransit || StoreStation.GetDayCounter()!=day) return;
                        var d=visit.Match;
                        bool added=visit.GiveCard(card);
                        if (StoreUIManager.Instance!=null)
                            StoreUIManager.Instance.Notify(added
                                ? Loc.F("获得 {0}   手牌 {1}/{2}",Tricks.Name(card),d.Hand.Count,d.HandLimit)
                                : Loc.T("请在选酒或选杯时取牌。"));
                    });
            }
        }

        internal static void Register(System.Func<Duel> factory, System.Action onVisitChanged)
        {
            if (location != null) return;
            createDuel = factory;
            refreshDebug = onVisitChanged;
            location = ModHelper.AddAfterhourLocation(ModEntry.Id, Id, () => Loc.T("地狱酒吧"),
                onArrive: Enter, onLeave: Leave,
                buildPanel: ui => ui.AddLabel(Loc.T("酒吧场景无法载入，请先返回当铺。")),
                imageKey: ModEntry.Id + ":" + MapCard, backgroundKey: ModEntry.Id + ":" + Scene,
                isDiscovered: () => true, isAvailable: Available);
            if (location == null) return;
            location.usesAfterhourBag = false;
            location.panelTitle = () => Loc.T("地狱酒吧");
        }

        internal static void Load(LoadedMod mod)
        {
            mod.Sprites.TryGetValue(Scene, out scene);
            mod.Sprites.TryGetValue(Actor, out actor);
            mod.Sprites.TryGetValue(MapCard, out card);
            mod.Sprites.TryGetValue("pgst_bar_focus", out Focus);
            mod.Sprites.TryGetValue("pgst_bar_talk", out Portrait);
            mod.Sprites.TryGetValue("pgst_bar_pink", out Pink);
            mod.Sprites.TryGetValue("pgst_bar_ash", out Ash);
            mod.Sprites.TryGetValue("pgst_bar_strip", out Strip);
            mod.Sprites.TryGetValue("pgst_duel_stage", out DuelStage);
            mod.Sprites.TryGetValue("pgst_duel_ui", out Sheet);
            foreach (var sprite in new[] { scene, actor, card, Focus, Portrait, Pink, Ash, Strip, DuelStage, Sheet })
                if (sprite != null) sprite.texture.filterMode = FilterMode.Bilinear;
        }

        static bool Available()
        {
            if (!PlayerStore.HasInstance || ModHelper.IsGameOver() || view != null || NightRoom.Active ||
                scene == null || actor == null || card == null || Focus == null ||
                Portrait == null || Pink == null || Ash == null || Strip == null ||
                DuelStage == null || Sheet == null) return false;
            int today = StoreStation.GetDayCounter();
            // Transit owns fares, free walks and remaining trips. Limit just this venue.
            return today > 0 && SoulStore.Read("barVisitDay",-1) != today;
        }

        // MapUIManager.OnGoingOutside has already consumed the outing before Arrive.
        // Do not call Available here or touch the separate Saturday/room visit keys.
        static void Enter()
        {
            if (view != null || location == null) return;
            day = StoreStation.GetDayCounter();
            try
            {
                Visit = new BarVisit(createDuel());
                playedFrame = -1;
                leaving = false;
                view = HellBarView.Create(scene, actor);
                location.panelObject = view.Panel;
                refreshDebug?.Invoke();
                SoulStore.Write("barVisitDay",day);
            }
            catch (System.Exception e)
            {
                Leave(); // Falls back to the game's panel with a native return action.
                Debug.LogWarning("[SaturdayTrick] Hell Bar: " + e);
            }
        }

        internal static bool Ready()
        {
            var map = MapUIManager.Instance;
            if (view == null || map == null || map.Current != location || !PlayerStore.HasInstance ||
                ModHelper.IsGameOver() || StoreStation.GetDayCounter() != day)
            {
                Leave();
                return false;
            }
            if (leaving || DebugOpen || NightRoom.Active || map.IsInTransit || SoulInput.YieldToMenu()) return false;
            var black = StoreUIManager.Instance.blackscreen;
            return black == null || !black.gameObject.activeSelf;
        }

        internal static void Return()
        {
            if (Ready() && (Visit.Table == null || Visit.Table.FreeToLeave)) ModHelper.ReturnFromAfterhour();
        }

        internal static bool Play(BarMove move, int slot = -1)
        {
            if (!Ready() || Visit.Table == null || playedFrame == Time.frameCount ||
                Visit.LastFrame == Time.frameCount) return false;
            var table = Visit.Table;
            var d = table.Match;
            if (!table.Cards && !table.Help && !table.Guide && table.Target < 0 && !d.CoinPending)
            {
                if (move == BarMove.Follow && d.BackRoom)
                {
                    if (!NightRoom.FollowFromBar(location)) return false;
                    playedFrame = Time.frameCount;
                    leaving = true;
                    view.Panel.SetActive(false);
                    return true;
                }
                if (move == BarMove.Return && (table.FreeToLeave || d.Loss==LossState.SafeReturn || (d.Phase == Stage.Win && !table.MoreLines)))
                {
                    playedFrame = Time.frameCount;
                    ModHelper.ReturnFromAfterhour();
                    return true;
                }
                if (d.Phase == Stage.Perdition)
                {
                    if (move==BarMove.Escape && d.CanExitRestroom)
                    {
                        playedFrame=Time.frameCount;
                        leaving=true;
                        ModHelper.ReturnFromAfterhour();
                        return true;
                    }
                    if ((move==BarMove.Stay && (d.Loss==LossState.NoCandle || d.Loss==LossState.Frozen)) ||
                        (move==BarMove.Ice && d.Loss==LossState.Frozen))
                    {
                        playedFrame=Time.frameCount;
                        return ModHelper.TriggerEnding(ModEntry.Id,move==BarMove.Ice ? ModEntry.Ice : ModEntry.Ending);
                    }
                    bool changed=move==BarMove.InspectMirror ? d.VisitMirror(true) :
                        move==BarMove.LeaveMirror ? d.VisitMirror(false) :
                        move==BarMove.Bargain && SoulStore.Bargain(d);
                    if (!changed) return false;
                    playedFrame=Time.frameCount;
                    table.RefreshLoss();
                    return true;
                }
            }
            if (!table.Choose(move,slot,PlayerStore.Instance.playerCash,out int delta)) return false;
            playedFrame = Time.frameCount;
            if (delta != 0) ModHelper.AddCredit(delta,playSound:false);
            if (move == BarMove.Pour && d.Round == 1 && d.Rematches==0) SoulStore.Commit();
            if (move == BarMove.Pour || move == BarMove.Swap) TableController.Cue("bottles");
            if (move == BarMove.Pick && d.Phase != Stage.Cups)
            {
                ModEntry.RecordDrink(d);
                if (d.Finished)
                    table.Saved = ModEntry.Settle(d,bar:true);
                TableController.Cue(d.Phase == Stage.Win ? "soul" :
                    d.Phase == Stage.Perdition ? "lastglass" : "toast");
            }
            return true;
        }

        internal static bool Act(BarAction action)
        {
            if (!Ready() || !Visit.Apply(action, Time.frameCount)) return false;
            if (action == BarAction.Sip) { ModEntry.RecordDrink(Visit.Match); TableController.Cue("toast"); }
            if (action == BarAction.Challenge) TableController.Cue("bottles");
            return true;
        }

        internal static void Leave()
        {
            NightRoom.LeaveBar(location);
            if (location != null) location.panelObject = null;
            if (view != null) view.Close();
            view = null;
            if (Visit==null) return;
            Visit = null;
            refreshDebug?.Invoke();
        }

        // NightRoom.Remove unregisters all locations owned by this mod.
        internal static void Remove()
        {
            Leave();
            location = null;
            scene = actor = card = null;
            Focus = Portrait = Pink = Ash = Strip = null;
            DuelStage = Sheet = null;
            createDuel = null;
            refreshDebug = null;
        }
    }
}
