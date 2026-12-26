using System;
using System.Collections.Generic;
using UnityEngine;
using SaturdayTrick;
namespace UnityEngine
{
    public class Object {
        public bool destroyed;
        public static void Destroy(Object ob){ob.destroyed=true;if(ob is GameObject go && go.obj!=null) go.obj.destroyed=true;}
        public override bool Equals(object a)=>ReferenceEquals(this,a);
        public override int GetHashCode()=>base.GetHashCode();
        public static bool operator ==(Object a,Object b)=>ReferenceEquals(a,b) || (a is null && b.destroyed) || (b is null && a.destroyed);
        public static bool operator !=(Object a,Object b)=>!(a==b);
    }
    public static partial class Mathf {public static float Max(float x,float y)=>Math.Max(x,y);}
    public record struct Vector2(float x,float y);
    public record struct Vector3(float x,float y,float z) {public static Vector3 one=>new(1,1,1); public static Vector3 operator *(Vector3 v,float s)=>new(v.x*s,v.y*s,v.z*s);}
    public class Transform {public void SetParent(Transform t,bool other){} public Vector3 localPosition;}
    public enum FilterMode{Point,Bilinear}
    public class Texture { public int width=128,height=256; public FilterMode filterMode=FilterMode.Bilinear; }
    public class Sprite : Object {public string name;public Texture texture=new(); public (float width,float height) rect=(1254,1254); public static Sprite Create(object a, object b, Vector2 c, float d, int e, SpriteMeshType f)=>new Sprite();}
    public enum SpriteMeshType{FullRect}
    public class SpriteRenderer: MonoBehaviour {public int sortingLayerID,sortingOrder;public Sprite sprite;}
    public static class Time{public static float unscaledTime=1f,unscaledDeltaTime=.05f;public static int frameCount;}
    public enum KeyCode{Space}
    public static class Input {
        public static bool down;
        public static bool GetKeyDown(KeyCode key)=>key==KeyCode.Space && down;
    }
    public partial class GameObject : Object { public static TableController Current;
        public object rows;
        public T[] GetComponentsInChildren<T>(bool inactive)=>(T[])rows;
        public bool activeSelf;
        public GameObject(string s){} public bool activeInHierarchy;public int layer;public Transform transform=new Transform();public MonoBehaviour obj;
        public T AddComponent<T>() where T:MonoBehaviour,new(){var v=new T();v.gameObject=this;obj=v;components.Add(v);if(v is TableController t) Current=t; return v;}
        public void SetActive(bool a){activeSelf=activeInHierarchy=a;}
    }
    public class MonoBehaviour : Object {public GameObject gameObject;public Transform transform=>gameObject.transform;}
    public static class Debug {public static void LogError(object o)=>throw new Exception(o.ToString());public static void LogWarning(object o){}}
}
public class AudioManager {public static AudioManager Instance=new();public static bool Exists=>Instance!=null;public object audioSource2=new(),audioDirectory=new();
    public bool loaded=true;
    public bool CanPlay(string key)=>loaded && new LoadedMod().Sounds.ContainsKey(key.Substring(ModEntry.Id.Length+1));
}
public static class KeyBindHelper {public static bool back;public static bool GetBackDown()=>back;}
public interface IMod{void Init(ModManifest m);void OnEnable();void OnDisable();}
public class ModManifest{public string ID=ModEntry.Id,Name,Description;}
public class Difficulty{public static Difficulty Current=new();public string id="normal";}
public class ModLog{public ModLog(ModManifest m){}public void Log(string l){}public void Warning(string w){}public void Error(object o)=>throw new Exception(o.ToString());}
public class ConfigEntry<T>
{
    public T Value;
    public event Action<T> OnChanged;
    public void Set(T value){Value=value;OnChanged?.Invoke(value);}
}
public class Settings{
    public static ConfigEntry<bool> pixels,chains,casual;
    public static ConfigEntry<string> language;
    public static string[] languages;
    public static Func<string> languageLabel;
    public ConfigEntry<string> Define(string s,string value,string section,Func<string> label,string[] choices,Func<string> tooltip=null){
        languages=choices;languageLabel=label;
        return language=new ConfigEntry<string>{Value=value};
    }
    public ConfigEntry<bool> Define(string s,bool value,string section,Func<string> label,Func<string> tooltip=null)
        =>s=="casual" ? (casual=new ConfigEntry<bool>{Value=value}) : s=="nightChains" ? (chains=new ConfigEntry<bool>{Value=value}) : (pixels=new ConfigEntry<bool>{Value=value});
    public ConfigEntry<int> Define(string s,int n,string section,Func<string> label,int min,int max,Func<string> tooltip=null)=>new ConfigEntry<int>{Value=n};
}
public static class ModHelper{
    public static Dictionary<string,Action> tapes=new();
    public static System.Collections.IEnumerator search;
    public static void StartCoroutine(string id,System.Collections.IEnumerator routine){
        search=routine;search.MoveNext();
    }
    public static void MoveItemToFrontCounter(GameItem item){
        if(EmporiumEntry.Instance.counterFull)return;
        item.parentInventory=EmporiumEntry.Instance.front;
        EmporiumEntry.Instance.front.Add(item);
    }
    public static void MoveItemToAfterhours(GameItem item){
        item.parentInventory=EmporiumEntry.Instance.loot;
        EmporiumEntry.Instance.loot.Add(item);
    }
    public static string GetSoundIdentifier(string id,string key)=>id+":"+key;
    public static GameItem SpawnItem(string id)=>ModItemDirectory.Entries[id]();
    public static GameItem SetItemOwnerShip(GameItem item,bool owned){item.owned=owned;return item;}
    public static void MoveItemToInventory(GameItem item){
        if(EmporiumEntry.Instance.full)return;
        item.parentInventory=EmporiumEntry.Instance.invElement;
        EmporiumEntry.Instance.items.Add(item);
    }
    public static DelegateAfterhourLocation room,bar;
    public static DelegateAfterhourLocation AddAfterhourLocation(string id,string name,Func<string> t,
        Action onArrive, Action onLeave,Action<CustomUIBuilder> buildPanel,string imageKey,string backgroundKey,
        Func<bool> isDiscovered,Func<bool> isAvailable){
        var target=new DelegateAfterhourLocation{Id=name,enter=onArrive,leave=onLeave,
            build=buildPanel,available=isAvailable,discovered=isDiscovered};
        if(name==HellBar.Id)bar=target;else room=target;
        return target;
    }
    public static void ReturnFromAfterhour()=>MapUIManager.Instance.Return();
    public static void RemoveAfterhourLocations(string id){room=bar=null;}
    public static Dictionary<string,string> files=new();
    public static bool failWrite;
    public static string ReadModDataFileText(string id,string name)=>files.GetValueOrDefault(id+name);
    public static void WriteModDataFileText(string id,string name,string text){
        if(failWrite) throw new InvalidOperationException("test failure");
        files[id+name]=text;
    }
    public static void PlaySound2(string mod,string key){}
    public const string DEBUG_CATEGORY_SPAWN="Spawn";
    public const string DEBUG_CATEGORY_SPECIAL="Special";
    public static Action special;
    public static Action demo; public static UnityEngine.Localization.Locale GetCurrentLocale()=>throw new InvalidOperationException("Synchronous locale read is not allowed in this harness.");
    public static int ends,paid,earned;
    public static readonly Dictionary<string,Func<(string title,string line)>> endings=new();
    public static string triggered;
    public static bool declineEnding;
    public static Settings GetConfig(string id)=>new Settings();
    public static void AddEnding(string id,string k,Func<string> t, Func<string> l)=>endings.Add(k,()=>(t(),l()));
    public static void RemoveEndings(string id)=>endings.Clear();
    public static bool TriggerEnding(string id,string k){
        if(!endings.ContainsKey(k))throw new Exception("unknown ending");
        if(declineEnding)return false;
        triggered=k;ends++;ModHook.OnGameOver(k);return true;
    }
    public static bool IsGameOver()=>ends>0;
    public static Action overkill;
    public static readonly Dictionary<string,Action> cards=new();
    public static string specialTitle;
    public static void AddDebugFunction(string id,string cate,string text,Action f){
        if(cate==DEBUG_CATEGORY_SPECIAL){special=f;specialTitle=text;}
        else if(text.Contains("Overkill"))overkill=f;
        else if(text.Contains("DEMON'S SHOT") && cate==DEBUG_CATEGORY_SPAWN)tapes.Add(text,f);
        else if(cate==DEBUG_CATEGORY_SPAWN && text.Contains(" / ") && !text.Contains("  /  "))cards.Add(text,f);
        else demo=f;
    }
    public static void RemoveDebugFunctions(string id){demo=overkill=special=null;tapes.Clear();cards.Clear();}
    public static void SetClientSource(StoreClient c,string id){}
    public static void SetModDataInt(string id,string key,int n)=>PlayerStore.Instance.data[id+key]=n;
    public static int GetModDataInt(string id,string key,int n)=>PlayerStore.Instance.data.GetValueOrDefault(id+key,n);
    public static void AddCredit(int v,bool playSound){PlayerStore.Instance.playerCash+=v;if(v>0)earned+=v;else paid-=v;}
}
public static class ModHook {
    public static Action<string> OnAfterhourArriveLate,OnAfterhourLeaveEarly;
#if LEGACY_MODHOOK
    public static int SavingListeners => 0;
    public static void RaiseGameSaving() { }
#else
    public static event Action OnGameSaving;
    public static int SavingListeners => OnGameSaving?.GetInvocationList().Length ?? 0;
    public static void RaiseGameSaving() => OnGameSaving?.Invoke();
#endif
    public static Action<ModItemDirectory> OnModItemDirectoryInit;
    public static Action OnWakingUpLate;
    public static Action<StoreClientManager> OnGenerateCustomerEarly;
    public static Action<LoadedMod> OnModAssetsLoaded;
    public static Action<string> OnGameOver;
    public static Action OnGameLoadedInit,OnShutterClosedEarly,OnShutterOpenedLate,OnGameLoadedLate;
}
public class LoadedMod{public ModManifest Manifest=new ModManifest();
    public Dictionary<string,object> Sounds=new(){{"pgst_demons_shot",new object()},
        {"pgst_demons_shotl",new object()},{"pgst_demons_shotd",new object()}};
    public Dictionary<string,Sprite> Sprites=new(){
    {"pgst_bar",new Sprite()},{"pgst_bar_card",new Sprite()},{"pgst_bar_femme",new Sprite()},
    {"pgst_bar_focus",new Sprite()},{"pgst_bar_talk",new Sprite()},{"pgst_bar_pink",new Sprite()},
    {"pgst_bar_ash",new Sprite()},{"pgst_bar_strip",new Sprite()},
    {"pgst_duel_stage",new Sprite()},{"pgst_duel_ui",new Sprite()},
    {"pgst_demons_shot",new Sprite()},
    {"femme",new Sprite()},{"pgst_reactions",new Sprite()},
    {"pgst_perdition",new Sprite{name="pgst_perdition"}},
    {"pgst_intoxicated",new Sprite{name="pgst_intoxicated"}}};}
