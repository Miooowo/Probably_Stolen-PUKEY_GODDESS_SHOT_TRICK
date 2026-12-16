using System.Collections.Generic;

namespace SaturdayTrick
{
    internal enum NightPhase { Closed, Film, Unlock, Returning, Memo }
    internal enum NightShot { Sofa, Collar, Hands, Embrace, Chains, Dark, Soul }

    // Story position changes only in Step. Cosmetic fades never complete a visit.
    internal sealed class NightReel
    {
        internal static string MemoTitle => Loc.T("梵·醺儿的笔记");
        internal static string MemoText => Loc.T("早上好，亲爱的。\n\n做了个好梦呢。");
        internal static string UnlockTitle => Loc.T("色欲之魂");
        internal static string UnlockText => Loc.T("你和梵·醺儿有了一个秘密。「色欲之魂」已解锁。\n\n下次赢过她，就有机会在店里遇见它。");
        internal static string PreviewText => Loc.T("「色欲之魂」解锁预演。\n\n本次测试不会写入灵魂进度。");

        internal readonly struct Cut
        {
            internal readonly NightShot Shot;
            private readonly string lineKey;
            internal string Line => Loc.T(lineKey);
            internal Cut(NightShot shot,string line){Shot=shot;lineKey=line;}
            internal string ArtKey => Shot switch {
                NightShot.Sofa=>"pgst_night_01",
                NightShot.Collar=>"pgst_night_02",
                NightShot.Hands=>"pgst_night_03",
                NightShot.Embrace=>"pgst_night_04",
                NightShot.Chains=>"pgst_night_05",
                _=>null
            };
        }

        const string Dream="不过，如果是梦的话……\n做什么都行吧？";
        readonly List<Cut> cuts;
        int index;
        internal Cut Current=>cuts[index];

        internal NightReel(bool chains,bool showUnlock)
        {
            cuts=new List<Cut>(7){
                new Cut(NightShot.Sofa,"咦……？亲爱的在我房间里……？"),
                new Cut(NightShot.Sofa,"咦，难道说……我在做梦？"),
                new Cut(NightShot.Collar,Dream),
                new Cut(NightShot.Hands,Dream),
                new Cut(chains?NightShot.Chains:NightShot.Embrace,""),
                new Cut(NightShot.Dark,"……")
            };
            if(showUnlock)cuts.Add(new Cut(NightShot.Soul,"嘻嘻嘻。\n你犯下了「色欲之罪」呢……"));
        }

        // Skip stops at the closing line. Only a separate advance confirms it.
        internal bool Step(bool skip)
        {
            if(skip){index=cuts.Count-1;return true;}
            if(index==cuts.Count-1)return false;
            index++;
            return true;
        }
    }
}
