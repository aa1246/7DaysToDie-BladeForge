using System;
using System.Threading;

namespace BladeForgeButcherResearch
{
    // Scope of one completed original harvest. Once a native write has been
    // attempted, do not repeat it; its events may have already fired.
    internal sealed class CorpseOverflowEvent
    {
        int consumed;
        internal bool TrySettle(Func<bool> apply)
            =>apply!=null&&Interlocked.Exchange(ref consumed,1)==0&&apply();
    }
}
