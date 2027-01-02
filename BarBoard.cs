using System;
using System.Collections.Generic;
using static SaturdayTrick.Loc;

namespace SaturdayTrick
{
    // The Unity canvas and the offline renderer share these 1920x1080 stage coordinates.
    internal sealed partial class BarBoard
    {
        internal struct Part
        {
            public string Art, Text;
            public int X, Y, W, H, Size, Bottle, Index, Angle;
            public bool Serif;
            public uint Tint;
            public BarMove Action;
        }

        internal readonly List<Part> Parts = new List<Part>(60);
        const uint White = 0xfffdf5ff, Pink = 0xffff8cbb, Muted = 0xffcbb9c6, Black = 0xff231320;
        const uint Gold = 0xffffd6a8, Mint = 0xff9af5d9;
        void Art(string key, int x, int y, int w, int h, uint tint=0xffffffff, int angle=0) =>
            Parts.Add(new Part { Art=key, X=x,Y=y,W=w,H=h,Tint=tint,Angle=angle });
        void Text(string s,int x,int y,int w,int h,int size,uint tint=White,bool serif=false) =>
            Parts.Add(new Part { Text=s, X=x,Y=y,W=w,H=h,Size=size,Tint=tint,Serif=serif });
        void Hit(BarMove action,int x,int y,int w,int h,int index=-1,int angle=0) =>
            Parts.Add(new Part { Action=action,Angle=angle,X=x,Y=y,W=w,H=h,Index=index });

        internal static (int x,int y,int w,int h) Tile(string key)
        {
            switch(key)
            {
                case "box": return (0,0,1080,270);
                case "focus": return (1084,0,550,180);
                case "button": return (0,274,548,133);
                case "coin": return (552,274,112,112);
                case "water": return (668,274,112,112);
                case "cup": return (784,274,189,268);
                case "stripe": return (977,274,640,53);
                case "-": return (1621,274,73,104);
                case "0": return (1698,274,73,104);
                case "1": return (1775,274,43,104);
                case "2": return (1822,274,63,104);
                case "3": return (1889,274,57,104);
                case "4": return (1950,274,69,104);
                case "5": return (0,546,58,104);
                case "6": return (62,546,63,104);
                case "7": return (129,546,60,104);
                case "8": return (193,546,65,104);
                case "9": return (262,546,61,104);
                case "card1": return (327,546,143,253);
                case "card2": return (474,546,143,253);
                case "card3": return (621,546,143,253);
                case "card4": return (768,546,143,253);
                case "card5": return (915,546,143,253);
                case "card6": return (1062,546,143,253);
                case "card7": return (1209,546,143,253);
                case "card12": // Demon's Liver shares the Stimulant illustration; mint badge marks the passive.
                case "card8": return (1356,546,143,253);
                case "card9": return (1503,546,143,253);
                case "card10": return (1650,546,143,253);
                case "card11": return (1797,546,143,253);
                default: throw new ArgumentOutOfRangeException(nameof(key),key,"Missing bar art");
            }
        }

        void Number(int value, int x, int y, int height)
        {
            var digits = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            int width=0;
            foreach (char c in digits) width += Tile(c.ToString()).w+2;
            double scale = Math.Min(height/104.0,126.0/width);
            double left=x-scale*width*.5;
            foreach (char c in digits)
            {
                string key=c.ToString();
                double w=Tile(key).w*scale;
                Art(key,(int)(left+w*.5),y,(int)w,(int)(104*scale));
                left+=w+2*scale;
            }
        }

        // A single brush per option. Never tint a pink texture to simulate gray.
        internal const uint IdleBrush=0xff332d30;
        void Brush(bool active,int x,int y,int w,int h,int angle=0)
        {
            Art(active?"pink":"ash",x,y,w,h,active?0xffffffff:IdleBrush,angle);
        }

        void Right(string title,BarMove action)
        {
            Brush(hot==action,1735,874,474,90,5);
            Text(title,1710,872,365,76,37);
            Hit(action,1710,876,420,90,angle:5);
        }

