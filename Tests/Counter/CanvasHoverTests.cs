using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SaturdayTrick;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SaturdayTrick
{
    // Geometry checks for tests only. In game the EventSystem decides which button is hit.
    internal sealed partial class BarBoard
    {
        // Stable hit rectangles stay on the table when a card lifts under the pointer.
        internal (BarMove move,int index) Hover(float x,float y)
        {
            for(int i=Parts.Count-1;i>=0;i--)
            {
                var p=Parts[i];
                if(p.Action==BarMove.None) continue;
                float dx=x-p.X, dy=y-p.Y;
                if(p.Angle!=0)
                {
                    // Inverse of the Unity hit rectangle rotation in top-down board coordinates.
                    double a=p.Angle*Math.PI/180, cos=Math.Cos(a), sin=Math.Sin(a);
                    (dx,dy)=((float)(dx*cos-dy*sin),(float)(dx*sin+dy*cos));
                }
                if(Math.Abs(dx)*2<=p.W && Math.Abs(dy)*2<=p.H) return (p.Action,p.Index);
            }
            return (BarMove.None,-1);
        }
    }
}

static partial class Program
{
    static void TestCupPreview(BarDuel table)
    {
        var canvas=new BarCanvas(new RectTransform(),table);
        canvas.Render();
        var inputs=CanvasPool<Image>(canvas,"inputs");
        var art=CanvasPool<RawImage>(canvas,"art");
        var labels=CanvasPool<TMPro.TextMeshProUGUI>(canvas,"labels");
        var actions=CanvasPool<BarBoard.Part>(canvas,"actions");
        GameObject Surface(BarMove move,int index)=>inputs[actions.FindIndex(p=>p.Action==move && p.Index==index)].gameObject;
        var pointer=new PointerEventData();
        void Point(GameObject surface)
        {
            surface.components.OfType<IPointerEnterHandler>().Single().OnPointerEnter(pointer);
            canvas.Render();
        }
        foreach(int i in new[]{0,1,2})
        {
            Point(Surface(BarMove.Pick,i));
            Check(art.Count(img=>img.gameObject.activeSelf && img.texture==HellBar.Pink.texture &&
                  img.rectTransform.anchoredPosition.x==(i-1)*186)==2,"cup marker and label follow pointer");
        }
        int rev=table.Revision;
        var disabled=Surface(BarMove.Preview,1);
        Point(disabled);
        disabled.components.OfType<Button>().Single().click();
        Check(table.Revision==rev && labels.Any(t=>t.gameObject.activeSelf && t.text==table.Match.DescribeCard(Card.Cool)),
            "unusable card shows preview without playing");
        Point(Surface(BarMove.Card,0));
        Check(labels.Any(t=>t.gameObject.activeSelf && t.text==table.Match.DescribeCard(Card.Inspect)),
            "card preview updates on pointer switch");
        Console.WriteLine("PASS BarCanvas cup focus, available and unavailable card preview.");
    }

    static List<T> CanvasPool<T>(BarCanvas canvas,string field)=>
        (List<T>)typeof(BarCanvas).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(canvas);

    static void TestCanvasHover(BarDuel table,int day)
    {
        var canvas=new BarCanvas(new RectTransform(),table);
        canvas.Render();
        var art=CanvasPool<RawImage>(canvas,"art");
        var inputs=CanvasPool<Image>(canvas,"inputs");
        Image Target(int angle)=>inputs.Single(i=>i.gameObject.activeSelf && i.raycastTarget && i.rectTransform.localRotation.angle==angle);
        var left=Target(-4);
        var right=Target(5);
        var pointer=new PointerEventData();
        void Enter(Image i) { foreach(var h in i.gameObject.components.OfType<IPointerEnterHandler>()) h.OnPointerEnter(pointer); }
        void Exit(Image i) { foreach(var h in i.gameObject.components.OfType<IPointerExitHandler>()) h.OnPointerExit(pointer); }
        void Expect(int angle)
        {
            canvas.Render();
            foreach(int side in new[]{-4,5})
            {
                var img=art.Single(i=>i.gameObject.activeSelf && i.rectTransform.localRotation.angle==side);
                bool pink=angle==side;
                Check(img.texture==(pink?HellBar.Pink:HellBar.Ash).texture &&
                    img.color==(pink?Color.white:new Color32(51,45,48,255)),
                    $"canvas after pointer event: expected hot angle {angle}, checking {side}");
            }
        }
        int cash=Store.playerCash;
        Expect(0);
        Enter(left); Expect(-4); Expect(-4);
        Enter(right); Exit(left); Expect(5);
        Exit(right); Expect(0);
        right.gameObject.components.OfType<IPointerMoveHandler>().Single().OnPointerMove(pointer);
        Expect(5);
        var listener=right.gameObject.components.OfType<BarChoiceHover>().Single();
        typeof(BarChoiceHover).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(listener,null);
        Expect(0);
        Enter(left); Expect(-4);
        Check(table.Match.Changes==0 && Store.playerCash==cash,"hover cannot spend");
        left.gameObject.components.OfType<Button>().Single().click();
        canvas.Render();
        Check(!left.gameObject.activeSelf && table.Match.Changes==1,"deal hides choice after one click");
        Exit(left);
        for(int i=0;i<10;i++) canvas.Render();
        Expect(0);
        Enter(Target(5)); Expect(5);
        Exit(Target(5)); Expect(0);
        if(day==1) Console.WriteLine("PASS BarCanvas event -> texture + tint, stale exit, click, animation and reuse.");
    }
}
