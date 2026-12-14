using System;
using UnityEngine;

namespace SaturdayTrick
{
    // One visitor, one live dialogue node. The game's SelectChoice executes the
    // action before following the player reply's nextDialogue half a second later.
    public sealed class TableController : MonoBehaviour
    {
        internal StoreClient Client { get; private set; }
        private PlayerStore store;
        private Duel duel;
        private CounterView view;
        private FemmeVoice voice;
        private bool saved = true;
        private int payment;
        private Dialogue page, inTransit, glassPage, handPage, helpPage;
        private int practiceCash = 600;
        private bool practice, locked, closed, ending, failed, finishedLine;
        private bool escaped, frozen;
        private float absent, lastDrink = 9f;
        private int Cash => practice ? practiceCash : store.playerCash;
        private bool Here => !closed && PlayerStore.HasInstance && PlayerStore.Instance == store &&
            store?.currentClientInstance?.GetClientBlueprint() == Client && StoreUIManager.Instance != null &&
            !ModHelper.IsGameOver();
        private bool Terminal => duel.Phase == Stage.Left || (duel.Phase == Stage.Perdition && page.choices.Count==0);
        internal static bool Paused()
        {
            var ui = StoreUIManager.Instance;
            return (ui.escapeUIManager != null && ui.escapeUIManager.menuPanel != null &&
                ui.escapeUIManager.menuPanel.activeInHierarchy) ||
                (ui.gameOptionUIManager != null && ui.gameOptionUIManager.IsOpen);
        }

        internal void Begin(PlayerStore store, StoreClient client, Duel duel, Sprite reactions, bool practice,
            FemmeVoice voice, bool returning)
        {
            this.store = store;
            this.duel = duel;
            this.practice = practice;
            duel.Practice=practice;
            this.voice = voice;
            Client = client;
            if (DialogUIManager.Instance == null || DialogUIManager.Instance.dialogChoiceBubbles.Count < 4)
                throw new InvalidOperationException("缺少原生柜台对话选项。");
            view = new CounterView();
            view.Build(reactions, Pick, ConfirmHelp);
            string greeting = voice.Arrive(duel, practice, returning);
            if (practice || ModHelper.GetModDataInt(ModEntry.Id, ModEntry.TutorialKey, 0) == 0)
            {
                // Keep her real greeting for after the modal so it can be read in full.
                helpPage = page = Line(Client.displayName, practice ? "先陪我练一杯？" : "亲爱的，先听我说哦。");
                Choice(page, "知道了。", () =>
                {
                    if (!practice) ModHelper.SetModDataInt(ModEntry.Id, ModEntry.TutorialKey, 1);
                    return Bottles(greeting);
                });
            }
            else page = Bottles(greeting);
            Client.mainDialogue = page;
            Client.dismissable = false;
            store.lockNextBellFlag++;
            store.lockShutterButtonFlag++;
            locked = true;
            Refresh();
            Cue("bottles");
        }

        private void Refresh() =>
            view.Present(duel, CounterNotes.Describe(duel, practice, Cash, payment, saved),
                page == helpPage, page == handPage);

        private void ConfirmHelp()
        {
            var ui = DialogUIManager.Instance;
            if (Here && !Paused() && ui != null && page == helpPage && inTransit == null &&
                ui.currentDialog == page && !ui.HasPausedConversation &&
                ui.dialogChoiceBubbles[0].gameObject.activeInHierarchy) ui.SelectChoice(0);
        }

        internal static void Cue(string key)
        {
            try
            {
                if (AudioManager.Exists && AudioManager.Instance.audioSource2 != null &&
                    AudioManager.Instance.audioDirectory != null)
                    ModHelper.PlaySound2(ModEntry.Id, key);
            }
            catch (Exception ex) { Debug.LogWarning("[SaturdayTrick] " + ex.Message); }
        }

        private void Apply(int delta)
        {
            if (practice) practiceCash += delta;
            else if (delta != 0) ModHelper.AddCredit(delta, playSound: false);
        }

        private static Dialogue Line(string who, string text)
        {
            var line = new Dialogue().SetText(who, text);
            line.priority = Dialogue.IMPORTANT_PRIORITY;
            return line;
        }

