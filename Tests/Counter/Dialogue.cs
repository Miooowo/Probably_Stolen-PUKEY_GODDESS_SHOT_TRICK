using System;
using System.Collections.Generic;
using UnityEngine;
using SaturdayTrick;

namespace UnityEngine.Localization
{
    public class Locale
    {
        public Locale Identifier=>this;
        public Locale(string snapshot = null) { Code = snapshot ?? current; }
        public string Code { get; }
        private static string code="zh-CN";
        public static string current
        {
            get=>code;
            set {code=value; Settings.LocalizationSettings.SelectedLocaleChanged?.Invoke(new Locale());}
        }
    }
    namespace Settings
    {
        public static class LocalizationSettings
        {
            public static Action<Locale> SelectedLocaleChanged;
            internal static UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale> pending;
            public static UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale> SelectedLocaleAsync =>
                pending ?? new UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<Locale>(new Locale(), true);
        }
    }
}
namespace UnityEngine.ResourceManagement.AsyncOperations
{
    public enum AsyncOperationStatus { None, Succeeded, Failed }
    public sealed class AsyncOperationHandle<T>
    {
        public AsyncOperationHandle(T result = default, bool done = false)
        {
            Result = result;
            Status = done ? AsyncOperationStatus.Succeeded : AsyncOperationStatus.None;
        }
        public bool Valid = true;
        public bool IsValid() => Valid;
        public bool IsDone => Status != AsyncOperationStatus.None;
        public T Result { get; private set; }
        public AsyncOperationStatus Status { get; private set; }
        public event Action<AsyncOperationHandle<T>> Completed;
        public void Complete(T value, AsyncOperationStatus status = AsyncOperationStatus.Succeeded)
        {
            Result = value; Status = status; Completed?.Invoke(this);
        }
    }
}

public static class DirectoryMaster { public static string Item(string name)=>name; }
public static class Interactable { public static bool isPaused; }
public class ItemMouseDragHandler { public static ItemMouseDragHandler current=new(); public bool IsDraggingItem; }
public class Dialogue
{
    public const int IMPORTANT_PRIORITY=6;
    public Action End,Start;
    public void SetStartAction(Action a){Start=a;}
    public float endActionDelay;
    public int priority;
    public string title,plainText;
    public Dialogue nextDialogue;
    public List<(Dialogue reply,Action act,Func<bool> enabled)> choices=new();
    public Dialogue SetText(string n,string s){title=n;plainText=s;return this;}
    public void SetEndAction(Action a){End=a;}
    public void SetNextDialogue(Dialogue d){nextDialogue=d;}
    public void AddChoice(string item,string x,string y,Dialogue reply,Action act,Func<bool> enabled)
        =>choices.Add((reply,act,enabled));
}
public class DialogUIManager
{
    public class Option { public GameObject gameObject = new GameObject("choice"); }
    public static DialogUIManager Instance=new();
    public Dialogue currentDialog;
    public bool HasPausedConversation;
    public List<Option> dialogChoiceBubbles=new(){new(),new(),new(),new(),new()};
    public void StartDialogue(Dialogue d){
        if(Loc.Current==Language.English){
            void English(string s){
                if(System.Text.RegularExpressions.Regex.IsMatch(s,@"[\u3400-\u9fff]|\{\d+\}"))
                    throw new Exception("Untranslated dialogue: "+s);
            }
            English(d.title);English(d.plainText);
            foreach(var option in d.choices)English(option.reply.plainText);
        }
        currentDialog=d;
        d.Start?.Invoke();
        for (int i=0;i<5;i++) dialogChoiceBubbles[i].gameObject.SetActive(i<d.choices.Count);
    }
    public void SelectChoice(int index){
        if (currentDialog==null || index>=currentDialog.choices.Count) return;
        var opt=currentDialog.choices[index];
        if (opt.enabled!=null && !opt.enabled())return;
        opt.act();
        currentDialog=currentDialog.choices[index].reply;
        foreach(var b in dialogChoiceBubbles)b.gameObject.SetActive(false);
    }
    public void ContinueConversation()=>StartDialogue(currentDialog.nextDialogue);
    public void EndConversation()=>currentDialog=null;
}
namespace SaturdayTrick
{
    class CounterView
    {
        public static Action<int> pick;
        public static Duel model;
        public static int endings;
        public static Sprite lastEnding;
        public static bool clickable;
        public static Action ok;
        public static bool intro, cards;
        public void Build(Sprite reactions,Action<int> action,Action confirm){pick=action;ok=confirm;}
        public void Dispose(){pick=null;}
        public static string receipt;
        public void Present(Duel duel,string note,bool help,bool hand){model=duel;receipt=note;intro=help;cards=hand;}
        public void Tick(bool paused,bool active,float dt){clickable=active&&!paused;}
        public static GameObject ShowEnding(Sprite s){if(s==null)throw new Exception("missing");lastEnding=s;endings++;return new GameObject("art");}
    }
}
