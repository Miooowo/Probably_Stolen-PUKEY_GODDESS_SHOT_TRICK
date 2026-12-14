using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SaturdayTrick
{
    public sealed class ModEntry : IMod
    {
        public const string Id = "PUKEY_GODDESS_SHOT_TRICK";
        internal const string Ending = Id + ".perdition";
        internal const string Ice = Id + ".ice";
        internal const string GuestId = "pgst_femme_soule";
        internal const string PortraitKey = GuestId + "_portrait";
        internal const string Name = "梵·醺儿";
        internal const string Japanese = "ファム・スール";
        internal const string Line = "“这样就能永远在一起了吧？”";
        const string LastVisit = "visit.day";
        const string GuestStep = "duel.guestStep";
        private readonly FemmeVoice voice = new FemmeVoice(new System.Random());
        private readonly FemmeVoice demoVoice = new FemmeVoice(new System.Random());
        private readonly System.Random random = new System.Random();
        private ConfigEntry<int> fee, bonus;
        private static ConfigEntry<bool> pixelDefeat, chains;
        internal static bool Chains => chains?.Value ?? false;
        internal const string TutorialKey = "duel.intro130";
        internal static readonly Sprite[] Bottles = new Sprite[13];
        private Sprite portrait, clientSprite, reactions, perdition;
        private GameObject endingPicture;
        private TableController open;
        private bool enabled;
        private ModLog log;

        private static string XPFile(Progression rules) => "xp-" + rules.Mode + ".txt";
        private static string XPKey(Progression rules) => "duel.xp." + rules.Mode;

        private static int ReadXP(Progression rules)
        {
            int xp = ModHelper.GetModDataInt(Id, XPKey(rules), 0);
            try
            {
                if (int.TryParse(ModHelper.ReadModDataFileText(Id, XPFile(rules)), out int saved) &&
                    saved >= 0 && saved <= rules.MaxXP) xp = Math.Max(xp, saved);
            }
            catch (Exception ex) { Debug.LogWarning("[SaturdayTrick] 读取经验记录失败，沿用本局数据。" + ex.Message); }
            return xp;
        }

        internal static bool Settle(Duel duel)
        {
            if (duel.Phase == Stage.Win)
            {
                SoulStore.Award(duel,new System.Random(),StoreStation.GetDayCounter());
                ModHelper.SetModDataInt(Id, GuestStep, duel.NextStep);
            }
            ModHelper.SetModDataInt(Id, XPKey(duel.Rules), duel.XP);
            try
            {
                ModHelper.WriteModDataFileText(Id, XPFile(duel.Rules), duel.XP.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaturdayTrick] 经验仅记入本局，跨局保存失败。" + ex.Message);
                return false;
            }
        }

        public void Init(ModManifest manifest)
        {
            log = new ModLog(manifest);
            var cfg = ModHelper.GetConfig(Id);
            fee = cfg.Define("change", 20, "信用点", () => "再次换酒的费用", 1, 1000,
                () => "每次来访第一次免费，之后每次支付这个金额。");
            bonus = cfg.Define("bonus", 120, "信用点", () => "每次把梵·醺儿喝吐的奖金", 1, 5000);
            pixelDefeat = cfg.Define("pixelDefeat", true, "立绘", () => "使用像素醉酒立绘",
                () => "关闭后柜台使用 1.4.0 的线稿版。后屋 CG 不受影响。");
            chains = cfg.Define("nightChains", false, "共度一夜", () => "使用锁链分支",
                () => "下次进入后屋时，牵手后显示锁链画面，替换默认的拥抱镜头。剧情奖励不变。");
        }

        internal static Sprite DefeatPortrait()
        {
            var ui = CustomUIManager.Instance;
            if (ui == null) return null;
            bool pixel = pixelDefeat?.Value ?? true;
            Sprite Find(bool usePixels) => ui.GetModSprite(Id, usePixels ? "pgst_defeat_pixel" : "pgst_defeat", true);
            var art = Find(pixel);
            if (art == null)
            {
                pixel = !pixel;
                art = Find(pixel);
            }
            if (art != null) art.texture.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
            return art;
        }

        public void OnEnable()
        {
            if (enabled) return;
            enabled = true;
            NightRoom.Register();
            ModHelper.AddEnding(Id, Ice, () => "极寒冰狱  ·  BAD END", () => "门把手冻在了掌心。门外，连星光都凝住了。");
            ModHelper.AddEnding(Id, Ending, () => "永劫沉沦  ·  BAD END", () => Line);
            ModHook.OnGenerateCustomerEarly += Queue;
            ModHook.OnModAssetsLoaded += Assets;
            ModHook.OnGameOver += CleanupEnding;
            ModHook.OnGameLoadedInit += ResetScene;
            ModHook.OnGameLoadedLate += Afterglow.Ensure;
            ModHook.OnShutterOpenedLate += Afterglow.Ensure;
            ModHook.OnShutterClosedEarly += Cleanup;
            Afterglow.Ensure();
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_SPAWN, "梵·醺儿  /  柜台预演（无收支、无结局）", Rehearse);
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_SPAWN, "梵·醺儿  /  Overkill（今夜去后屋）", NightRoom.Preview);
            log.Log("已注册周六来客和「永劫沉沦」。");
        }

        public void OnDisable()
        {
            if (!enabled) return;
            enabled = false;
            ModHook.OnGenerateCustomerEarly -= Queue;
            ModHook.OnModAssetsLoaded -= Assets;
            ModHook.OnGameOver -= CleanupEnding;
            ModHook.OnGameLoadedInit -= ResetScene;
            ModHook.OnGameLoadedLate -= Afterglow.Ensure;
            ModHook.OnShutterOpenedLate -= Afterglow.Ensure;
            NightRoom.Remove();
            ModHook.OnShutterClosedEarly -= Cleanup;
            ModHelper.RemoveDebugFunctions(Id);
            ModHelper.RemoveEndings(Id);
            ResetScene();
            if (PlayerStore.HasInstance)
            {
                var store = PlayerStore.Instance;
                store.storeClientManager?.clientStack?.RemoveAll(c => c?.identifier == GuestId);
                if (store.currentClientInstance?.GetClientBlueprint()?.identifier == GuestId)
                    store.currentClientInstance.GetClientBlueprint().dismissable = true;
            }
            if (SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null &&
                SpriteDict.Instance.spriteDictionary.TryGetValue(PortraitKey, out var item) && item == clientSprite)
                SpriteDict.Instance.spriteDictionary.Remove(PortraitKey);
            if (clientSprite != null) Object.Destroy(clientSprite);
            portrait = null;
            reactions = null;
            perdition = null;
            clientSprite = null;
            Array.Clear(Bottles,0,Bottles.Length);
        }

        private void Assets(LoadedMod mod)
        {
            if (mod?.Manifest?.ID != Id) return;
            mod.Sprites.TryGetValue("femme", out portrait);
            mod.Sprites.TryGetValue("pgst_reactions", out reactions);
            mod.Sprites.TryGetValue("pgst_perdition", out perdition);
            for(int i=1;i<Bottles.Length;i++)
                mod.Sprites.TryGetValue(Bottle.Get(i*10).Key, out Bottles[i]);
        }

        private string PreparePortrait()
        {
            try
            {
                if (portrait == null && CustomUIManager.Instance != null)
                    portrait = CustomUIManager.Instance.GetModSprite(Id, "femme", true);
                if (reactions == null && CustomUIManager.Instance != null)
                    reactions = CustomUIManager.Instance.GetModSprite(Id, "pgst_reactions", true);
                if (portrait == null || SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null)
                    return "femaleUpper1";
                if (clientSprite == null)
                {
                    var r = portrait.rect;
                    float ppu = Mathf.Max(r.width / 1.80f, r.height / 1.76f);
                    clientSprite = Sprite.Create(portrait.texture, r, new Vector2(.5f, .66f), ppu,
                        0, SpriteMeshType.FullRect);
                    clientSprite.name = PortraitKey;
                }
                SpriteDict.Instance.spriteDictionary[PortraitKey] = clientSprite;
                return PortraitKey;
            }
            catch (Exception ex)
            {
                log.Warning("柜台立绘加载失败 " + ex.Message);
                return "femaleUpper1";
            }
        }

        private void Queue(StoreClientManager manager)
        {
            if (!enabled || manager?.clientStack == null || !PlayerStore.HasInstance) return;
            int day = StoreStation.GetDayCounter();
            if (!Duel.Due(day, ModHelper.GetModDataInt(Id, LastVisit, -1),
                manager.clientStack.Exists(c => c?.identifier == GuestId))) return;
            var client = CreateCustomer(day, false);
            manager.AddClient(client);
            if (manager.clientStack.Contains(client)) log.Log($"第 {day} 天，梵·醺儿已排队。");
        }

        private void Rehearse()
        {
            if (!enabled || !PlayerStore.HasInstance || ModHelper.IsGameOver()) return;
            var store = PlayerStore.Instance;
            var manager = store.storeClientManager;
            if (store.storeState != PlayerStore.StoreState.OPEN || manager?.clientStack == null ||
                store.currentClientInstance?.GetClientBlueprint()?.identifier == GuestId ||
                manager.clientStack.Exists(c => c?.identifier == GuestId))
            {
                log.Warning("请在营业且她不在场、没有排队时预演。");
                return;
            }
            manager.AddNextClient(CreateCustomer(StoreStation.GetDayCounter(), true));
            store.TryCallNextClient();
        }

        private StoreClient CreateCustomer(int day, bool rehearsal)
        {
            var locale = ModHelper.GetCurrentLocale();
            bool jp = locale != null && locale.Identifier.Code.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
            var client = new StoreClient {
                identifier = GuestId, displayName = jp ? Japanese : Name, spriteName = PreparePortrait(),
                clientIntent = StoreClient.ClientIntent.DIALOGUE, clientFaction = StoreClient.FACTION_TOURIST,
                dismissable = true, nonShootable = true, arrestable = false,
                isBargainAvailable = false, CanReturn = false, CanReturnAsBuyer = false
            };
            ModHelper.SetClientSource(client, Id);
            var store = PlayerStore.Instance;
            void Arrive()
            {
                if (!enabled || open != null || StoreStation.GetDayCounter() != day) return;
                bool returning = ModHelper.GetModDataInt(Id, LastVisit, -1) > 0;
                if (!rehearsal) ModHelper.SetModDataInt(Id, LastVisit, day);
                try
                {
                    var rules = new Progression(Difficulty.Current?.id);
                    var duel = new Duel(random, Math.Max(1, fee.Value), Math.Max(1, bonus.Value),
                        rules, ReadXP(rules),
                        SoulStore.Wins, SoulStore.Load());
                    Afterglow.Stop();
                    open = new GameObject("PGST.Saturday").AddComponent<TableController>();
                    open.Begin(store, client, duel, reactions, rehearsal, rehearsal ? demoVoice : voice, returning);
                }
                catch (Exception error)
                {
                    log.Error(error);
                    Cleanup();
                    client.dismissable = true;
                }
            }
            // The game reads mainDialogue just after OnArrival. Keep a safe exit if setup fails.
            client.mainDialogue = new Dialogue().SetText(client.displayName, FemmeLines.NoOpener);
            client.OnArrival = Arrive;
            client.OnDismiss = () => { if (open != null && open.Client == client) Cleanup(); };
            return client;
        }

        private void ResetScene()
        {
            NightRoom.Reset();
            Cleanup();
            if (endingPicture != null)
            {
                endingPicture.SetActive(false);
                Object.Destroy(endingPicture);
                endingPicture = null;
            }
        }

        private void CleanupEnding(string id)
        {
            ResetScene();
            if (id != Ending || !enabled) return;
            try
            {
                if (perdition == null && CustomUIManager.Instance != null)
                    perdition = CustomUIManager.Instance.GetModSprite(Id, "pgst_perdition", true);
                if (perdition != null) endingPicture = CounterView.ShowEnding(perdition);
                else log.Warning("未找到 pgst_perdition.png，保留原生结算画面。");
            }
            catch (Exception ex) { log.Warning("结局插画加载失败 " + ex.Message); }
        }
        private void Cleanup()
        {
            Afterglow.Stop();
            if (open != null) open.Close();
            open = null;
        }
    }
}