public class SpriteDict{public static SpriteDict Instance=new SpriteDict();public Dictionary<string,Sprite> spriteDictionary=new();}
public class CustomUIManager{
    public static CustomUIManager Instance;
    public bool debug;
    public bool IsOpen(string id)=>id=="debug_panel" && debug;
    public Dictionary<string,Sprite> art=new();
    public Sprite GetModSprite(string id,string s,bool x)=>id==ModEntry.Id?art.GetValueOrDefault(s):null;
}
public class StoreStation{public static int day=6;public static int GetDayCounter()=>day;}
public class StoreClient{
    public enum ClientIntent{DIALOGUE} public string identifier,displayName,spriteName,clientFaction;
    public ClientIntent clientIntent;public const string FACTION_TOURIST="tourist";
    public bool dismissable,nonShootable,arrestable,isBargainAvailable,CanReturn,CanReturnAsBuyer;
    public Dialogue mainDialogue;public Action OnArrival,OnDismiss;
    public StoreClient GetClientBlueprint()=>this;
}
public class StoreClientManager{public List<StoreClient> clientStack=new(); public void AddClient(StoreClient s)=>clientStack.Add(s);public void AddNextClient(StoreClient s)=>clientStack.Insert(0,s);}
public class PlayerStore{
    public List<string> startingPerks=new();
    public HealthData healthData=new();
    public int scavengingAttempts;
    public int lastAfterhourOutingDay=-1;
    public static PlayerStore Instance=new PlayerStore();public static bool HasInstance=>true;
    public enum StoreState{OPEN} public StoreState storeState;
    public Dictionary<string,int> data=new();public int playerCash=50,lockNextBellFlag=2,lockShutterButtonFlag=3;
    public StoreClientManager storeClientManager=new(); public StoreClient currentClientInstance;
    public void TryCallNextClient(){var list=storeClientManager.clientStack;currentClientInstance=list[0];list.RemoveAt(0);currentClientInstance.OnArrival();DialogUIManager.Instance.StartDialogue(currentClientInstance.mainDialogue);}
    public void DismissCurrentClient(bool callNextWhenPossible=true){currentClientInstance.OnDismiss();currentClientInstance=null;}
}
public class StoreClientMono {public static StoreClientMono Instance=new();public SpriteRenderer image=new GameObject("npc").AddComponent<SpriteRenderer>();}
public class StoreUIManager {public static StoreUIManager Instance=new();public StoreUIManager escapeUIManager,gameOptionUIManager;public bool IsOpen;public GameObject menuPanel;public MonoBehaviour blackscreen=new GameObject("Black").AddComponent<MonoBehaviour>();public void Notify(string text){}}
public class AdvCalendarUIManager {
    public static AdvCalendarUIManager Instance=new();
    public GameObject UIPanel=new GameObject("Calendar");
}
public class MapUIManager {
    public static MapUIManager Instance=new();
    public DelegateAfterhourLocation Current;
    public bool IsOutside=>Current!=null;
    public bool IsInTransit;
    public GameObject transitPrefab;
    public int returns;
    public void ReturnNow(){CheckCurrent();IsInTransit=true;returns++;}
    public void Return()=>ReturnNow();
    void CheckCurrent(){if(!IsOutside || IsInTransit)throw new Exception("extra return");}
}
public static class TransitUI {public static bool IsOpen;public static int refresh;public static void Open(GameObject prefab){refresh++;}}