        void Price(string name, int price, bool canPay, BarMove action)
        {
            bool active=canPay && hot==action;
            Brush(active,194,819,492,155,-4);
            Text(name,204,788,335,54,39,canPay?White:Muted);
            Art("coin",153,850,98,98);
            Text(price.ToString(),242,850,110,56,41,!canPay?Muted:active?White:0xffff0062,true);
            if (canPay) Hit(action,215,820,430,155,angle:-4);
            else Text(T("信用点不足"),210,953,342,42,29,Gold);
        }

        void Button(string caption,int x,int y,int width,BarMove move)
        {
            Brush(hot==move,x,y,width,78);
            Text(caption,x,y-4,width-40,55,29,White);
            Hit(move,x,y,width,78);
        }

        void Panel(string title)
        {
            Art("box",960,818,990,246);
            Art("stripe",960,747,608,45);
            Text(title,960,746,554,44,31,Black);
        }

        void Score(Duel d,int cash,BarPlayback film)
        {
            int guest=d.Guest, player=d.Player, progress=d.Progress;
            if (film?.Beat==BarBeat.Toast || film?.Beat==BarBeat.Payout)
            {
                float t=film.Beat==BarBeat.Toast ? 0f : Ease(film.Fraction*3);
                guest=Blend(film.BeforeGuest,guest,t);
                player=Blend(film.BeforePlayer,player,t);
                cash=Blend(film.BeforeCash,cash,t);
                progress=Blend(film.BeforeProgress,progress,t);
            }
            Text(cash.ToString(),175,447,260,85,54,White,true);
            Art("strip",1621,229,507,38);
            Text(F("剧情等级 {0}    轮 {1}",d.Story,d.Round),1621,228,433,37,24,Black);
            Text("TURN  "+d.Round,1621,286,376,65,41,White,true);
            Text("FEMME",1387,438,145,38,21,White,true);
            Text("YOU",1547,438,137,38,21,White,true);
            Text(guest.ToString(),1387,484,142,78,68,White,true);
            Text(player.ToString(),1547,484,142,78,68,White,true);
            Text(d.GuestLimit.ToString(),1387,566,136,68,45,White,true);
            Text(d.PlayerLimit.ToString(),1547,566,136,68,45,White,true);
            Text(F("梵诡  {0}/3",Math.Min(3,progress)),1527,641,174,44,23,Pink);
            if (d.Active != null && film?.Beat!=BarBeat.Payout) Text(d.Active.Name,1468,387,312,34,22,Gold);
        }

        void Rack(BarDuel state,float arrival=1f)
        {
            var d = state.Match;
            bool bottles = d.Phase == Stage.Bottles;
            bool picking = d.Phase == Stage.Cups;
            for (int i=0;i<3;i++)
            {
                int x=960+(i-1)*(bottles?126:186);
                bool selected=picking && d.FirstCup == i;
                if (bottles)
                {
                    var b=d.At(i);
                    int height=b.Strong?288:223;
                    int rise=Blend(160,0,Ease(arrival*1.25f-i*.12f));
                    Parts.Add(new Part{Bottle=b.Id, X=x,Y=638-height/2-rise,W=128,H=height,Tint=0xffffffff});
                    Number(d.StrengthAt(i),x,293-rise,86);
                    if(b.Gift!=Card.None) Hit(BarMove.BottleInfo,x,638-height/2,122,height,i);
                    continue;
                }
                bool focus=picking && hot==BarMove.Pick && hotIndex==i;
                if(focus) Art("pink",x,636,166,19);
                Art("cup",x,focus?544:560,focus?116:106,focus?165:151,selected?0xff766074:0xffffffff);
                if (d.StrengthKnown(i))
                {
                    Number(d.StrengthAt(i),x,382,63);
                    string math=d.CupFormula(i);
                    if (math.Length>0)
                    {
                        Art("box",x,317,178,42);
                        Text(math,x,317,170,38,23,Gold);
                    }
                }
                if (d.Visible(i))
                {
                    Art("box",x,450,122,61);
                    var bottle=d.VisibleBottle(i);
                    string name = bottle.Name;
                    if (Loc.Current == Language.English) name = name.Replace(' ', '\n');
                    else if(name.Length>5)
                        name=name.Insert(bottle.Id==40?2:bottle.Id==60 || bottle.Id==70?4:3,"\n");
                    Text(name,x,450,114,56,21);
                }
                else if (!d.StrengthKnown(i)) Text("?",x,437,108,66,focus?69:59,focus?Pink:Gold,true);
                if (picking && !selected)
                {
                    Brush(focus,x,663,119,30);
                    Text(T(i==0?"左边":i==1?"中间":"右边"),x,662,114,32,21,White);
                    Hit(BarMove.Pick,x,520,164,322,i);
                }
                else
                {
                    bool mine=d.MyCup==i || d.FirstCup==i;
                    bool hers=d.HerCup==i || d.ExtraCup==i;
                    if (mine || hers)
                    {
                        Art("box",x,664,116,38);
                        Text(T(selected?"已选":mine && d.Skipped?"已砸碎":mine?"你":"梵"),x,663,110,35,22,mine?Mint:Pink);
                    }
                }
            }
        }

