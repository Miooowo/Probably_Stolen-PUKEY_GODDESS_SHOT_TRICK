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
    public static class Mathf {public static float Max(float x,float y)=>Math.Max(x,y);}
    public struct Vector2 { public Vector2(float x,float y){}}
    public struct Vector3 { public Vector3(float x,float y,float z){}}
    public class Transform {public void SetParent(Transform t,bool other){} public Vector3 localPosition;}
    public enum FilterMode{Point,Bilinear}
    public class Texture { public FilterMode filterMode=FilterMode.Bilinear; }
    public class Sprite : Object {public string name;public Texture texture=new(); public (float width,float height) rect=(1254,1254); public static Sprite Create(object a, object b, Vector2 c, float d, int e, SpriteMeshType f)=>new Sprite();}
    public enum SpriteMeshType{FullRect}
    public class SpriteRenderer: MonoBehaviour {public int sortingLayerID,sortingOrder;public Sprite sprite;}
    public static class Time{public static float unscaledTime=1f,unscaledDeltaTime=.05f;public static int frameCount;}
    public enum KeyCode{Space}
    public static class Input {
        public static bool down;
        public static bool GetKeyDown(KeyCode key)=>key==KeyCode.Space && down;
    }
    public class GameObject : Object { public static TableController Current;
        public bool activeSelf;
        public GameObject(string s){} public bool activeInHierarchy;public int layer;public Transform transform=new Transform();public MonoBehaviour obj;
        public T AddComponent<T>() where T:MonoBehaviour,new(){var v=new T();v.gameObject=this;obj=v;if(v is TableController t) Current=t; return v;}
        public void SetActive(bool a){activeSelf=activeInHierarchy=a;}
    }
    public class MonoBehaviour : Object {public GameObject gameObject;public Transform transform=>gameObject.transform;}
    public static class Debug {public static void LogError(object o)=>throw new Exception(o.ToString());public static void LogWarning(object o){}}
}
public class AudioManager {public static AudioManager Instance=new();public static bool Exists=>true;public object audioSource2=new(),audioDirectory=new();}
public static class KeyBindHelper {public static bool back;public static bool GetBackDown()=>back;}
public interface IMod{void Init(ModManifest m);void OnEnable();void OnDisable();}
public class ModManifest{public string ID=ModEntry.Id;}
public class Difficulty{public static Difficulty Current=new();public string id="normal";}
public class ModLog{public ModLog(ModManifest m){}public void Log(string l){}public void Warning(string w){}public void Error(object o)=>throw new Exception(o.ToString());}
public class ConfigEntry<T> {public T Value;}
public class Settings{
    public static ConfigEntry<bool> pixels,chains;
    public ConfigEntry<bool> Define(string s,bool value,string section,Func<string> label,Func<string> tooltip=null)
        =>s=="nightChains" ? (chains=new ConfigEntry<bool>{Value=value}) : (pixels=new ConfigEntry<bool>{Value=value});
    public ConfigEntry<int> Define(string s,int n,string section,Func<string> label,int min,int max,Func<string> tooltip=null)=>new ConfigEntry<int>{Value=n};
}
public static class ModHelper{
    public static DelegateAfterhourLocation room;
    public static DelegateAfterhourLocation AddAfterhourLocation(string id,string name,Func<string> t,
        Action onArrive, Action onLeave,Action<CustomUIBuilder> buildPanel,string imageKey,string backgroundKey,
        Func<bool> isDiscovered,Func<bool> isAvailable)=>room=new DelegateAfterhourLocation{
            enter=onArrive,leave=onLeave,build=buildPanel,available=isAvailable,discovered=isDiscovered};
    public static void RemoveAfterhourLocations(string id){room=null;}
    public static Dictionary<string,string> files=new();
    public static bool failWrite;
    public static string ReadModDataFileText(string id,string name)=>files.GetValueOrDefault(id+name);
    public static void WriteModDataFileText(string id,string name,string text){
        if(failWrite) throw new InvalidOperationException("test failure");
        files[id+name]=text;
    }
    public static void PlaySound2(string mod,string key){}
    public const string DEBUG_CATEGORY_SPAWN="Spawn";
    public static Action demo; public static Locale GetCurrentLocale()=>new Locale();
    public static int ends,paid,earned;
    public static string title,line,key;
    public static Settings GetConfig(string id)=>new Settings();
    public static void AddEnding(string id,string k,Func<string> t, Func<string> l){title=t();line=l();key=k;}
    public static void RemoveEndings(string id){key=null;}
    public static bool TriggerEnding(string id,string k){ if(k!=key)throw new Exception("unknown ending");ends++;ModHook.OnGameOver(k);return true;}
    public static bool IsGameOver()=>ends>0;
    public static Action overkill;
    public static void AddDebugFunction(string id,string cate,string text,Action f){if(text.Contains("Overkill"))overkill=f;else demo=f;}
    public static void RemoveDebugFunctions(string id){demo=overkill=null;}
    public static void SetClientSource(StoreClient c,string id){}
    public static void SetModDataInt(string id,string key,int n)=>PlayerStore.Instance.data[id+key]=n;
    public static int GetModDataInt(string id,string key,int n)=>PlayerStore.Instance.data.GetValueOrDefault(id+key,n);
    public static void AddCredit(int v,bool playSound){PlayerStore.Instance.playerCash+=v;if(v>0)earned+=v;else paid-=v;}
}
public static class ModHook {
    public static Action OnWakingUpLate;
    public static Action<StoreClientManager> OnGenerateCustomerEarly;
    public static Action<LoadedMod> OnModAssetsLoaded;
    public static Action<string> OnGameOver;
    public static Action OnGameLoadedInit,OnShutterClosedEarly,OnShutterOpenedLate,OnGameLoadedLate;
}
public class LoadedMod{public ModManifest Manifest=new ModManifest();public Dictionary<string,Sprite> Sprites=new(){{"femme",new Sprite()},{"pgst_reactions",new Sprite()},{"pgst_perdition",new Sprite()}};}
public class SpriteDict{public static SpriteDict Instance=new SpriteDict();public Dictionary<string,Sprite> spriteDictionary=new();}
public class CustomUIManager{
    public static CustomUIManager Instance;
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
    void CheckCurrent(){if(!IsOutside || IsInTransit)throw new Exception("extra return");}
}
public static class TransitUI {public static bool IsOpen;public static int refresh;public static void Open(GameObject prefab){refresh++;}}