        private void Choice(Dialogue origin, string text, Func<Dialogue> advance, Func<bool> enabled = null)
        {
            var reply = Line("PLAYER", text);
            origin.AddChoice(DirectoryMaster.Item("$"), "", "", reply, () =>
            {
                if (!Here || failed || ending || page != origin || inTransit != null) return;
                try
                {
                    inTransit = reply;
                    absent = 0f;
                    payment = 0;
                    page = advance();
                    Client.mainDialogue = page;
                    reply.SetNextDialogue(page);
                    Refresh();
                }
                catch (Exception ex)
                {
                    // SelectChoice still reads its original node before returning.
                    failed = true;
                    Debug.LogError("[SaturdayTrick] " + ex);
                }
            }, enabled);
        }

        private Dialogue Bottles(string intro)
        {
            var ask = Line(Client.displayName, intro);
            Choice(ask, duel.Round == 1 ? "好，陪你喝一杯。" : "倒上吧。", () =>
            {
                if (!duel.Lock()) throw new InvalidOperationException("重复倒酒");
                if (!practice && duel.Round==1) SoulStore.Commit();
                Cue("bottles");
                return Cups(voice.Pour(duel));
            });
            int fee = duel.ChangePrice;
            Choice(ask, fee == 0 ? "换几瓶吧（免费）" : $"换几瓶（{fee} 点）", () =>
            {
                int previous = duel.RackKey;
                if (!duel.Change(Cash, out int delta)) return Bottles(FemmeLines.Short);
                Apply(delta);
                payment = -delta;
                Cue("bottles");
                return Bottles(voice.Swap(duel, previous));
            }, () => fee == 0 || Cash >= fee);
            if (duel.Round == 1) Choice(ask, "今天不喝。", Leave);
            return ask;
        }

        private static readonly string[] Seats = { "左边", "中间", "右边" };

        private Dialogue Cups(string line, int targetCard = -1)
        {
            var cups = glassPage = Line(Client.displayName, line);
            for (int i=0; i<3; i++)
            {
                int slot = i;
                string pick = (duel.Skipped ? "砸掉" : "") + Seats[i] + "这杯。";
                Choice(cups, pick, () => targetCard < 0 ? Drink(slot) : Play(targetCard,slot), () => slot!=duel.FirstCup);
            }
            if (targetCard >= 0) Choice(cups, "再看看手牌。", Hand);
            else if (!duel.MustPick && duel.Hand.Count != 0)
                Choice(cups, $"查看手牌（{duel.Hand.Count}）", () => {duel.HandPage=0;return Hand();});
            return cups;
        }

        private Dialogue Hand()
        {
            var cards = handPage = Line(Client.displayName, "藏了什么好东西呀？\n给我也看一眼嘛～");
            duel.PageSize=DialogUIManager.Instance.dialogChoiceBubbles.Count>=5 || duel.Hand.Count<=3 ? 3 : 2;
            if (duel.HandPage>=duel.Hand.Count) duel.HandPage=0;
            for (int i=duel.HandPage; i<Math.Min(duel.Hand.Count,duel.HandPage+duel.PageSize); i++)
            {
                int slot = i;
                Card card = duel.Hand[i];
                Choice(cards, duel.CardLabel(card), () => Tricks.Target(card)
                    ? Cups("嗯？你指的是哪杯？", slot) : Play(slot,-1), () => duel.Usable(slot,Cash));
            }
            if(duel.Hand.Count>duel.PageSize)
                Choice(cards, duel.HandPage+duel.PageSize>=duel.Hand.Count?"回到第一页。":"再翻一页。", () =>{
                    duel.HandPage+=duel.PageSize;
                    return Hand();
                });
            Choice(cards, "先选杯吧。", () => Cups("选好了？"));
            return cards;
        }

        private Dialogue Play(int card, int target)
        {
            if (!duel.Use(card,target,Cash,out int delta)) return Hand();
            Apply(delta);
            payment = -delta;
            if(duel.CoinPending)
            {
                var coin=Line(Client.displayName,"猜猜看，落在我手里的是哪一面？");
                Choice(coin,"停！",()=>{
                    if(!duel.StopCoin())throw new InvalidOperationException("硬币已经停下了");
                    return Cups(duel.Heads?"切……是水。":"嘻嘻，地狱见。");
                });
                return coin;
            }
            if(duel.Pair)return Cups("欸，亲爱的要喝两杯？那你先挑。");
            return Cups(duel.Skipped ? "喂，等等！你想拿我的杯子干嘛？" : "这下总该肯陪我喝了吧？");
        }