        void CardFace(Duel d,int i,int x,int y,int width,int height,uint tint,int angle=0)
        {
            Card card=d.Hand[i];
            Art("card"+(int)card,x,y,width,height,card==Card.Liver ? 0xff93ffdf : tint,angle);
            if(!Tricks.Passive(card)) return;
            int by=y+height/4;
            Art("solid",x,by,width-12,36,0xee160915);
            Text(d.PassiveBadge(i),x,by,width-14,35,22,card==Card.Liver?Mint:Pink);
        }

        void Hand(BarDuel state,int cash)
        {
            var d=state.Match;
            Art("solid",960,540,1920,1080,0xcc140817);
            Art("box",960,510,1630,730);
            Art("stripe",960,221,580,52);
            Text(d.Excess>0 ? d.Offer : T("酒诡   手牌")+$"  {d.Hand.Count}/{d.HandLimit}",960,220,550,49,31,Black);
            int count=Math.Min(BarDuel.CardsPerPage,d.Hand.Count-state.Start);
            for(int i=state.Start;i<state.Start+count;i++)
            {
                var c=d.Hand[i];
                int x=960+(2*(i-state.Start)+1-count)*155;
                bool usable=d.Usable(i,cash);
                CardFace(d,i,x,460,202,357,usable?0xffffffff:0xff998997);
                string label=d.SlotLabel(i);
                if (!usable && !Tricks.Passive(c))
                {
                    if (d.Tax>cash && d.Tax>0) label=Tricks.Name(c)+"  "+T("信用点不足");
                    else if (d.Allowed!=Card.None && d.Allowed!=c) label=Tricks.Name(c)+"  "+T("本轮禁用");
                }
                Text(label,x,679,294,57,26,usable?Mint:Muted);
                Text(d.SlotEffect(i),x,734,292,64,23);
                if (usable) Hit(BarMove.Card,x,504,298,465,i);
                if (d.Excess==0) continue;
                Brush(hot==BarMove.Discard && hotIndex==i,x,809,240,64);
                Text(d.DropLabel,x,805,225,54,26,White);
                Hit(BarMove.Discard,x,809,240,64,i);
            }
            string note=d.Tax>0?F("本轮出牌需付 {0} 信用点",d.Tax):d.Active?.Effect;
            if (!string.IsNullOrEmpty(note)) Text(note,960,888,1410,75,25,Gold);
            bool pages=d.Hand.Count>BarDuel.CardsPerPage;
            if (pages) Button(T(state.Start+count<d.Hand.Count?"再翻一页。":"回到第一页。"),723,982,390,BarMove.Page);
            if (d.Excess==0) Button(T("收起手牌"),pages?1197:960,982,390,BarMove.Close);
        }

