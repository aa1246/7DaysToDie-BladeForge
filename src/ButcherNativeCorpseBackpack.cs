using System;

namespace BladeForgeButcherResearch
{
    // Native client end of a future authenticated server delivery. No IModApi,
    // no untrusted packet registration, and no edits to server-side player files.
    internal static class NativeCorpseBackpack
    {
        static readonly string[] Items = {
            "foodRawMeat", "foodRottingFlesh", "resourceAnimalFat", "resourceLeather"
        };
        // Only a trusted native local-host terminal event may call this.
        // Do not enable for a remote client or use incoming damage as evidence.
        internal static bool TrySettleHostOverflow(CorpseOverflowEvent nativeEvent,
            World world,EntityPlayerLocal local,HarvestReward extra)
        {
            if(nativeEvent==null||world==null||ConnectionManager.Instance?.IsServer!=true||
                !ReferenceEquals(GameManager.Instance?.World,world))return false;
            return WithBag(local,extra,(read,cap,replace)=>nativeEvent.TrySettle(read(),extra,cap,
                (before,split)=>replace(before,split.Slots,split.Overflow))
                ?DeliveryResult.Applied:DeliveryResult.Uncertain)==DeliveryResult.Applied;
        }

        delegate DeliveryResult BagAction(Func<RewardSlot[]> read,Func<RewardMaterial,int> cap,
            Func<RewardSlot[],RewardSlot[],HarvestReward,bool> replace);

        static DeliveryResult WithBag(EntityPlayerLocal local,HarvestReward extra,BagAction apply)
        {
            if(local==null||GameManager.IsDedicatedServer||
                !ReferenceEquals(GameManager.Instance?.World?.GetPrimaryPlayer(),local)||
                local.IsDead()||local.isEntityRemote)return DeliveryResult.Rejected;
            // HarvestOnAttack finishes within the native swing for a held tool.
            // That still-running action owns the toolbelt, not the backpack grid.
            // Revalidate the backpack grid below; never reconcile the held item.
            var bag=local.bag;var grid=bag?.ItemGrid;
            if(grid==null||grid.Length<=0||grid.Length>512)return DeliveryResult.Deferred;
            int[] requested={extra.Meat,extra.Rot,extra.Fat,extra.Leather};
            var values=new ItemValue[Items.Length];
            for(int k=0;k<values.Length;k++){
                values[k]=ItemClass.GetItem(Items[k]);
                if(values[k]==null||values[k].type<=0||values[k].ItemClass==null)
                    return DeliveryResult.Deferred;
                for(int j=0;j<k;j++)if(values[j].type==values[k].type)return DeliveryResult.Deferred;
                // Stock Bag.AddItem checks this before moving items. SetSlots is
                // a raw batch write and would otherwise bypass the restriction.
                if(requested[k]>0&&!new ItemStack(values[k],1).CanMoveTo(bag.StackLocation))
                    return DeliveryResult.Rejected;
            }
            var before=grid.CloneItems();
            var locks=new bool[before.Length];
            RewardMaterial Classify(ItemStack item)
            {
                if(item?.itemValue==null||item.IsEmpty())return 0;
                for(int k=0;k<values.Length;k++)
                    if(item.itemValue.type==values[k].type)return (RewardMaterial)(k+1);
                return 0;
            }
            RewardSlot[] Read()
            {
                var result=new RewardSlot[before.Length];
                for(int i=0;i<result.Length;i++){
                    var item=before[i];locks[i]=grid.IsLocked(i);
                    bool empty=item==null||item.IsEmpty();
                    var material=empty?0:Classify(item);
                    // Only merge stacks exactly matching an original plain value.
                    bool plain=empty||(material!=0&&item.itemValue.Equals(values[(int)material-1]));
                    result[i]=new RewardSlot(material,empty?0:item.count,plain,!locks[i]);
                }
                return result;
            }
            int Capacity(RewardMaterial m)=>values[(int)m-1].ItemClass.MaxCount;
            bool Replace(RewardSlot[] snapshot,RewardSlot[] planned,HarvestReward overflow)
            {
                if(!ReferenceEquals(GameManager.Instance?.World?.GetPrimaryPlayer(),local)||
                   !ReferenceEquals(local.bag,bag)||!ReferenceEquals(bag.ItemGrid,grid)||
                   grid.Length!=before.Length||local.IsDead())
                    return false;
                var replacement=new ItemStack[before.Length];
                bool inventoryChanged=false;
                const string Container="DroppedLootContainer"; // original player inventory spill
                System.Collections.Generic.List<ItemStack> drops=null;
                if(!overflow.Empty)
                {
                    if(ConnectionManager.Instance?.IsServer!=true||
                       !EntityClass.list.TryGetValue(Container.GetHashCode(),out var kind))return false;
                    var loot=LootContainer.GetLootContainer(kind.Properties.GetString(EntityClass.PropLootList));
                    if(loot==null)return false;
                    int[] counts={overflow.Meat,overflow.Rot,overflow.Fat,overflow.Leather};
                    if(loot.size.x<=0||loot.size.y<=0)return false;
                    long dropSlots=(long)loot.size.x*loot.size.y;
                    if(dropSlots>int.MaxValue)return false; // stock uses an int slot count
                    drops=new(4);
                    for(int k=0;k<counts.Length;k++)
                    {
                        int left=counts[k];
                        if(left<=0)continue;
                        int ceiling=values[k].ItemClass.MaxCount;
                        if(ceiling<1||ceiling>65535)return false;
                        while(left>0)
                        {
                            // Respect packs with reduced native stack sizes, still using
                            // one vanilla bag. Capacity failure occurs before any bag write.
                            if(drops.Count>=dropSlots)return false;
                            int count=Math.Min(left,ceiling);
                            drops.Add(new ItemStack(values[k].Clone(),count));
                            left-=count;
                        }
                    }
                }
                for(int i=0;i<before.Length;i++){
                    if(grid.IsLocked(i)!=locks[i]||!Equals(grid[i],before[i]))return false;
                    if(snapshot[i]==planned[i])replacement[i]=before[i];
                    else {
                        if(locks[i]||planned[i].Material==0||planned[i].Count<=0)return false;
                        inventoryChanged=true;
                        replacement[i]=new ItemStack(values[(int)planned[i].Material-1].Clone(),planned[i].Count);
                    }
                }
                // Stock batching suppresses individual slot callbacks and broadcasts a
                // single backpack change. A throw after entering here isn't replayed.
                if(inventoryChanged)
                {
                    bag.SetSlots(replacement,_resize:false);
                    for(int i=0;i<replacement.Length;i++)if(!Equals(grid[i],replacement[i]))return false;
                }
                if(drops!=null)GameManager.Instance.DropContentInLootContainerServer(local.entityId,
                    Container,local.GetDropPosition(),drops.ToArray(),_skipIfEmpty:true);
                if(inventoryChanged)GameManager.Instance.TriggerSendOfLocalPlayerDataFile(0.1f);
                return true; // in-memory native calls; not a durable save acknowledgement
            }
            return apply(Read,Capacity,Replace);
        }
    }
}
