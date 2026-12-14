using System;

namespace SaturdayTrick
{
    internal enum Art { Strong, Mild, Secret, RedCup, BlueCup, Tray }

    // Indexed pixel art, in top-left coordinates. Transparent pixels use -1.
    internal static class Glassware
    {
        public static int[,] Paint(Art art)
        {
            int side = 48;
            int[,] img = new int[side,side];
            for(int y=0;y<side;y++) for(int x=0;x<side;x++) img[x,y]=-1;
            void Bar(int x,int y,int w,int h,int c)
            {
                for(int yy=y;yy<y+h;yy++) for(int xx=x;xx<x+w;xx++)
                    if(xx>=0 && yy>=0 && xx<side && yy<side) img[xx,yy]=c;
            }
            void Spark(int x,int y,int size,int c)
            {
                for(int j=-size;j<=size;j++)
                {
                    int r=j==0 ? size : Math.Max(0,size/(Math.Abs(j)+1)-1);
                    Bar(x-r,y+j,r*2+1,1,c);
                }
            }

            const int gold=0xFFCE81, ivory=0xFFF3CF, ink=0x160F24;
            if(art==Art.Tray)
            {
                Bar(0,16,48,15,ink);
                Bar(1,13,46,21,ink);
                Bar(2,14,44,15,0x46243C);
                Bar(2,15,44,2,0xA25870);
                Bar(1,28,46,2,gold);
                Bar(3,30,42,3,0x8B4059);
                Bar(23,28,2,3,ivory);
                return img;
            }
            bool red=art==Art.Strong || art==Art.RedCup;
            bool bottle=art==Art.Strong || art==Art.Mild;
            bool hidden=art==Art.Secret;
            int deep=hidden ? 0x8B325F : red ? 0x7B2444 : 0x18505B;
            int mid=hidden ? 0xD7669A : red ? 0xC43B57 : 0x278E8F;
            int light=hidden ? 0xFFB2D3 : red ? 0xF86968 : 0x49D4BC;
            int shine=hidden ? 0xEBD6FF : red ? 0xFFB387 : 0xAAFFDB;
            int trim=red ? gold : 0xB6F4E3;
            Bar(8,43,32,2,ink); Bar(12,45,24,1,ink);
            if (bottle)
            {
                for (int y=7;y<=43;y++)
                {
                    int r=y<16 ? 5 : y<22 ? 5+(y-15) : 11;
                    if (!red && y>=23 && y<=40) r+=y<26 || y>37 ? 1 : 2;
                    if(y>=42) r-=y-41;
                    Bar(24-r,y,2*r,1,ink);
                    Bar(25-r,y,2*r-2,1,deep);
                    Bar(26-r,y,2*r-6,1,mid);
                    Bar(26-r,y,2,1,light);
                    Bar(23+r-1,y,1,1,light);
                }
                Bar(18,3,12,6,ink); Bar(19,4,10,4,0xB9654A);
                Bar(20,4,3,3,0xF0A367); Bar(17,7,14,4,ink); Bar(18,8,12,2,trim);
                Bar(19,14,10,2,ink); Bar(19,14,10,1,trim);
                Bar(16,21,2,4,shine); Bar(16,24,16,15,deep);
                Bar(15,25,18,13,trim); Bar(16,26,16,11,ink);
                if (red)
                {
                    for (int j=-4;j<=4;j++)
                    {
                        int w=4-Math.Abs(j); Bar(24-w,31+j,w*2+1,1,light);
                    }
                    Bar(23,29,2,2,ivory);
                }
                else
                {
                    Spark(24,31,4,light); Bar(23,30,3,2,ivory);
                }
                Bar(16,40,16,1,light); Bar(15,26,1,9,ivory);
                Spark(35,17,3,ivory); Spark(11,14,1,trim);
            }
            else
            {
                for (int y=12;y<=42;y++)
                {
                    int r=17-(y-12)/5;
                    Bar(24-r,y,r*2,1,ink);
                    Bar(25-r,y,r*2-2,1,0x605579);
                    Bar(26-r,y,r*2-4,1,deep);
                    if(y>18) Bar(27-r,y,r*2-7,1,mid);
                    Bar(25-r,y,1,1,0xF0DCFF);
                    Bar(22+r,y,1,1,light);
                    if (y<35 && y>15) Bar(27-r,y,2,1,shine);
                }
                Bar(9,11,30,3,ivory); Bar(9,14,30,1,0x998ABB);
                Bar(11,18,26,2,light); Bar(14,39,20,2,0xD6BCE7);
                Bar(16,39,6,2,ivory); Bar(30,21,4,1,shine);
                if (hidden)
                {
                    Bar(21,22,7,2,ivory); Bar(19,24,3,4,ivory); Bar(27,24,3,4,ivory);
                    Bar(25,27,4,2,ivory); Bar(23,29,3,3,ivory); Bar(23,34,3,2,gold);
                }
                else Spark(24,28,5,shine);
                Spark(39,12,4,ivory); Spark(13,7,2,gold);
            }
            return img;
        }
    }
}
