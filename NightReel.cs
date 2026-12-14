namespace SaturdayTrick
{
    internal enum NightPhase { Closed, Film, Unlock, Returning, Memo }
    internal enum NightShot { Sofa, Collar, Hands, Embrace, Chains, Dark, Soul }

    // Story position changes only in Step. Cosmetic fades never complete a visit.
    internal sealed class NightReel
    {
        internal const string MemoTitle="梵·醺儿的笔记", MemoText="早上好，亲爱的。\n\n做了个好梦呢。";
        internal const string UnlockTitle="色欲之魂";
        internal const string UnlockText="你和梵·醺儿有了一个秘密。「色欲之魂」已解锁。\n\n下次赢过她，就有机会在店里遇见它。";
        internal const string PreviewText="「色欲之魂」解锁预演。\n\n本次测试不会写入灵魂进度。";

        internal readonly struct Cut
        {
            internal readonly NightShot Shot;
            internal readonly string Line;
            internal Cut(NightShot shot,string line){Shot=shot;Line=line;}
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
        readonly Cut[] cuts;
        int index;
        internal Cut Current=>cuts[index];

        internal NightReel(bool chains)
        {
            cuts=new[]{
                new Cut(NightShot.Sofa,"咦……？亲爱的在我房间里……？"),
                new Cut(NightShot.Sofa,"咦，难道说……我在做梦？"),
                new Cut(NightShot.Collar,Dream),
                new Cut(NightShot.Hands,Dream),
                new Cut(chains?NightShot.Chains:NightShot.Embrace,""),
                new Cut(NightShot.Dark,"……"),
                new Cut(NightShot.Soul,"嘻嘻嘻。\n你犯下了「色欲之罪」呢……")
            };
        }

        // Skip stops at the closing line. Only a separate advance confirms it.
        internal bool Step(bool skip)
        {
            if(skip){index=cuts.Length-1;return true;}
            if(index==cuts.Length-1)return false;
            index++;
            return true;
        }
    }
}
