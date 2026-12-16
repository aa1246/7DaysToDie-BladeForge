using System;
using System.Runtime.CompilerServices;

namespace BladeForgeButcherResearch
{
    // Mirrors ownership, not the engine field itself. The adapter must call Observe
    // for every write at the pinned store, including mixed, healing and non-bleed sources.
    internal sealed class BleedCarryLedger
    {
        readonly ConditionalWeakTable<object,Row> rows = new();
        sealed class Row {internal CutKey? Owner; internal float Amount; internal long Sequence;}
        internal bool? Observe(object actualStats,long sequence,float before,float after,
            float effectMagnitude,int appliedStrength,CutKey? provenWriter)
        {
            if(actualStats==null||sequence<=0)return null;
            var row=rows.GetValue(actualStats,_=>new Row());
            lock(row) {
                // Late or duplicated stamps can't reestablish an older owner.
                if(sequence<=row.Sequence)return null;
                bool fieldsValid=float.IsFinite(before)&&float.IsFinite(after)&&
                    before>=0f&&before<1f&&after>=0f&&after<1f;
                float whole=before+effectMagnitude;
                // A caller needs both the original same-instance proof and the exact
                // stock float write. A sequence gap could hide an intervening writer.
                bool adjacent=row.Sequence>0&&sequence-row.Sequence==1;
                bool priorOwned=adjacent&&row.Owner.HasValue&&row.Owner==provenWriter&&
                    BitConverter.SingleToInt32Bits(before)==BitConverter.SingleToInt32Bits(row.Amount);
                bool carryOwned=fieldsValid&&(before==0f||priorOwned);
                row.Sequence=sequence;
                bool owned=carryOwned&&provenWriter.HasValue&&float.IsFinite(effectMagnitude)&&effectMagnitude>0&&
                    appliedStrength>=0&&float.IsFinite(whole)&&Math.Truncate(whole)==(double)appliedStrength&&
                    BitConverter.SingleToInt32Bits(whole-appliedStrength)==BitConverter.SingleToInt32Bits(after);
                row.Owner=owned?provenWriter:null;row.Amount=after;
                return owned;
            }
        }
    }
}