        void Restroom(Duel d,int cash)
        {
            bool mirror=d.Loss==LossState.Mirror, bought=d.Loss==LossState.Tainted;
            const uint neon=0xffff0062;
            Art("solid",960,540,1920,1080,0xff140f1c);
            for(int i=1;i<12;i++) Art("solid",i*160,480,3,960,0xff302030);
            for(int i=1;i<=6;i++) Art("solid",960,i*160,1920,3,0xff302030);
            Art("solid",960,1020,1920,120,0xff0a0710);
            Art("solid",960,952,1920,16,0xff493040);

            // Door and mirror have one hit surface each, extending down through the label.
            if(!mirror)
            {
                Art("solid",1350,675,454,570,hot==BarMove.Escape?neon:0xff815469);
                Art("solid",1350,680,434,560,0xff251625);
                Art("solid",1350,680,396,532,0xff422639);
                Art("solid",1350,950,422,9,Gold);
                Art("solid",1350,512,134,58,0xff211425);
                Art("solid",1350,512,70,7,Gold);
                Art("solid",1374,502,31,7,Gold,-41);
                Art("solid",1374,522,31,7,Gold,41);
                Art("solid",1498,677,28,66,0xff150f1b);
                Art("solid",1472,660,82,12,Gold);
                Art("solid",1498,687,6,12,Gold);
                RoomChoice(T("推门返回当铺"),1350,BarMove.Escape);
            }
            int x=mirror?960:570;
            Art("solid",x,588,468,376,hot==BarMove.InspectMirror?neon:0xff825a76);
            Art("solid",x,588,450,358,0xff211627);
            Art("solid",x,588,420,332,0xff583450);
            Art("solid",x-93,588,34,344,0x24ffdae8,-24);
            Art("solid",x-60,588,9,344,0x24ffdae8,-24);
            Art("solid",x,397,392,27,0xff30202e);
            Art("solid",x,402,360,12,0xffffbfda);
            if(!bought)
            {
                Art("solid",x,641,153,154,0x6a190c1d,45);
                Art("solid",x,642,103,103,0xff201023,45);
                for(int side=-1;side<=1;side+=2)
                    Art("solid",x+side*24,636,12,24,mirror?neon:Pink,-side*14);
            }
            Art("solid",x,795,525,22,0xffa47483);
            Art("solid",x,823,467,34,0xff43283d);
            Art("solid",x,766,20,47,0xffddb5cb);
            Art("solid",x+14,745,48,13,0xffddb5cb);
            if(!mirror && !bought) RoomChoice(T("查看镜子"),x,BarMove.InspectMirror);

            Art("box",960,188,1400,300);
            Art("stripe",960,73,428,45);
            Text(Duel.Restroom,960,71,390,43,30,Black);
            Text(F("蜡烛 {0}/{1}    ·    {2} 信用点",d.Candles,d.CandleLimit,cash),960,132,1070,43,28,Gold);
            Text(mirror?Duel.Mirror:bought?Duel.Tainted:d.Rescue,960,201,1290,90,38,White,true);
            Text(mirror?d.Powers.Effect(Souls.Curse):bought?F("获得 {0}",d.Powers.Name(Souls.Curse)):
                T("你在洗手间醒来。门没锁，镜子里有个影子。"),960,275,1260,65,28,Muted);
            if(!mirror)return;
            Button(T("离开镜子"),606,937,490,BarMove.LeaveMirror);
            if(cash>=Souls.Price(Souls.Curse)) Button(d.MirrorPrice,1280,937,620,BarMove.Bargain);
            else Text(T("信用点不足")+" · "+d.MirrorPrice,1280,937,620,100,29,Muted);
        }

