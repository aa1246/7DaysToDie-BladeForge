using System;
using System.Collections.Generic;

namespace MaryBladeForge.Gameplay
{
    internal sealed class CombatProfileStatus
    {
        private readonly object sync=new object();
        private readonly Dictionary<string,bool> items=new Dictionary<string,bool>(StringComparer.Ordinal);
        internal bool Report(string name,bool isolated)
        {
            if(string.IsNullOrEmpty(name))return false;
            lock(sync) {
                if(items.TryGetValue(name,out bool prior)&&prior==isolated)return false;
                items[name]=isolated;return true;
            }
        }
        internal (int isolated,int fallback) Snapshot()
        {
            lock(sync) {
                int isolated=0;
                foreach(bool status in items.Values)if(status)isolated++;
                return (isolated,items.Count-isolated);
            }
        }
    }
}
