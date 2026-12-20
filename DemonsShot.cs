using System;
using System.Collections;
using UnityEngine;

namespace SaturdayTrick
{
    internal static class DemonsShot
    {
        internal const string ItemId = "pgst_cassette_demons_shot";
        internal const string Asset = "pgst_demons_shot";
        // Keep 1.9's first-win claim separate from the new second-night reward.
        internal const string Gift = "cassette.demonsShot";
        internal const string CounterGift = "cassette.demonsShot.counter";
        private const int Pending = 1, Delivered = 2;
        private const string Dump = "dumping_ground";
        private static readonly System.Random Random = new System.Random();

        private sealed class Tape
        {
            internal readonly string Id, Sound, Label;
            internal readonly int Value;
            internal bool Ready;
            internal Tape(string suffix, int value, string label)
            {
                Id = ItemId + suffix;
                Sound = Asset + suffix;
                Label = label;
                Value = value;
            }
            internal string Track => ModHelper.GetSoundIdentifier(ModEntry.Id, Sound);
            internal GameItem Create()
            {
                var item = ItemDirectory.CreateEmptyItem(Id).SetSpriteAndShapeFromMod(ModEntry.Id, Asset);
                Configure(item);
                return item;
            }
            internal void Localize(GameItem item)
            {
                item.name = Loc.T(Label);
                item.flavorText = Loc.T("“打烊了还想听？喏，拿回家放吧。”");
            }
            private void Configure(GameItem item)
            {
                Localize(item);
                item.shortDescription = "Aiobahn +81 feat. DEMONDICE";
                item.unitValue = Value;
                item.SetGameItemType(this == Pristine ? "LUXURY_ITEM" : "ART");
                CassetteHelper.InitCassetteItem(item, Track);
                AudioHelper.InitCassette(item);
            }
        }

        private static readonly Tape Pristine = new Tape("", 150, "音乐磁带 - DEMON'S SHOT（完好）");
        private static readonly Tape Damaged = new Tape("l", 70, "音乐磁带 - DEMON'S SHOT（受损）");
        private static readonly Tape Corrupted = new Tape("d", 35, "音乐磁带 - DEMON'S SHOT（损坏）");
        private static readonly Tape[] Tapes = { Pristine, Damaged, Corrupted };
        private enum Destination { DebugBag, RewardBag, Front, Scavenge }

        // 1.0.1.5 lacks this event. Avoid linking either optional accessor at load time.
        // Watch and Leave still drain accepted searches on those builds.
        private static readonly System.Reflection.EventInfo Saving = typeof(ModHook).GetEvent("OnGameSaving");
        private static readonly Action BeforeSave = Flush;

        internal static void Enable()
        {
            ModHook.OnModItemDirectoryInit += Register;
            ModHook.OnShutterOpenedLate += OnOpen;
            ModHook.OnAfterhourArriveLate += Arrive;
            ModHook.OnAfterhourLeaveEarly += Leave;
            ModHook.OnGameLoadedLate += RestoreVisit;
            if (Saving?.EventHandlerType == typeof(Action)) Saving.AddEventHandler(null, BeforeSave);
        }

        internal static void Disable()
        {
            ModHook.OnModItemDirectoryInit -= Register;
            ModHook.OnShutterOpenedLate -= OnOpen;
            ModHook.OnAfterhourArriveLate -= Arrive;
            ModHook.OnAfterhourLeaveEarly -= Leave;
            ModHook.OnGameLoadedLate -= RestoreVisit;
            if (Saving?.EventHandlerType == typeof(Action)) Saving.RemoveEventHandler(null, BeforeSave);
            EndVisit();
            foreach (var tape in Tapes) tape.Ready = false;
        }

        internal static void Assets(LoadedMod mod)
        {
            bool art = mod.Sprites.TryGetValue(Asset, out var sprite) && sprite != null;
            foreach (var tape in Tapes)
                tape.Ready = art && mod.Sounds.TryGetValue(tape.Sound, out var clip) && clip != null;
        }

        private static void Register(ModItemDirectory directory)
        {
            foreach (var tape in Tapes) directory.Add(tape.Id, tape.Create);
        }

        internal static void RegisterDebug()
        {
            foreach (var tape in Tapes)
                ModHelper.AddDebugFunction(ModEntry.Id, ModHelper.DEBUG_CATEGORY_SPAWN, Loc.T(tape.Label),
                    () => Deliver(tape, Destination.DebugBag));
        }

        internal static void OnVictory()
        {
            if (ModHelper.GetModDataInt(ModEntry.Id, Gift, 0) == 0)
                ModHelper.SetModDataInt(ModEntry.Id, Gift, Pending);
            RetryWin();
        }

        private static void RetryWin()
        {
            if (ModHelper.GetModDataInt(ModEntry.Id, Gift, 0) == Pending)
                Deliver(Damaged, Destination.RewardBag);
        }