        void Guide(BarDuel state)
        {
            var d=state.Match;
            // Keep the shuffled cups in view without making them clickable.
            if(d.Phase==Stage.Cups) Rack(state);
            Parts.RemoveAll(p=>p.Action!=BarMove.None);
            Art("box",345,523,656,1000);
            Art("stripe",345,81,462,47);
            Text(T("本轮酒单")+"   ·   "+d.Round,345,79,408,42,28,Black);
            for(int i=0;i<3;i++)
            {
                int y=155+i*78;
                var bottle=d.At(i);
                Parts.Add(new Part{Bottle=bottle.Id,X=87,Y=y,W=33,H=72,Tint=0xffffffff});
                Text(d.RoundBottle(i),261,y,292,44,24);
                if(bottle.Gift!=Card.None)Text(Tricks.Name(bottle.Gift),517,y,213,43,22,Gold);
            }
            if(d.Phase==Stage.Cups)Text(d.RackHint,345,376,590,39,21,Gold);
            Text(T("酒诡卡等级"),345,433,560,44,27,Pink);
            for(int i=0;i<12;i++)
            {
                var card=(Card)(i+1);
                int x=195+i/6*300,y=508+i%6*77;
                Art("card"+(i+1),x-115,y,36,64);
                Text(Tricks.Name(card),x+27,y-15,228,33,23);
                Text(d.RankInfo(card),x+27,y+15,228,32,20,
                    Tricks.Passive(card) || d.Powers.Unlocked(card)==0 ? Muted : Mint);
            }
            Button(Duel.Back,345,965,280,BarMove.Close);
        }

        void RoomChoice(string title,int x,BarMove action)
        {
            Brush(hot==action,x,887,472,78);
            Text(title,x,883,420,55,29);
            Hit(action,x,676,472,570);
        }