        private Dialogue Drink(int slot)
        {
            if (!duel.Drink(slot, out int delta)) throw new InvalidOperationException("重复选杯");
            if (duel.Phase==Stage.Cups) return Cups("再挑一杯嘛。剩下的归我。");
            Apply(delta);
            lastDrink = 0;
            Cue(duel.Phase == Stage.Perdition ? "lastglass" : duel.Phase == Stage.Win ? "soul" : "toast");
            if (duel.Phase == Stage.Win || duel.Phase == Stage.Perdition)
                saved = practice || ModEntry.Settle(duel);
            string spoken = voice.React(duel,practice);
            if (duel.Phase == Stage.Perdition) return Loss(spoken);
            if (duel.Phase == Stage.Win) return Farewell(spoken);
            var reveal = Line(Client.displayName, spoken);
            Choice(reveal, duel.Progress >= 3 ? "说吧，这回玩什么？" : "再来一杯。", Next);
            return reveal;
        }

        internal static readonly string[] FirstLoss={
            "……呃……不行……撑不住了……\n我…………",
            "……呕……",
            "呕、呕……呃……呕呕呕！",
            "……身为恶魔的我居然输掉了。\n不愧是亲爱的。好厉害……呕。",
            "……不过，你该不会以为\n这就结束了吧……？",
            "……早着呢……好戏可还在后头呢……\n直到亲爱的彻底死掉为止，永远这样下去……",
            "——所以下次，要玩得刺激一点哦。",
            "要是——还想继续的话，记得叫我哦。"
        };

        private Dialogue Farewell(string spoken)
        {
            Dialogue first=null,tail=null;
            void Append(string words)
            {
                var node=Line(Client.displayName,words);
                node.SetStartAction(()=>{
                    if(closed)return;
                    Client.mainDialogue=page=node;
                    inTransit=null;
                    absent=0;
                });
                if(tail==null)first=node;
                else tail.SetNextDialogue(node);
                tail=node;
            }
            if(duel.NextStep==1)foreach(string words in FirstLoss)Append(words);
            else Append(spoken);
            bool room=duel.BackRoom && !practice;
            if(room)Append("……腿使不上劲了。借你的后屋躺一会儿哦。\n打烊了……记得来敲门呀。");
            Choice(tail,room?"好，打烊后见。":"下星期六见。",()=> {
                if(room){duel.Leave();return Last("嗯。……我等你。");}
                return Leave();
            });
            return first;
        }

        private Dialogue Loss(string spoken)
        {
            if(practice)return Last(spoken);
            bool ice=duel.Powers.Rank[Souls.Curse]==3;
            if(!ice && Cash<10)return Last(spoken);
            var mirror=Line(Client.displayName,spoken);
            Choice(mirror,"留下来（永劫沉沦，结束本局）",()=>Last(ModEntry.Line));
            if(ice)Choice(mirror,"推门离开（极寒冰狱，结束本局）",()=>{
                frozen=true;
                return Last("外面很冷哦……亲爱的。");
            });
            else Choice(mirror,"向镜中买"+duel.Powers.Name(Souls.Curse)+"（10 点脱身）",()=>{
                if(!SoulStore.Bargain())return Loss(spoken);
                escaped=true;
                return Last("咦？镜子里那个……\n算啦。这次就先放过你。");
            },()=>Cash>=10);
            return mirror;
        }

        private Dialogue Next()
        {
            if (!duel.Next()) throw new InvalidOperationException("无法续杯");
            if (duel.Phase == Stage.Rule) return Rule(duel.Proposals == 1
                ? "欸嘿嘿，为了不让你无聊，\n我们要不要让游戏更有趣一点？"
                : duel.Pending.Line);
            Cue("bottles");
            return Bottles(voice.Continue(duel));
        }

