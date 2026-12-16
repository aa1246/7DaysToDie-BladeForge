using System;
using System.Collections.Generic;

// Owns at most capacity observed numeric IDs. Removed entries intentionally remain
// tombstones: assuming retirement from loss/replacement of an object could reopen a
// still-living saved animal when its chunk reloads. Stop observing unknowns at capacity.
internal sealed class NativeInstanceFence<T> where T:class
{
    private readonly int capacity;
    private readonly Dictionary<int,WeakReference<T>> ids=new();
    private readonly object sync=new();

    internal NativeInstanceFence(int maxIds)
    {
        if(maxIds<=0)throw new ArgumentOutOfRangeException(nameof(maxIds));
        capacity=maxIds;
    }
    internal bool TryRecord(int id,T exact)
    {
        if(id<=0||ReferenceEquals(exact,null)) return false;
        lock(sync)
        {
            if(ids.ContainsKey(id)||ids.Count>=capacity)return false;
            ids.Add(id,new WeakReference<T>(exact));
            return true;
        }
    }
    internal bool IsObserved(int id,T exact)
    {
        if(id<=0||ReferenceEquals(exact,null)) return false;
        lock(sync)
            return ids.TryGetValue(id,out var w)&&w.TryGetTarget(out var earlier)&&ReferenceEquals(earlier,exact);
    }
    internal void MarkRemoved(int id,T exact)
    {
        if(id<=0||ReferenceEquals(exact,null)) return;
        lock(sync)
        {
            if(ids.TryGetValue(id,out var w)&&w.TryGetTarget(out var earlier)&&ReferenceEquals(earlier,exact))
                w.SetTarget(null); // Even a later reference of this entity must not be recognized after unload.
        }
    }
}
