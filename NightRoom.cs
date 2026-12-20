using UnityEngine;

namespace SaturdayTrick
{
    internal static class NightRoom
    {
        const string Room=ModEntry.Id+".door";
        static DelegateAfterhourLocation room;
        // The film may also run on top of a bar visit, without another Travel.
        static DelegateAfterhourLocation filmLocation;
        static NightScreen screen;
        static bool previewing;
        static int previewDay=-1,visitDay,previewMemoDay=-1;
        static NightReel reel;
        static int inputFrame;
        static bool ready;
        internal static NightPhase Phase {get;private set;}
        internal static bool Active => Phase!=NightPhase.Closed;

        internal static void Reset()
        {
            Phase=NightPhase.Closed;
            ready=false;
            reel=null;
            filmLocation=null;
            previewing=false;
            previewDay=-1;
            previewMemoDay=-1;
            if(room!=null)room.panelObject=null;
            if(screen!=null)screen.Close();
            screen=null;
        }

        internal static void Preview()
        {
            if(!PlayerStore.HasInstance || ModHelper.IsGameOver() || StoreUIManager.Instance==null)return;
            int day=StoreStation.GetDayCounter();
            var map=MapUIManager.Instance;
            void Tell(string text)=>StoreUIManager.Instance.Notify(text);
            if(day<=0 || Active || (map!=null && (map.IsOutside || map.IsInTransit))){
                Tell(Loc.T("请在店内或夜间出行地图上开启测试。"));
                return;
            }
            if(SoulStore.CanEnter(day)){
                Tell(Loc.T("梵已经在后屋了。今晚可正常推进剧情。"));
                return;
            }
            previewDay=day;
            // TransitUI caches the available destinations when the map opens.
            if(TransitUI.IsOpen && map!=null)TransitUI.Open(map.transitPrefab);
            Tell(Loc.T("Overkill 测试已开启。今晚外出选择「梵的房门」，会用掉当晚出行机会。"));
        }

        static bool Available()
        {
            if(Active || !PlayerStore.HasInstance || ModHelper.IsGameOver())return false;
            int day=StoreStation.GetDayCounter();
            // A bar invitation is resolved in place, never as a second map trip.
            return day>0 && ((SoulStore.CanEnter(day) && SoulStore.Read("barAwardDay",-1)!=day) || previewDay==day);
        }

        static void Enter()
        {
            if(Active)return;
            int day=StoreStation.GetDayCounter();
            // The game records the outing before calling Arrive. A real win takes priority.
            bool actual=SoulStore.CanEnter(day);
            if(actual || (day>0 && previewDay==day)) StartFilm(room,day,!actual);
        }

        internal static bool FollowFromBar(DelegateAfterhourLocation bar)
        {
            int day=StoreStation.GetDayCounter();
            if(Active || bar==null || MapUIManager.Instance.Current!=bar ||
               !SoulStore.CanEnter(day) || SoulStore.Read("barAwardDay",-1)!=day)return false;
            return StartFilm(bar,day,false);
        }

        internal static void LeaveBar(DelegateAfterhourLocation bar)
        {
            if(bar!=null && filmLocation==bar)Reset();
        }

        static bool StartFilm(DelegateAfterhourLocation origin,int day,bool preview)
        {
            try{
                visitDay=day;
                previewing=preview;
                filmLocation=origin;
                reel=new NightReel(ModEntry.Chains,showUnlock:SoulStore.CompletedNights==0);
                ready=false;
                screen=NightScreen.Create(previewing);
                if(origin==room)room.panelObject=screen.Panel;
                else screen.Blackout();
                if(!previewing && !SoulStore.VisitRoom(day)){Reset();return false;}
                previewDay=-1;
                Phase=NightPhase.Film;
                return true;
            }catch(System.Exception ex){
                Reset();
                Debug.LogWarning(Loc.T("[SaturdayTrick] 后屋画面载入失败。")+ex);
                return false;
            }
        }
        internal static void Register()
        {
            ModHook.OnWakingUpLate+=Morning;
            ModHook.OnGameLoadedLate+=Morning;
            room=ModHelper.AddAfterhourLocation(ModEntry.Id,Room,()=>Loc.T("梵的房门"),
                onArrive:Enter,onLeave:Leave,buildPanel:ui=>ui.AddLabel(Loc.T("门里没有动静。")),
                imageKey:ModEntry.Id+":pgst_room",backgroundKey:ModEntry.Id+":pgst_room",
                isDiscovered:Available,isAvailable:Available);
            if(room!=null){
                room.usesAfterhourBag=false;
                room.panelTitle=()=>previewing?Loc.T("梵·醺儿   ·   共度一夜（测试）"):Loc.T("梵·醺儿   ·   共度一夜");
            }
        }

