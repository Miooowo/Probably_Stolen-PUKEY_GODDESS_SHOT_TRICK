using System;
using UnityEngine;
using SaturdayTrick;

namespace SaturdayTrick
{
    // Only the rendering surface is mocked. Input, room callbacks and progression run unchanged.
    sealed class NightScreen
    {
        internal static NightScreen View;
        internal GameObject Panel=new GameObject("CG");
        internal bool test,closed;
        internal NightPhase phase;
        internal NightReel.Cut cut;
        internal static NightScreen Create(bool preview,bool memoOnly=false)=>View=new NightScreen{test=preview};
        internal void Hide()=>Panel.SetActive(false);
        internal void Blackout(){phase=NightPhase.Closed;Panel.SetActive(true);}
        internal void Show(NightPhase current,NightReel.Cut next)
        {
            if(closed)throw new Exception("orphan frame");
            Panel.SetActive(true);
            phase=current;cut=next;
        }
        internal void Close(){Hide();closed=true;}
    }
}

static partial class Program
{
    static void Frame(bool space=false)
    {
        Time.frameCount++;
        Input.down=space;
        NightRoom.Tick();
        Input.down=false;
    }

    static void ClickNext()
    {
        Frame();
        NightRoom.Advance();
    }

    static void EnterNight(DelegateAfterhourLocation room)
    {
        var map=MapUIManager.Instance;
        map.Current=room;
        Store.lastAfterhourOutingDay=StoreStation.day;
        var black=StoreUIManager.Instance.blackscreen.gameObject;
        black.SetActive(true);
        room.enter();
        var view=NightScreen.View;
        Check(room.panelObject==view.Panel && NightRoom.Phase==NightPhase.Film,"use native location panel");
        room.panelObject.SetActive(true);
        Frame();
        Check(view.Panel.activeSelf && view.phase==NightPhase.Closed && NightRoom.Phase==NightPhase.Film,"cover travel without playing");
        black.SetActive(false);
        Frame();
        Check(view.Panel.activeSelf && view.cut.Shot==NightShot.Sofa && view.cut.Line.Contains("房间"),"first line on sofa");
    }

    static void ReturnAndRead(DelegateAfterhourLocation room,bool repeat=false)
    {
        var map=MapUIManager.Instance;
        var black=StoreUIManager.Instance.blackscreen.gameObject;
        var view=NightScreen.View;
        if(!repeat){
            Check(view.phase==NightPhase.Unlock,"unlock panel");
            int count=map.returns;
            Frame();KeyBindHelper.back=true;
            NightRoom.Confirm();
            Check(map.returns==count,"let Esc handle input");
            KeyBindHelper.back=false;
            NightRoom.Confirm();NightRoom.Confirm();
            Check(map.returns==count+1,"one return");
        }
        Check(map.IsInTransit && NightRoom.Phase==NightPhase.Returning,"return before note");
        black.SetActive(true);
        room.panelObject.SetActive(false);
        room.leave();
        Frame();
        Check(view.closed && !view.Panel.activeSelf && room.panelObject==null,"dispose night screen");
        map.Current=null;map.IsInTransit=false;
        Frame();
        Check(!NightRoom.Active,"return without note");
        black.SetActive(false);
        Frame();
        Check(!NightRoom.Active && view.closed,"no note before sleep");
        if(!view.test){
            ModHook.OnGameLoadedInit();ModHook.OnGameLoadedLate();
            Check(!NightRoom.Active,"night reload cannot deliver early");
        }
        StoreStation.day++;
        var calendar=AdvCalendarUIManager.Instance.UIPanel;
        calendar.SetActive(true);
        ModHook.OnWakingUpLate();
        Frame();NightRoom.Confirm();
        Check(NightRoom.Active && !NightScreen.View.Panel.activeSelf,"wait for morning report");
        if(!view.test){
            ModHook.OnGameLoadedInit();ModHook.OnGameLoadedLate();
            Check(NightRoom.Active,"morning save restores unread note");
        }
        calendar.SetActive(false);
        black.SetActive(true);Frame();
        Check(!NightScreen.View.Panel.activeSelf,"wait for morning fade");
        black.SetActive(false);Frame();
        view=NightScreen.View;
        Check(view.phase==NightPhase.Memo && view.Panel.activeSelf,"note after sleep");
        ModHook.OnWakingUpLate();
        Check(view==NightScreen.View,"single morning panel");
        StoreUIManager.Instance.gameOptionUIManager.IsOpen=true;
        Frame();NightRoom.Confirm();
        Check(!view.Panel.activeSelf && NightRoom.Phase==NightPhase.Memo,"menu above note");
        StoreUIManager.Instance.gameOptionUIManager.IsOpen=false;
        Frame(space:true);Frame();NightRoom.Confirm();NightRoom.Confirm();Frame();
        Check(!NightRoom.Active && view.closed && !view.Panel.activeSelf && !room.discovered(),"note closed once");
        ModHook.OnWakingUpLate();ModHook.OnGameLoadedLate();
        Check(!NightRoom.Active,"read note stays closed");
    }

