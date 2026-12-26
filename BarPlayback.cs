using System;

namespace SaturdayTrick
{
    // One input commits one move through HellBar.Play. Only the presentation is timed.
    internal enum BarBeat { Idle, Deal, Shuffle, Trick, Toast, Payout, Discard, Line }

    internal sealed class BarPlayback
    {
        readonly BarDuel table;
        readonly Func<BarMove,int,bool> play;
        internal BarBeat Beat { get; private set; }
        internal bool Busy => Beat != BarBeat.Idle;
        internal int BeforeCash, BeforeGuest, BeforePlayer, BeforeProgress;
        internal Card Played;
        internal int Selected;
        float elapsed, duration;
        bool fast;
        internal float Fraction => Busy ? Math.Min(1f,elapsed/duration) : 1f;

        internal BarPlayback(BarDuel table, Func<BarMove,int,bool> play)
        {
            this.table=table;
            this.play=play;
        }

        void Begin(BarBeat beat,float seconds)
        {
            Beat=beat;
            duration=seconds;
            elapsed=0;
        }

        internal bool Press(BarMove move,int slot,int cash)
        {
            if (Busy || move==BarMove.Preview || move==BarMove.BottleInfo) return false;
            var d=table.Match;
            BeforeCash=cash;
            BeforeGuest=d.Guest;
            BeforePlayer=d.Player;
            BeforeProgress=d.Progress;
            int card=move==BarMove.Card ? slot : move==BarMove.Pick ? table.Target : -1;
            Played=card>=0 && card<d.Hand.Count ? d.Hand[card] : Card.None;
            Selected=slot;
            if (!play(move,slot)) return false;
            fast=false;
            switch(move)
            {
                case BarMove.Pour: Begin(BarBeat.Shuffle,.76f);break;
                case BarMove.Swap:
                case BarMove.Agree:
                case BarMove.Next:
                    if (d.Phase==Stage.Bottles) Begin(BarBeat.Deal,.32f);
                    break;
                case BarMove.Pick when d.Phase!=Stage.Cups:
                    Begin(BarBeat.Toast,1.04f);break;
                case BarMove.Card:
                case BarMove.Pick:
                    if (Played!=Card.None && table.Target<0 && !d.CoinPending)
                        Begin(BarBeat.Trick,.48f);
                    break;
                case BarMove.Discard: Begin(BarBeat.Discard,.48f);break;
                case BarMove.Continue:
                    if(table.MoreLines) Begin(BarBeat.Line,2.4f);
                    break;
            }
            return true;
        }

        // Accelerate the current animation only. Never dispatch a choice on release.
        internal void Accelerate() { if (Busy) fast=true; }

        internal void Tick(float dt,int cash)
        {
            if (!Busy || dt<=0) return;
            elapsed+=dt*(fast?12f:1f);
            if (elapsed<duration) return;
            var finished=Beat;
            Beat=BarBeat.Idle;
            var d=table.Match;
            if (finished==BarBeat.Toast)
            {
                Begin(BarBeat.Payout,1.65f+.22f*d.Draws.Count);
                return;
            }
            if (finished==BarBeat.Payout && (d.Phase==Stage.Reveal || d.Phase==Stage.Tie))
                Press(d.Excess>0 ? BarMove.Hand : BarMove.Next,-1,cash);
            else if (finished==BarBeat.Discard && d.Phase==Stage.Reveal && d.Excess==0)
                Press(BarMove.Next,-1,cash);
            else if ((finished==BarBeat.Payout || finished==BarBeat.Line) && table.MoreLines)
                Press(BarMove.Continue,-1,cash);
        }
    }
}