        private static void OnOpen()
        {
            if (!PlayerStore.HasInstance || ModHelper.IsGameOver()) return;
            RetryWin();
            // The film saves lastNight before the report. Reading the memo does not clear it.
            if (SoulStore.CompletedNights != 2 || ModHelper.GetModDataInt(ModEntry.Id, CounterGift, 0) == Delivered)
                return;
            int night = SoulStore.Read("lastNight", SoulStore.Read("memoDay", -1) - 1);
            if (night > 0 && StoreStation.GetDayCounter() > night)
                Deliver(Pristine, Destination.Front);
        }

        // Exactly 0.666% per accepted search. Luck only affects native loot.
        internal const int TapeTickets = 100000;
#if PGST_COUNTER_TEST
        internal static int TestRolls;
        private static int Ticket() { TestRolls++; return 0; }
#else
        private static int Ticket() => Random.Next(TapeTickets);
#endif
        internal static bool FindsTape(int ticket) => ticket >= 0 && ticket < 666;

        // Both native search buttons increment this counter once per accepted attempt.
        // Arrive runs after the location resets the counter. Never replay a loaded count.
        private sealed class Visit
        {
            internal readonly PlayerStore Owner = PlayerStore.Instance;
            internal int Seen = PlayerStore.Instance.scavengingAttempts;
        }
        private static Visit current;
        internal static void EndVisit() => current = null;

        private static void RestoreVisit()
        {
            Arrive(MapUIManager.Instance?.Current?.Id);
            RefreshLabels();
        }

        // Deserialization restores literal text after the factory runs. Never recreate the item.
        internal static void RefreshLabels()
        {
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null || EmporiumEntry.Instance.invElement == null) return;
            var store = EmporiumEntry.Instance;
            var items = store.GetAllItems();
            if (store.cassettePlayerElement != null)
                GraphUtils.CollectAllChildrenType<GameItem>(store.cassettePlayerElement, items);
            items.AddRange(HiddenStashHelper.GetParkedItems());
            foreach (var item in items)
            {
                if (item == null) continue;
                foreach (var tape in Tapes)
                    if (item.identifier == tape.Id) { tape.Localize(item); break; }
            }
        }

        private static void Arrive(string location)
        {
            EndVisit();
            if (location != Dump || !PlayerStore.HasInstance) return;
            current = new Visit();
            ModHelper.StartCoroutine(ModEntry.Id, Watch(current));
        }

        private static IEnumerator Watch(Visit visit)
        {
            while (current == visit && PlayerStore.HasInstance && PlayerStore.Instance == visit.Owner)
            {
                yield return null;
                if (current == visit) Flush();
            }
        }

        private static void Leave(string location)
        {
            if (location == Dump) Flush();
            EndVisit();
        }

        private static void Flush()
        {
            var visit = current;
            if (visit == null || !PlayerStore.HasInstance || visit.Owner != PlayerStore.Instance ||
                MapUIManager.Instance?.Current?.Id != Dump) return;
            int count = visit.Owner.scavengingAttempts;
            if (count < visit.Seen) visit.Seen = count;
            while (visit.Seen < count)
            {
                visit.Seen++;
                if (FindsTape(Ticket()))
                    Deliver(Corrupted, Destination.Scavenge);
            }
        }

        private static void Deliver(Tape tape, Destination target)
        {
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            try
            {
                if (!tape.Ready || (AudioManager.Exists && !AudioManager.Instance.CanPlay(tape.Track)))
                {
                    Notify(Loc.T("未加载 DEMON'S SHOT，请检查模组音频文件。"));
                    return;
                }
                var item = ModHelper.SpawnItem(tape.Id);
                if (item == null || !item.IsTag(CassetteHelper.CASSETTE_TAG))
                {
                    item?.Destroy();
                    Notify(Loc.T("磁带未注册，请重新启动游戏。"));
                    return;
                }
                ModHelper.SetItemOwnerShip(item, true);
                string message;
                switch (target)
                {
                    case Destination.Front:
                        ModHelper.MoveItemToFrontCounter(item);
                        message = "外柜台上放着{0}。";
                        break;
                    case Destination.Scavenge:
                        ModHelper.MoveItemToAfterhours(item);
                        message = "从废品堆里翻出了{0}。";
                        break;
                    default:
                        ModHelper.MoveItemToInventory(item);
                        message = "获得了{0}。";
                        break;
                }
                if (item.parentInventory == null)
                {
                    item.Destroy();
                    Notify(Loc.T(target switch {
                        Destination.Front => "外柜台已满。腾出空间后，下次开门时再送来磁带。",
                        Destination.Scavenge => "翻出了一盘磁带，但拾荒栏已满。",
                        Destination.RewardBag => "背包已满。腾出空间后，下次开店时再送来磁带。",
                        _ => "背包已满。请腾出空间后再生成磁带。"
                    }));
                    return;
                }
                if (target == Destination.RewardBag) ModHelper.SetModDataInt(ModEntry.Id, Gift, Delivered);
                if (target == Destination.Front) ModHelper.SetModDataInt(ModEntry.Id, CounterGift, Delivered);
                Notify(Loc.F(message, item.name));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaturdayTrick] DEMON'S SHOT: " + ex);
            }
        }

        private static void Notify(string text)
        {
            if (StoreUIManager.Instance != null) StoreUIManager.Instance.Notify(text);
        }
    }
}