        // The game saves the new day before opening its morning report.
        static void Morning()
        {
            if(Active || !PlayerStore.HasInstance || ModHelper.IsGameOver())return;
            int day=StoreStation.GetDayCounter();
            if(day<=1)return;
            bool actual=SoulStore.Read("memoDay",-1)==day;
            if(!actual && previewMemoDay!=day)return;
            visitDay=day;
            previewing=!actual;
            screen=NightScreen.Create(previewing,true);
            ready=false;
            Phase=NightPhase.Memo;
        }

        static void Leave()
        {
            if(Phase==NightPhase.Memo)return;
            bool previewComplete=previewing && (Phase==NightPhase.Returning || Phase==NightPhase.Unlock);
            Reset();
            if(previewComplete)previewMemoDay=visitDay+1;
        }

        static bool Blocked(MapUIManager map)
        {
            if(map==null || map.IsInTransit || SoulInput.YieldToMenu())return true;
            var calendar=AdvCalendarUIManager.Instance;
            if(Phase==NightPhase.Memo && calendar!=null && calendar.UIPanel!=null &&
                calendar.UIPanel.activeSelf)return true;
            var black=StoreUIManager.Instance.blackscreen;
            return black!=null && black.gameObject.activeSelf;
        }

        internal static void Tick()
        {
            if(!Active)return;
            var map=MapUIManager.Instance;
            if(!PlayerStore.HasInstance || ModHelper.IsGameOver() || map==null ||
                visitDay!=StoreStation.GetDayCounter()){
                Reset();return;
            }
            if(SoulInput.YieldToMenu()){ready=false;screen.Hide();return;}
            if(Phase==NightPhase.Returning){screen.Blackout();return;}
            if(Blocked(map)){
                ready=false;
                if(Phase==NightPhase.Film)screen.Blackout();
                else screen.Hide();
                return;
            }
            if(Phase==NightPhase.Memo ? map.IsOutside : map.Current!=filmLocation){Reset();return;}
            if(!ready){
                // Discard the press that opened the room or closed another window.
                ready=true;
                inputFrame=Time.frameCount;
            }else if(Input.GetKeyDown(KeyCode.Space)){
                if(Phase==NightPhase.Film)Advance();
                else Confirm();
                return;
            }
            screen.Show(Phase,reel?.Current ?? default);
        }

        static bool TakeInput(MapUIManager map)
        {
            if(!ready || inputFrame==Time.frameCount || Blocked(map) || !screen.Panel.activeInHierarchy ||
                !PlayerStore.HasInstance || ModHelper.IsGameOver() || visitDay!=StoreStation.GetDayCounter())return false;
            inputFrame=Time.frameCount;
            return true;
        }

        internal static void Advance()=>Step(false);
        internal static void Skip()=>Step(true);
        static void Step(bool skip)
        {
            var map=MapUIManager.Instance;
            if(Phase!=NightPhase.Film || !TakeInput(map) || map.Current!=filmLocation)return;
            if(!reel.Step(skip)){
                var outcome=previewing
                    ? (SoulStore.CompletedNights==0 ? NightOutcome.Unlock : NightOutcome.Return)
                    : SoulStore.CompleteNight(visitDay);
                switch(outcome){
                    case NightOutcome.Ended:
                        return;
                    case NightOutcome.Retry:
                        StoreUIManager.Instance.Notify(Loc.T("结局未能打开，请再点击一次或按空格。"));
                        return;
                    case NightOutcome.Unlock:
                        Phase=NightPhase.Unlock;
                        break;
                    default:
                        ReturnToShop();
                        return;
                }
            }
            screen.Show(Phase,reel.Current);
        }

        internal static void Confirm()
        {
            var map=MapUIManager.Instance;
            if((Phase!=NightPhase.Unlock && Phase!=NightPhase.Memo) || !TakeInput(map))return;
            if(Phase==NightPhase.Unlock && map.Current==filmLocation)ReturnToShop();
            else if(Phase==NightPhase.Memo && !map.IsOutside && screen.Panel.activeSelf){
                if(!previewing)SoulStore.AcknowledgeMemo();
                Reset();
            }
        }

        static void ReturnToShop()
        {
            Phase=NightPhase.Returning;
            screen.Blackout();
            ModHelper.ReturnFromAfterhour();
        }

        internal static void Recover(NightScreen owner)
        {
            if(owner!=screen)return;
            var map=MapUIManager.Instance;
            var origin=filmLocation;
            Reset();
            if(map!=null && origin!=null && map.Current==origin && !map.IsInTransit)ModHelper.ReturnFromAfterhour();
        }

        internal static void Remove(){
            ModHook.OnWakingUpLate-=Morning;
            ModHook.OnGameLoadedLate-=Morning;
            Reset();ModHelper.RemoveAfterhourLocations(ModEntry.Id);room=null;
        }
    }
}
