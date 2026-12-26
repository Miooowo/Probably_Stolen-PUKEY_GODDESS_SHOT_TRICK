using System;
using System.Reflection;
using UnityEngine;
using SaturdayTrick;
using UnityEngine.Localization;
static partial class Program
{
    static int checks, wins, losses, proposals, changed, rematches;
    static PlayerStore Store => PlayerStore.Instance;
    static DialogUIManager UI => DialogUIManager.Instance;
    static Duel DuelNow => CounterView.model;
    static readonly MethodInfo update=typeof(TableController).GetMethod("Update", BindingFlags.NonPublic|BindingFlags.Instance);
    static void Check(bool ok,string s){checks++;if(!ok)throw new Exception(s);}
    static void Tick(float seconds=.05f){
        Time.unscaledDeltaTime=seconds;
        Time.unscaledTime+=seconds;
        if(GameObject.Current!=null)update.Invoke(GameObject.Current,null);
    }
    static void Restored()=>Check(Store.lockNextBellFlag==2 && Store.lockShutterButtonFlag==3 && CounterView.pick==null,"restore");
    static void Queue(int day){
        StoreStation.day=day;
        ModHook.OnGenerateCustomerEarly(Store.storeClientManager);
        ModHook.OnGenerateCustomerEarly(Store.storeClientManager);
    }
    static void Arrive(){ Store.TryCallNextClient();Tick();Check(UI.currentDialog==Store.currentClientInstance.mainDialogue,"first line"); }
    static void AdvanceReveal(){
        while(DuelNow.Excess>0){
            int before=DuelNow.Excess, net=DuelNow.Net;
            Choose(0);Choose(0);
            Check(DuelNow.Excess==before-1 && DuelNow.Net==net+20,"counter discard once");
        }
        Choose(0);
    }
    static void ReadHelp(){
        Check(CounterView.intro&&UI.currentDialog.choices.Count==1,"first visit veil");
        CounterView.ok();CounterView.ok();Tick(.5f);UI.ContinueConversation();Tick();
        Check(!CounterView.intro&&UI.currentDialog.choices.Count==3+(DuelNow.Hand.Count>0?1:0),"OK should open the counter once");
    }
    static void Propose(bool reroll){
        if(DuelNow.Phase!=Stage.Rule) return;
        proposals++;
        Check(!CounterView.clickable && UI.currentDialog.choices.Count==2,"no cups while choosing a rule");
        var old=DuelNow.Pending;
        int cost=DuelNow.RulePrice, before=Store.playerCash;
        if(reroll && before>=cost){
            Choose(1);changed++;
            Check(DuelNow.Pending!=old && Store.playerCash==before-cost,"different after paid change");
        }else if (reroll){
            UI.SelectChoice(1);
            Check(DuelNow.Pending==old&&before==Store.playerCash,"too little to reroll");
        }
        var accept=DuelNow.Pending;
        before=Store.playerCash;
        Choose(0);
        Check(DuelNow.Active==accept && DuelNow.Phase==Stage.Bottles && before==Store.playerCash,"accept");
    }
    static void Choose(int n,bool onGlass=false){
        var old=UI.currentDialog;
        var opt=old.choices[n];
        Check(opt.enabled==null||opt.enabled(),"enabled");
        if(onGlass){
            Check(CounterView.clickable,"glass collision enabled");
            CounterView.pick(n);
            CounterView.pick(n);
        } else UI.SelectChoice(n);
        Check(UI.currentDialog==opt.reply && opt.reply.nextDialogue!=null,"native reply");
        int cash=Store.playerCash;
        int round=DuelNow.Round;
        opt.act();
        Check(cash==Store.playerCash && round==DuelNow.Round,"duplicate choice");
        Tick(.5f);UI.ContinueConversation();Tick();
        Check(UI.currentDialog==Store.currentClientInstance.mainDialogue,"next NPC page");
        string said=UI.currentDialog.plainText;
        Check(!string.IsNullOrWhiteSpace(said)&&!said.Contains("经验")&&!said.Contains("信用点")&&!said.Contains("上限")&&!said.Contains("筹码")&&!said.Contains("Lv."),"no receipt in dialogue");
        Check(UI.currentDialog.title==Store.currentClientInstance.displayName,"use localized name");
    }
    static void End(){
        var line=UI.currentDialog;
        Check(line.End!=null&&line.choices.Count==0,"terminal");
        UI.EndConversation();
        line.End();Tick(1.6f);line.End();Tick(2f);
        Restored();
    }
    static void SayBye(){
        if(DuelNow.NextStep==1){
            for(int i=0;i<8;i++){
                Check(UI.currentDialog.plainText==Loc.T(FemmeStory.FirstLoss[i]),"017-024 in sequence");
                if(i!=7){UI.ContinueConversation();Tick();}
            }
        }
        if(UI.currentDialog.nextDialogue!=null){UI.ContinueConversation();Tick();}
        Check(UI.currentDialog.choices.Count==1&&!DuelNow.Next(),"no same-visit rematch");
        Choose(0);End();
    }
    static int Main(){
        try { Run(); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    static void Run(){
        var e=new ModEntry();
        Locale.current="en";
        var manifest=new ModManifest();
        e.Init(manifest);e.OnEnable();e.OnEnable();ModHook.OnModAssetsLoaded(new LoadedMod());
        TestLanguages(manifest);
        TestCandles();
        var priorStore=PlayerStore.Instance;
        PlayerStore.Instance=new PlayerStore();
        try { TestBar(); }
        finally { PlayerStore.Instance=priorStore; }
        TestTape();
        var ending=ModHelper.endings[ModEntry.Ending]();
        Check(ending.title.Contains("永劫沉沦")&&ending.line==ModEntry.Line,"ending");
        Check(ModHelper.endings[ModEntry.Intoxicated]()==("为你沉醉  ·  BAD END","“你对我太沉醉了吧？”"),"third night title and line");
        Queue(5);Check(Store.storeClientManager.clientStack.Count==0,"Friday");
        Queue(6);Check(Store.storeClientManager.clientStack.Count==1,"Saturday");
        Arrive();
        Check(DuelNow.Level==1 && DuelNow.Candles==0,"level 1 at counter must start without candles");
        ReadHelp();Check(Store.data[ModEntry.Id+ModEntry.TutorialKey]==1,"saved intro");
        Check(UI.currentDialog.plainText==FemmeLines.First && CounterView.receipt.Contains("本局"),"first invitation");
        Check(Store.currentClientInstance.displayName=="梵·醺儿"&&Store.currentClientInstance.spriteName==ModEntry.PortraitKey,"arrival");
        Choose(1);Check(Store.playerCash==50,"free");
        Choose(1);Check(Store.playerCash==30 && CounterView.receipt.Contains("20"),"fee");
        Choose(1);UI.SelectChoice(1);Check(Store.playerCash==10 && !UI.currentDialog.choices[1].enabled(),"insufficient");
        Choose(2);Check(Array.IndexOf(FemmeLines.PutBack,UI.currentDialog.plainText)>=0,"decline after swapping");End();
        Queue(6);Check(Store.storeClientManager.clientStack.Count==0,"same Saturday");
        Locale.current="ja-JP";Queue(13);Arrive();
        Check(!CounterView.intro,"no repeated popup");
        Check(Array.IndexOf(FemmeLines.Waited,UI.currentDialog.plainText)>=0,"return conversation");
        Check(Store.currentClientInstance.displayName==ModEntry.Japanese&&DuelNow.Changes==0,"localization/reset");
        Locale.current="zh-CN";
        Check(DuelNow.Hand.Count==0,"level one starts empty");
        ((CardHand)DuelNow.Hand).Add(Card.Inspect);
        int confirmedBalance=10+DuelNow.Reward;
        Choose(0);
        Check(Store.playerCash==confirmedBalance,"confirmation precedes hand and pause");
        UI.HasPausedConversation=true; Tick(4f);CounterView.pick(1);
        Check(!CounterView.clickable && DuelNow.Phase==Stage.Cups,"paused click");
        UI.HasPausedConversation=false;Tick();
        ItemMouseDragHandler.current.IsDraggingItem=true; CounterView.pick(0);
        Check(DuelNow.Phase==Stage.Cups,"drag");
        ItemMouseDragHandler.current.IsDraggingItem=false;
        UI.EndConversation();Tick(3);Tick();Check(CounterView.clickable,"resume interrupted dialogue");
        Choose(3);Check(CounterView.cards&&!CounterView.clickable,"hand");
        CounterView.pick(0);Check(CounterView.cards,"no accidental drink");
        Check(!UI.currentDialog.choices[0].enabled(),"inspect needs one point");
        typeof(Duel).GetProperty("Player").SetValue(DuelNow,1);
        Choose(0);Choose(1,true);
        Check(DuelNow.Visible(1)&&!DuelNow.Visible(0)&&DuelNow.Hand.Count==0,"inspection and no leak");
        ModHook.OnShutterClosedEarly();Restored();
        Store.DismissCurrentClient();ModHelper.demo();Tick();
        Check(CounterView.receipt.Contains("预演"),"demo status");
        ReadHelp();
        while(CounterView.pick!=null){
            Propose(false);
            Choose(0);Choose(1,true);
            if(DuelNow.Phase==Stage.Perdition)End();
            else if(DuelNow.Phase==Stage.Tie)Tick(3);
            else if(DuelNow.Phase==Stage.Win)SayBye();
            else AdvanceReveal();
        }
        Check(Store.playerCash==confirmedBalance&&ModHelper.ends==0&&CounterView.endings==0&&ModHelper.files.Count==0,"demo");
        Check(EmporiumEntry.Instance.items.Count==0,"no practice cassette");
        TestStore();
        TestBarStory(e);
        PlayerStore.Instance=new PlayerStore();
        Check(ModHelper.special!=null && ModHelper.ends==0,"Special page entry");
        ModHelper.special();ModHelper.special();
        Check(ModHelper.ends==1 && ModHelper.triggered==ModEntry.Intoxicated &&
            CounterView.lastEnding.name=="pgst_intoxicated" && Store.data.Count==0,
            "Special triggers real ending once with no night progress");
        ModHelper.ends=0;ModHook.OnGameLoadedInit();
        int priorEndings=CounterView.endings;
        for(int i=0;i<500;i++){
            Locale.current=new[]{"en","zh-Hant","zh-Hans"}[i%3];
            Difficulty.Current.id=new[]{"cozy","normal","hard","challenge","custom"}[i%5];
            ModHelper.failWrite=i%11==0;
            PlayerStore.Instance=new PlayerStore();ModHelper.ends=ModHelper.earned=ModHelper.paid=0;
            SoulStore.Write("candles",0);
            Queue(6);Arrive();
            ReadHelp();
            var d=DuelNow;
            int startingLevel=d.EntryLevel;
            Check(d.Candles==0,"empty legacy candle balance at entry");
            Choose(1);Choose(1);
            while(CounterView.pick!=null){
                Propose(true);
                int beforePour=Store.playerCash, prize=d.Reward;
                Choose(0);
                Check(d.Phase==Stage.Cups && Store.playerCash==beforePour+prize &&
                    CounterView.receipt.Contains("+"+prize),"counter credits challenge when confirming bottles");
                Choose(i%3,i%2==0);
                Check(Store.playerCash==beforePour+prize+d.LastBonus,"only victory bonuses on drinking");
                Check(Store.playerCash==50+d.Net && d.Net==ModHelper.earned-ModHelper.paid,"cash");
                Check(CounterView.receipt.Contains(Loc.T("信用点"))&&CounterView.receipt.Contains("+"+d.Reward),"reward");
                if(d.Phase==Stage.Win||d.Phase==Stage.Perdition){
                    Check(CounterView.receipt.Contains(Loc.T("\n经验仅保存在本局")) == ModHelper.failWrite,"XP receipt");
                    Check(Store.data[ModEntry.Id+"duel.xp."+d.Rules.Mode]==d.XP,"stored XP");
                    if(d.LastBonus>0)Check(CounterView.receipt.Contains("+"+d.LastBonus) &&
                        CounterView.receipt.Contains("+"+d.WinBonus),"total and bonus receipt");
                }
                switch(d.Phase){
                    case Stage.Win:
                        Check(ModHelper.GetModDataInt(ModEntry.Id,DemonsShot.Gift,0)==2,"win awards cassette");
                        SayBye();wins++;Check(Store.currentClientInstance==null,"leave");
                        Check(SoulStore.Wins==1 && SoulStore.Waiting && !ModHelper.room.available(),"reward");
                        Queue(6);Check(Store.storeClientManager.clientStack.Count==0,"no return on victory day");
                        break;
                    case Stage.Perdition:
                        Check(ModHelper.GetModDataInt(ModEntry.Id,DemonsShot.Gift,0)==0,"no cassette for loss");
                        // Ties pay XP. The rematch can unlock a candle before this loss.
                        if(Duel.CandleCapacity(d.EntryLevel)>Duel.CandleCapacity(startingLevel)){
                            Check(d.Rematches>0 && d.Loss==LossState.Restroom && UI.currentDialog.choices.Count==2,
                                "newly unlocked candle used on the rematch");
                            Choose(0);End();
                            Check(ModHelper.ends==0 && CounterView.endings==priorEndings+losses,
                                "no native ending after candle rescue");
                            break;
                        }
                        Check(d.Loss==LossState.NoCandle && UI.currentDialog.choices.Count==0,"unrescued solo loss");
                        End();losses++;Check(ModHelper.ends==1 && CounterView.endings==priorEndings+losses &&
                            CounterView.lastEnding.name=="pgst_perdition","native ending once");break;
                    case Stage.Tie:
                        rematches++;
                        int credited=Store.playerCash;
                        Tick(3);
                        Check(d.Phase==Stage.Bottles && d.Round==1 && Store.playerCash==credited && !SoulStore.Waiting &&
                            ModHelper.ends==0 && ModHelper.GetModDataInt(ModEntry.Id,DemonsShot.Gift,0)==0,"free native rematch");
                        break;
                    case Stage.Reveal: AdvanceReveal(); break;
                    default:throw new Exception("wrong stage");
                }
            }
        }
        ModHook.OnGameOver("rent");Check(CounterView.endings==priorEndings+losses,"unrelated ending");
        ModHelper.ends=0;PlayerStore.Instance=new PlayerStore();Queue(6);Arrive();e.OnDisable();Restored();
        Check(UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged==null,"remove locale event");
        Check(ModHook.OnGenerateCustomerEarly==null && ModHelper.demo==null && ModHelper.special==null && ModHelper.endings.Count==0 && SpriteDict.Instance.spriteDictionary.Count==0,"unregister");
        Check(ModHook.OnModItemDirectoryInit==null && ModHelper.tapes.Count==0 && ModHook.OnAfterhourArriveLate==null &&
            ModHook.OnAfterhourLeaveEarly==null && ModHook.SavingListeners==0,"remove tape registration, search and debug");
        Check(changed>0 && proposals>changed,"both types of rule change");
        Check(ModHelper.room==null && ModHelper.bar==null && ModHelper.overkill==null && ModHook.OnWakingUpLate==null && ModHook.OnGameLoadedLate==null && ModHook.OnShutterOpenedLate==null,"cleanup");
        TestDeferredLocale();
        Console.WriteLine($"PASS mocked native choices + original mod sources. {checks} checks, {wins} cash-outs, {rematches} ties replayed, {losses} endings, {proposals} proposals, {changed} paid changes.");
    }
}