    static void TestFilm(DelegateAfterhourLocation room)
    {
        PlayerStore.Instance=new PlayerStore();
        StoreStation.day=6;
        SoulStore.Write("room",6);
        Check(!Settings.chains.Value,"embrace is the default");
        EnterNight(room);
        var view=NightScreen.View;
        NightRoom.Advance();
        Check(view.cut.Line.Contains("房间"),"entry click consumed");
        for(int i=0;i<7200;i++)Frame();
        Check(view.cut.Line.Contains("房间") && SoulStore.Load().Night==0,"waiting never advances");
        var menu=StoreUIManager.Instance.escapeUIManager.menuPanel;
        menu.SetActive(true);Frame(space:true);NightRoom.Skip();NightRoom.Advance();
        Check(!view.Panel.activeSelf && SoulStore.Load().Night==0,"pause ignores click, skip and space");
        menu.SetActive(false);
        Frame(space:true);NightRoom.Advance();
        Check(view.cut.Line.Contains("房间"),"resume press does not advance");
        Frame(space:true);NightRoom.Advance();
        Check(view.cut.Shot==NightShot.Sofa && view.cut.Line.Contains("做梦"),"one step for space and click in same frame");
        for(int i=0;i<120;i++)Frame();
        Check(view.cut.Shot==NightShot.Sofa,"held key without new down event");
        ClickNext();
        Check(view.cut.ArtKey=="pgst_night_02" && view.cut.Line.Contains("做什么"),"collar and third line");
        var line=view.cut.Line;
        Frame(space:true);
        Check(view.cut.ArtKey=="pgst_night_03" && view.cut.Line==line,"hand keeps the line");
        Settings.chains.Value=true;
        ClickNext();
        Check(view.cut.ArtKey=="pgst_night_04" && view.cut.Line=="","silent embrace, settings frozen on entry");
        ClickNext();
        Check(view.cut.Shot==NightShot.Dark && view.cut.ArtKey==null,"black pause");
        Frame(space:true);
        Check(view.cut.Shot==NightShot.Soul && view.cut.Line.Contains("色欲"),"soul");
        for(int i=0;i<300;i++)Frame();
        Check(SoulStore.Load().Night==0 && SoulStore.Read("memoDay",-1)==-1,"no reward for idle time");
        ClickNext();NightRoom.Confirm();
        Check(SoulStore.Load().Night==6 && view.phase==NightPhase.Unlock && SoulStore.Read("memoDay")==7,"reward only on last advance");
        ReturnAndRead(room);
        StoreStation.day=13;
        SoulStore.Write("room",13);
        EnterNight(room);
        for(int i=0;i<4;i++)ClickNext();
        Check(NightScreen.View.cut.ArtKey=="pgst_night_05","chains alternate");
        Settings.chains.Value=false;
        Frame();NightRoom.Skip();NightRoom.Advance();
        Check(NightScreen.View.cut.Shot==NightShot.Soul && NightRoom.Phase==NightPhase.Film,"skip preserves last line");
        Frame(space:true);
        Check(NightRoom.Phase==NightPhase.Returning && SoulStore.Load().Night==6,"repeat keeps original unlock");
        ReturnAndRead(room,true);
        StoreStation.day=20;
        ModHelper.overkill();EnterNight(room);Frame();ModHook.OnGameLoadedInit();
        MapUIManager.Instance.Current=null;
        Check(!NightRoom.Active && NightScreen.View.closed && room.panelObject==null,"reload removes film");
        Console.WriteLine("PASS manual pixel CG, 7200 idle frames, 5 sprites, pause, space, click, deduplication, skip, unlock, return, next morning memo, repeat, reload.");
    }
}