        internal void Draw(BarDuel state,int cash,BarPlayback film=null,BarMove hover=BarMove.None,int index=-1)
        {
            Parts.Clear();
            var d=state.Match;
            hot=hover;
            hotIndex=index;
            if (film?.Busy!=true && (d.CanExitRestroom || d.Loss==LossState.Mirror)) { Restroom(d,cash);return; }
            Art("stage",960,540,1920,1080);
            Score(d,cash,film);
            if (film!=null && film.Busy) { Animate(state,cash,film);return; }
            if (state.Guide) { Guide(state);return; }
            if (state.Cards) { Hand(state,cash);return; }
            if (state.Help)
            {
                Art("solid",960,540,1920,1080,0xaa0e0712);
                Art("box",960,492,1310,514);
                Text(T("挑战加成"),960,315,1100,72,49,Pink);
                Text(T("确认后，三杯酒会打乱顺序。每轮选一杯，梵会从剩下的酒中选。\n谁先达到醉酒上限谁输。两人同时醉倒，免费重赛。"),960,474,1210,156,32);
                Text(d.Active?.Effect ?? d.ProgressText,960,633,1180,90,30,Gold);
                Button(T("确定"),960,837,380,BarMove.Close);
                return;
            }
            string speech=state.Speech();
            Text(speech,963,87,1260,128,35,0xff180a10);
            Text(speech,960,84,1260,128,35);
            if (d.Phase!=Stage.Perdition && !d.CoinPending && state.Target<0)
            {
                Text("?",1823,227,57,38,28,Black,true);
                Hit(BarMove.Help,1823,227,84,68);
            }
            if (state.FreeToLeave) Button(T("返回当铺"),150,72,239,BarMove.Return);
            if (d.Phase==Stage.Rule)
            {
                Panel(d.Pending.Name);
                Text(d.Pending.Effect,960,849,905,127,33);
                Price(T("更改"),d.RulePrice,cash>=d.RulePrice,BarMove.Rules);
                Right(T("接受。"),BarMove.Agree);
                return;
            }
            if (d.CoinPending)
            {
                Art(d.Heads?"water":"coin",960,456,312,312);
                Panel(T("酒诡   手牌")+$"  {d.Hand.Count}/{d.HandLimit}");
                Text(d.CoinPreview,960,848,820,85,52);
                Right(T("停！"),BarMove.Stop);
                return;
            }
            Rack(state);
            if (d.Phase==Stage.Bottles || d.Phase==Stage.Cups)
            {
                Button(T("酒单与卡级"),1775,628,268,BarMove.Guide);
                string caption=F("查看手牌（{0}）",d.Hand.Count);
                Brush(state.CanUseHand && hot==BarMove.Hand,1790,523,254,84);
                Text(caption,1790,522,228,64,29,state.CanUseHand?White:0xff9a8996);
                if (state.CanUseHand) Hit(BarMove.Hand,1790,523,254,84);
            }
            switch (d.Phase)
            {
                case Stage.Bottles:
                    if(hot==BarMove.BottleInfo && d.GiftPreview(hotIndex).Length>0)
                    {
                        Art("box",960,207,790,103);
                        Text(d.GiftPreview(hotIndex),960,207,748,91,28,Gold);
                    }
                    Panel(d.ChallengeTitle);
                    Text(F("基础点数 {0}      同类 × {1}",d.Points,d.Multiplier),742,821,492,65,33);
                    Text(F("特殊酒 {0}",d.Specials),741,887,492,58,32);
                    Art("coin",1114,852,153,153);
                    Text("+ "+d.Reward,1270,852,199,92,55,White,true);
                    Price(T("更改"),d.ChangePrice,d.ChangePrice==0 || cash>=d.ChangePrice,BarMove.Swap);
                    Right(T("就是它了"),BarMove.Pour);
                    if (d.Round==1) Text(d.Stakes,960,982,895,55,25,Gold);
                    break;
                case Stage.Cups:
                    if (state.Inline) { Deck(state,cash);break; }
                    Panel(T(state.Target>=0?"选择目标酒杯":d.Skipped?"砸掉一杯":"选一杯"));
                    string status=state.Target>=0?d.DescribeCard(d.Hand[state.Target]):
                        d.Notice.Length!=0?d.Notice:d.Active?.Effect??d.ProgressText;
                    Text(status,960,835,910,77,32,Gold);
                    Text(F("梵  {0}/{1}       你  {2}/{3}",d.Guest,d.GuestLimit,d.Player,d.PlayerLimit),960,899,900,44,27);
                    if (state.Target>=0)
                    {
                        Art("card"+(int)d.Hand[state.Target],327,832,136,240);
                        Right(Duel.Back,BarMove.Close);
                    }
                    break;
                default:
                    Panel(T(d.Phase==Stage.Tie?"平局 · 免费重赛":d.Overkill?"超醉胜利  ·  Overkill":d.Phase==Stage.Win?"胜利":d.Phase==Stage.Perdition?"你醉倒了":"本轮回顾"));
                    Text(CounterNotes.Describe(d,false,cash,0,state.Saved),960,853,916,145,28);
                    if (d.Phase==Stage.Reveal)
                    {
                        if (d.Excess>0) Right(d.Offer,BarMove.Hand);
                        else Right(T("再来一杯。"),BarMove.Next);
                    }
                    if (d.Phase==Stage.Win)
                    {
                        if (state.MoreLines) Right(T("继续"),BarMove.Continue);
                        else if (d.BackRoom)
                        {
                            Button(T("跟梵去房间"),697,1004,485,BarMove.Follow);
                            Button(T("返回当铺"),1223,1004,485,BarMove.Return);
                        }
                        else Right(T("返回当铺"),BarMove.Return);
                    }
                    if (d.Phase==Stage.Perdition)
                    {
                        if(d.Loss==LossState.SafeReturn)
                        {
                            Right(T("返回当铺"),BarMove.Return);
                            break;
                        }
                        bool frozen=d.Loss==LossState.Frozen;
                        Text(d.LossReason,960,170,1030,63,33,Gold);
                        Button(T("留下来（永劫沉沦，结束本局）"),frozen?627:960,1005,590,BarMove.Stay);
                        if (frozen) Button(T("推门离开（极寒冰狱，结束本局）"),1281,1005,652,BarMove.Ice);
                    }
                    break;
            }
        }
    }
}
