using UnityEngine;

namespace SaturdayTrick
{
    // One point-sampled, transparent overlay. Work in a 400 x 225 pixel grid;
    // reflect the left corner into the other three to keep the trim aligned.
    internal static class NightFrame
    {
        const int W=400,H=225;
        static readonly Color32[] palette={
            new Color32(9,5,12,255),new Color32(27,17,30,255),
            new Color32(46,30,46,255),new Color32(81,52,70,255),
            new Color32(133,86,100,255),new Color32(213,157,150,255),
            new Color32(123,22,61,255),new Color32(214,49,94,255),
            new Color32(255,154,163,255)
        };

        internal static Texture2D Create()
        {
            var px=new Color32[W*H];
            void Dot(int x,int y,int c)
            {
                var color=palette[c];
                int r=W-1-x,b=H-1-y;
                px[y*W+x]=px[y*W+r]=px[b*W+x]=px[b*W+r]=color;
            }
            // Indented rails. The opening is exactly 368 x 207.
            int[] rail={0,3,2,1,1,2,4,0,1};
            int[] post={0,3,2,1,1,2,3,1,1,1,2,1,2,4,0,1};
            for(int y=0;y<=H/2;y++)
                for(int x=0;x<W/2;x++){
                    if(x<post.Length && x<=y*2)Dot(x,y,post[x]);
                    else if(y<rail.Length)Dot(x,y,rail[y]);
                    else if(x<post.Length)Dot(x,y,post[x]);
                }
            void Motif(int x,int y,params string[] rows)
            {
                for(int j=0;j<rows.Length;j++)
                    for(int i=0;i<rows[j].Length;i++)
                        if(rows[j][i]!=' ')Dot(x+i,y+j,rows[j][i]-'0');
            }
            // Pierced corner leaves and ruby studs.
            Motif(2,2,
                "4444443333332222221111",
                "4522111111111133432111",
                "425321134444321125433211",
                "4135414421113542111234432",
                "41135421000001254211111234",
                "311423006676001241144321",
                "3114100687760011421  2342",
                "311410067660001231     13",
                "21142000660012431",
                "231254211113431",
                "1253125444431",
                "11454111131",
                "21125411341",
                "3211143142",
                " 23211314",
                "  1421213",
                "   23121",
                "    141",
                "     3");
            for(int i=0;i<3;i++){
                int x=32+8*i;
                Dot(x,4,4-i);Dot(x+1,3,4-i);Dot(x+1,5,4-i);Dot(x+2,4,4-i);
            }
            Motif(6,103,"  3"," 131"," 242","13331","14141","23032","24042","35053","40604","40704");
            Motif(169,1,
                "                      23332100",
                "   342           2344321112100",
                "    244321   23342111123441006",
                "321  1125433442111234421100677",
                " 23432111121111234321112006787",
                "    12344444444311234421006777",
                "       11111111234211124100676",
                "             2431    124310060",
                "                   24321134100",
                "                         12411",
                "                           124",
                "                             3");
            var tex=new Texture2D(W,H,TextureFormat.RGBA32,false){
                filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
            };
            tex.SetPixels32(px);tex.Apply(false,true);
            return tex;
        }
    }
}
