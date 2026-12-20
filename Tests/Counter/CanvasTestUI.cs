// Minimal UI doubles. Pointer events are injected on the same GameObject that receives clicks.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace UnityEngine.EventSystems
{
    public class PointerEventData { }
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData e); }
    public interface IPointerMoveHandler { void OnPointerMove(PointerEventData e); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData e); }
}
namespace UnityEngine
{
    public static partial class Mathf
    {
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static float Abs(float x)=>Math.Abs(x);
        public const float PI=MathF.PI;
        public static float Cos(float x)=>MathF.Cos(x);
        public static float Sin(float x)=>MathF.Sin(x);
        public static float Clamp01(float x)=>Math.Clamp(x,0,1);
        public static int RoundToInt(float x)=>(int)MathF.Round(x);
    }
    public record struct Color32(byte r,byte g,byte b,byte a);
    public record struct Color(Color32 tint)
    {
        public static Color white=>new Color32(255,255,255,255);
        public static Color clear=>default;
        public static implicit operator Color(Color32 c)=>new(c);
    }
    public record struct Rect(float x,float y,float width,float height);
    public record struct Quaternion(float angle) {public static Quaternion Euler(float a,float b,float z)=>new(z);}
    public class Texture2D:Texture {public static Texture whiteTexture=new();}
    public partial class GameObject {public readonly List<MonoBehaviour> components=new();}
    public class RectTransform:Transform
    {
        public GameObject gameObject;
        public Rect rect;
        public Vector2 anchorMin,anchorMax,anchoredPosition,sizeDelta;
        public Quaternion localRotation;
        public Vector3 localScale;
        public void SetAsLastSibling(){}
    }
}
namespace UnityEngine.UI
{
    public class Graphic:MonoBehaviour
    {
        public RectTransform rectTransform=>(RectTransform)transform;
        public Color color;
        public bool raycastTarget=true;
    }
    public class RawImage:Graphic {public Texture texture; public Rect uvRect;}
    public class Image:Graphic {}
    public class Selectable:MonoBehaviour {public enum Transition {None} public Transition transition;}
    public class Button:Selectable {public Action click;}
}
namespace TMPro
{
    public enum FontStyles{Bold}
    public partial class TextMeshProUGUI:Graphic {public FontStyles fontStyle;public float fontSize,fontSizeMax;public bool enableWordWrapping;}
}
namespace SaturdayTrick
{
    static class DuelReadout
    {
        internal static RectTransform Child(RectTransform parent,string name,float x,float y,float w,float h)
        {
            var r=new RectTransform{gameObject=new GameObject(name)};
            r.gameObject.transform=r;
            r.gameObject.SetActive(true);
            return r;
        }
    }
    static partial class Afterglow
    {
        public static Button Click(Graphic g,Action f)
        {
            var button=g.gameObject.AddComponent<Button>();
            button.click=f;
            return button;
        }
        public static RawImage Paint(RectTransform r,Texture t,Color c,bool hit)=>r.gameObject.AddComponent<RawImage>();
        public static TextMeshProUGUI Label(RectTransform r,string n,float x,float y,float w,float h,float pt,Color c)
            =>DuelReadout.Child(r,n,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
    }
}
