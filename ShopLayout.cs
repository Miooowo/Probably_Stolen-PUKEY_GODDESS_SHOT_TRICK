using System;

namespace SaturdayTrick
{
    // Canvas coordinates relative to the centre. All four hit boxes, including
    // the bobbing animation, must fit in the visible part of the window.
    internal sealed class ShopLayout
    {
        public readonly float[] X=new float[4],Y=new float[4];
        public float Left,Right,Bottom,Top,Scale;
        public void Resize(float left,float bottom,float right,float top)
        {
            Left=left;Bottom=bottom;Right=right;Top=top;
            Scale=Math.Min((right-left)/1300f,(top-bottom)/820f);
        }
        public void Rabbit(int x,int y)
        {
            float pad=76*Scale;
            X[3]=Left+pad+(Right-Left-2*pad)*Math.Clamp(x,0,10000)/10000f;
            Y[3]=Bottom+pad+(Top-Bottom-2*pad)*Math.Clamp(y,0,10000)/10000f;
        }
        public void Attach(int slot,float x,float y,bool bunny)
        {
            float pad=38*Scale;
            for(int n=0;n<12;n++)
            {
                float px=Math.Clamp(x+(n==1?-65:n==2?65:0)*Scale,Left+pad,Right-pad);
                float py=Math.Clamp(y+(n==3?-75:n>=4?75:0)*Scale,Bottom+pad,Top-pad);
                if(n>=4)px=Left+(Right-Left)*(n-3)/9;
                bool taken=bunny && Math.Abs(px-X[3])<90*Scale && Math.Abs(py-Y[3])<100*Scale;
                for(int j=0;j<slot;j++)
                    if(Math.Abs(px-X[j])<56*Scale && Math.Abs(py-Y[j])<67*Scale)taken=true;
                if(taken)continue;
                X[slot]=px; Y[slot]=py; return;
            }
        }
    }
}
