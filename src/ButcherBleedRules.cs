using System;

namespace BladeForgeButcherResearch
{
    // Bounded by the native zombie object, with no episode archive or sweep.
    internal sealed class ButcherBleedRules
    {
        internal const long WindowMs=2500;
        long prior=-1;
        bool armed;
        internal void ResetEpisode(){prior=-1;armed=false;}
        internal void Hit(long now)
        {
            if(now<0)return;
            if(prior>=0&&now>=prior&&now-prior<=WindowMs)armed=true;
            prior=now;
        }
        internal int Tick(int stock,float activeLayers,bool exactCarry)
        {
            if(!armed||stock<=0)return stock;
            armed=false;prior=-1;
            if(!exactCarry||!float.IsFinite(activeLayers)||activeLayers<1||MathF.Truncate(activeLayers)!=activeLayers)
                return stock;
            // Stock buffInjuryBleeding uses bleedCounter as its layer count.
            // Boost the actual native tick by 50% per layer, without adding
            // layers, changing the tick interval, or altering native carry.
            double extra=Math.Floor(stock*(double)activeLayers/2);
            return stock+(int)Math.Min(int.MaxValue-stock,extra);
        }
        internal enum AddDecision { None, Begin, Invalidate }

        // Only an absent native buff may start an episode. Original AddBuff can
        // reactivate an existing removed instance and still return Added.
        internal static AddDecision ObserveAdd(bool hasLane,bool ours,bool noPreviousInstance,
            bool sameLaneBuff,bool samePreviousBuff,bool sameOwner)
        {
            if(ours&&noPreviousInstance&&!sameLaneBuff)return AddDecision.Begin;
            if(!hasLane)return AddDecision.None;
            return ours&&sameLaneBuff&&samePreviousBuff&&sameOwner?AddDecision.None:AddDecision.Invalidate;
        }

        internal static bool OwnsStock(float before,float after,float magnitude,int stock,bool precedingSame)
        {
            if(!(before>=0&&before<1&&after>=0&&after<1&&magnitude>0)||
                float.IsInfinity(magnitude)||stock<0||(before!=0&&!precedingSame))return false;
            float whole=before+magnitude;
            return Math.Truncate(whole)==stock&&
                BitConverter.SingleToInt32Bits(whole-stock)==BitConverter.SingleToInt32Bits(after);
        }
    }
}