        private Dialogue Rule(string line)
        {
            var rule = Line(Client.displayName,line);
            Choice(rule, "接受。", () =>
            {
                if (!duel.Accept()) throw new InvalidOperationException("梵诡已生效");
                Cue("bottles");
                return Bottles("嘻嘻，那就这么说定啦！");
            });
            int cost = duel.RulePrice;
            Choice(rule, $"更改规则（{cost} 点）", () =>
            {
                if (!duel.Reroll(Cash,out int delta)) return Rule(FemmeLines.Short);
                Apply(delta);
                payment = -delta;
                return Rule(duel.Pending.Line);
            }, () => Cash >= cost);
            return rule;
        }

        private Dialogue Leave()
        {
            if (!duel.Leave()) throw new InvalidOperationException("仍在拼酒中");
            return Last(voice.Leave(duel, practice));
        }

        private Dialogue Last(string message)
        {
            var last = Line(Client.displayName, message);
            last.endActionDelay = 1.4f;
            last.SetEndAction(() => { if (!closed && page == last) finishedLine = true; });
            return last;
        }

        private bool CanPick(DialogUIManager ui) => duel.Phase == Stage.Cups && page == glassPage && ui != null &&
            ui.currentDialog == page && !ui.HasPausedConversation && inTransit == null &&
            ui.dialogChoiceBubbles.Count >= 3 && ui.dialogChoiceBubbles[2].gameObject.activeInHierarchy;

        private void Pick(int index)
        {
            var ui = DialogUIManager.Instance;
            if (Here && index!=duel.FirstCup && !Paused() && CanPick(ui) && !Interactable.isPaused &&
                (ItemMouseDragHandler.current == null || !ItemMouseDragHandler.current.IsDraggingItem))
                ui.SelectChoice(index);
        }

        private void Update()
        {
            if (closed) return;
            try
            {
                if (failed || !Here) { Close(); return; }
                var ui = DialogUIManager.Instance;
                if (ui == null) { Close(); return; }
                bool pause = Paused() || ui.HasPausedConversation;
                if (ui.currentDialog == page) { inTransit = null; absent = 0f; }
                bool other = ui.currentDialog != null && ui.currentDialog != page && ui.currentDialog != inTransit;
                view.Tick(pause || other, !pause && CanPick(ui), Time.unscaledDeltaTime);
                if (pause) return;
                lastDrink += Time.unscaledDeltaTime;
                if (finishedLine && lastDrink >= 1.25f) { Finish(); return; }
                if (ui.currentDialog == page || (ui.currentDialog != null && ui.currentDialog != inTransit))
                    return;
                // Resume the current step only when no other conversation owns the counter.
                absent += Time.unscaledDeltaTime;
                if (absent < 2.5f) return;
                absent = 0;
                if (Terminal) Finish();
                else if (ui.currentDialog == null) ui.StartDialogue(page);
                else if (ui.currentDialog == inTransit) ui.ContinueConversation();
            }
            catch (Exception e) { Debug.LogError("[SaturdayTrick] " + e); Close(); }
        }

        private void Finish()
        {
            if (ending || !Here) return;
            ending = true;
            if (!practice && duel.Phase == Stage.Perdition && !escaped)
            {
                if (!ModHelper.TriggerEnding(ModEntry.Id, frozen?ModEntry.Ice:ModEntry.Ending) && !ModHelper.IsGameOver())
                    throw new InvalidOperationException("无法显示结局。");
                Close();
            }
            else
            {
                Close();
                store.DismissCurrentClient(callNextWhenPossible:practice || duel.Wins==0);
                Afterglow.Ensure();
            }
        }

        private void Release()
        {
            if (closed) return;
            closed = true;
            if (locked && store != null)
            {
                locked = false;
                store.lockNextBellFlag = Math.Max(0, store.lockNextBellFlag - 1);
                store.lockShutterButtonFlag = Math.Max(0, store.lockShutterButtonFlag - 1);
            }
            if (Client != null) Client.dismissable = true;
            view?.Dispose();
            view = null;
            var ui = DialogUIManager.Instance;
            if (ui != null && ui.currentDialog != null &&
                (ui.currentDialog == page || ui.currentDialog == inTransit)) ui.EndConversation();
        }

        internal void Close()
        {
            if (closed) return;
            Release();
            Destroy(gameObject);
        }
        private void OnDestroy() => Release();
    }
}
