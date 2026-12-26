using System;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SaturdayTrick
{
    public sealed class ModEntry : IMod
    {
        public const string Id = "PUKEY_GODDESS_SHOT_TRICK";
        internal const string Ending = Id + ".perdition";
        internal const string Intoxicated = Id + ".intoxicated";
        internal const string Ice = Id + ".ice";
        internal const string GuestId = "pgst_femme_soule";
        internal const string PortraitKey = GuestId + "_portrait";
        internal static string Name => Loc.T("梵·醺儿");
        internal const string Japanese = "ファム・スール";
        internal static string Line => Loc.T("“这样就能永远在一起了吧？”");
        const string LastVisit = "visit.day";
        const string GuestStep = "duel.guestStep";
        private readonly FemmeVoice voice = new FemmeVoice(new System.Random());
        private readonly FemmeVoice demoVoice = new FemmeVoice(new System.Random());
        private readonly System.Random random = new System.Random();
        private ConfigEntry<int> fee;
        private ConfigEntry<bool> casual;
        private ConfigEntry<string> language;
        private ModManifest manifest;
        private static ConfigEntry<bool> pixelDefeat, chains;
        internal static bool Chains => chains?.Value ?? false;
        internal const string TutorialKey = "duel.intro130";
        internal static readonly Sprite[] Bottles = new Sprite[13];
        private Sprite portrait, clientSprite, reactions, perdition, intoxicated;
        private GameObject endingPicture;
        private TableController open;
        private bool enabled;
        private string gameLocaleCode;
        private int localeGeneration;
        private ModLog log;
        private readonly WebpTextures webpTextures = new WebpTextures();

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
            catch (Exception ex) { Debug.LogWarning(Loc.T("[SaturdayTrick] 读取经验记录失败，沿用本局数据。") + ex.Message); }
            return xp;
        }

        internal static bool Settle(Duel duel, bool bar = false)
        {
            if (duel.Practice || !duel.Finished) return false;
            if (duel.Phase == Stage.Win)
            {
                if (!SoulStore.Award(duel,new System.Random(),StoreStation.GetDayCounter(),bar)) return false;
                ModHelper.SetModDataInt(Id, GuestStep, duel.NextStep);
                DemonsShot.OnVictory();
            }
            else if(duel.Phase==Stage.Perdition) SoulStore.ResolveLoss(duel);
            else SoulStore.Write("candlesSpent",duel.CandlesSpent);
            if(duel.Addicted) ModHelper.SetModDataInt(Id, XPKey(duel.Rules)+".fraction",duel.XPFraction);
            ModHelper.SetModDataInt(Id, XPKey(duel.Rules), duel.XP);
            try
            {
                ModHelper.WriteModDataFileText(Id, XPFile(duel.Rules), duel.XP.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning(Loc.T("[SaturdayTrick] 经验仅记入本局，跨局保存失败。") + ex.Message);
                return false;
            }
        }

        public void Init(ModManifest manifest)
        {
            this.manifest = manifest;
            log = new ModLog(manifest);
            var cfg = ModHelper.GetConfig(Id);
            language = cfg.Define("language", Loc.Auto, "PGST", () => Loc.T("语言"),
                new[] { Loc.Auto, Loc.Simplified, Loc.Traditional, Loc.English },
                () => Loc.T("自动跟随游戏语言。手动选择后固定使用该语言，选择 Auto 恢复跟随。"));
            ApplyLanguage(gameLocaleCode);
            fee = cfg.Define("change", 20, "PGST", () => Loc.T("再次换酒的费用"), 1, 1000,
                () => Loc.T("每轮首次换酒免费，额外免费次数用完后按此收费。"));
            casual = cfg.Define("casual", false, "PGST", () => Loc.T("休闲模式"),
                () => Loc.T("没有蜡烛时，单独醉倒可安全返回当铺。三阶诅咒和剧情结局不受影响。"));
            pixelDefeat = cfg.Define("pixelDefeat", true, "PGST", () => Loc.T("使用像素醉酒立绘"),
                () => Loc.T("关闭后柜台使用 1.4.0 的线稿版。后屋 CG 不受影响。"));
            chains = cfg.Define("nightChains", false, "PGST", () => Loc.T("使用锁链分支"),
                () => Loc.T("下次进入后屋时，牵手后显示锁链画面，替换默认的拥抱镜头。剧情奖励不变。"));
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
            language.OnChanged += OnPreferenceChanged;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            NightRoom.Register();
            HellBar.Register(CreateDuel, RefreshDebugActions);
            DemonsShot.Enable();
            ModHelper.AddEnding(Id, Ice, () => Loc.T("极寒冰狱  ·  BAD END"), () => Loc.T("门把手冻在了掌心。门外，连星光都凝住了。"));
            ModHelper.AddEnding(Id, Ending, () => Loc.T("永劫沉沦  ·  BAD END"), () => Line);
            ModHelper.AddEnding(Id, Intoxicated, () => Loc.T("为你沉醉  ·  BAD END"), () => Loc.T("“你对我太沉醉了吧？”"));
            ModHook.OnGenerateCustomerEarly += Queue;
            ModHook.OnModAssetsLoaded += Assets;
            ModHook.OnGameOver += CleanupEnding;
            ModHook.OnGameLoadedInit += ResetScene;
            ModHook.OnGameLoadedLate += Afterglow.Ensure;
            ModHook.OnGameLoadedLate += ReportText.AfterLoad;
            ModHook.OnWakingUpLate += ReportText.Refresh;
            ModHook.OnShutterOpenedLate += Afterglow.Ensure;
            ModHook.OnShutterClosedEarly += Cleanup;
            Afterglow.Ensure();
            RegisterDebugActions();
            ObserveInitialLocale();
            log.Log(Loc.T("已注册周六来客和「永劫沉沦」「极寒冰狱」「为你沉醉」三个结局。"));
        }

        private void OnPreferenceChanged(string _) => ApplyLanguage(gameLocaleCode);

        private void OnLocaleChanged(Locale locale)
        {
            if (!enabled || locale == null) return;
            ++localeGeneration;
            gameLocaleCode = locale.Identifier.Code;
            ApplyLanguage(gameLocaleCode);
        }

        private void ObserveInitialLocale()
        {
            // The game owns localization. Do not block or release Unity's shared operation.
            int generation = ++localeGeneration;
            void Observe(AsyncOperationHandle<Locale> result)
            {
                if (!enabled || generation != localeGeneration || !result.IsValid() ||
                    result.Status != AsyncOperationStatus.Succeeded) return;
                OnLocaleChanged(result.Result);
            }

            AsyncOperationHandle<Locale> operation;
            try { operation = LocalizationSettings.SelectedLocaleAsync; }
            catch (InvalidOperationException ex)
            {
                log.Warning("[Locale] Initial locale unavailable; waiting for game locale change. " + ex.Message);
                return;
            }
            if (!operation.IsValid()) return;
            if (operation.IsDone) Observe(operation);
            else operation.Completed += Observe;
        }

        private void ApplyLanguage(string code)
        {
            bool changed = Loc.Select(language.Value, code);
            manifest.Name = Loc.T("酒鬼女神的酒诡 · 周六来客");
            manifest.Description = Loc.T("来自地狱酒吧的酒魔梵·醺儿会在周六来访，为灵魂下注吧！\n玩家经验按难度跨局保留。");
            if (!enabled || !changed) return;
            if (open != null && open.Client != null)
                open.Client.displayName = Loc.JapaneseName ? Japanese : Name;
            // F9 stores the label itself, unlike the deferred ending and location captions.
            RefreshDebugActions();
            DemonsShot.RefreshLabels();
            ReportText.Refresh();
        }

        private void RefreshDebugActions()
        {
            if (!enabled) return;
            ModHelper.RemoveDebugFunctions(Id);
            RegisterDebugActions();
        }

        private void RegisterDebugActions()
        {
            DemonsShot.RegisterDebug();
            HellBar.RegisterDebugCards();
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_SPAWN, Loc.T("梵·醺儿  /  柜台预演（无收支、无结局）"), Rehearse);
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_SPAWN, Loc.T("梵·醺儿  /  Overkill（今夜去后屋）"), NightRoom.Preview);
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_SPECIAL, Loc.T("为你沉醉预览（立即结束本局）"), PreviewIntoxicated);
        }

        private static void PreviewIntoxicated()
        {
            if (!PlayerStore.HasInstance || ModHelper.IsGameOver()) return;
            if (!ModHelper.TriggerEnding(Id, Intoxicated) && StoreUIManager.Instance != null)
                StoreUIManager.Instance.Notify(Loc.T("无法进入「为你沉醉」，请在存档载入完成后重试。"));
        }

        public void OnDisable()
        {
            if (!enabled) return;
            enabled = false;
            ++localeGeneration;
            language.OnChanged -= OnPreferenceChanged;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            ModHook.OnGenerateCustomerEarly -= Queue;
            ModHook.OnModAssetsLoaded -= Assets;
            ModHook.OnGameOver -= CleanupEnding;
            ModHook.OnGameLoadedInit -= ResetScene;
            ModHook.OnGameLoadedLate -= Afterglow.Ensure;
            ModHook.OnGameLoadedLate -= ReportText.AfterLoad;
            ModHook.OnWakingUpLate -= ReportText.Refresh;
            ReportText.Cancel();
            ModHook.OnShutterOpenedLate -= Afterglow.Ensure;
            HellBar.Remove();
            NightRoom.Remove();
            DemonsShot.Disable();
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
            intoxicated = null;
            clientSprite = null;
            Array.Clear(Bottles,0,Bottles.Length);
            webpTextures.Release();
        }

        private void Assets(LoadedMod mod)
        {
            if (mod?.Manifest?.ID != Id) return;
            webpTextures.Load(mod, log);
            HellBar.Load(mod);
            DemonsShot.Assets(mod);
            mod.Sprites.TryGetValue("femme", out portrait);
            mod.Sprites.TryGetValue("pgst_reactions", out reactions);
            mod.Sprites.TryGetValue("pgst_perdition", out perdition);
            mod.Sprites.TryGetValue("pgst_intoxicated", out intoxicated);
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
                log.Warning(Loc.T("柜台立绘加载失败 ") + ex.Message);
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
            if (manager.clientStack.Contains(client)) log.Log(Loc.F("第 {0} 天，梵·醺儿已排队。", day));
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
                log.Warning(Loc.T("请在营业且她不在场、没有排队时预演。"));
                return;
            }
            manager.AddNextClient(CreateCustomer(StoreStation.GetDayCounter(), true));
            store.TryCallNextClient();
        }

        // Match the native drink effect without shortening stronger existing coverage.
        internal static void RecordDrink(Duel duel)
        {
            if(duel.Practice || !duel.Addicted || duel.AlcoholCover<=0 || !PlayerStore.HasInstance)return;
            var health=PlayerStore.Instance.healthData;
            if(health!=null && health.daysSinceAlcoholConsumption > -duel.AlcoholCover &&
                HealthData.IsAlcoholAddicted()) health.ConsumeAlcohol(duel.AlcoholCover);
        }

        private Duel CreateDuel()
        {
            var rules = new Progression(Difficulty.Current?.id);
            var duel = new Duel(random, Math.Max(1, fee.Value),
                rules, ReadXP(rules), SoulStore.Wins, SoulStore.Load());
            duel.Casual=casual.Value;
            if(PlayerStore.HasInstance && PlayerStore.Instance.startingPerks!=null && HealthData.IsAlcoholAddicted())
                duel.EnableAddiction(ModHelper.GetModDataInt(Id, XPKey(rules)+".fraction",0));
            SoulStore.RestoreCandles(duel);
            return duel;
        }

        private StoreClient CreateCustomer(int day, bool rehearsal)
        {
            ApplyLanguage(gameLocaleCode);
            var client = new StoreClient {
                identifier = GuestId, displayName = Loc.JapaneseName ? Japanese : Name, spriteName = PreparePortrait(),
                clientIntent = StoreClient.ClientIntent.DIALOGUE, clientFaction = StoreClient.FACTION_TOURIST,
                dismissable = true, nonShootable = true, arrestable = false,
                isBargainAvailable = false, CanReturn = false, CanReturnAsBuyer = false
            };
            ModHelper.SetClientSource(client, Id);
            var store = PlayerStore.Instance;
            void Arrive()
            {
                if (!enabled || open != null || StoreStation.GetDayCounter() != day) return;
                client.displayName = Loc.JapaneseName ? Japanese : Name;
                bool returning = ModHelper.GetModDataInt(Id, LastVisit, -1) > 0;
                if (!rehearsal) ModHelper.SetModDataInt(Id, LastVisit, day);
                try
                {
                    var duel = CreateDuel();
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
            client.mainDialogue = new Dialogue().SetText(client.displayName, Loc.T(FemmeLines.NoOpener));
            client.OnArrival = Arrive;
            client.OnDismiss = () => { if (open != null && open.Client == client) Cleanup(); };
            return client;
        }

        private void ResetScene()
        {
            DemonsShot.EndVisit();
            NightRoom.Reset();
            HellBar.Leave();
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
            if (!enabled || (id != Ending && id != Intoxicated)) return;
            try
            {
                string key = id == Intoxicated ? "pgst_intoxicated" : "pgst_perdition";
                var art = id == Intoxicated ? intoxicated : perdition;
                if (art == null && CustomUIManager.Instance != null)
                    art = CustomUIManager.Instance.GetModSprite(Id, key, true);
                if (art != null) endingPicture = CounterView.ShowEnding(art);
                else log.Warning(Loc.F("未找到 {0}.png，保留原生结算画面。", key));
            }
            catch (Exception ex) { log.Warning(Loc.T("结局插画加载失败 ") + ex.Message); }
        }
        private void Cleanup()
        {
            Afterglow.Stop();
            if (open != null) open.Close();
            open = null;
        }
    }
}
