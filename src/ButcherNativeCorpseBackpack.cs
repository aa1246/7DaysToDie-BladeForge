using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    internal static class NativeCorpseBackpack
    {
        const string Container="DroppedLootContainer";
        static readonly string[] Items={"foodRawMeat","foodRottingFlesh","resourceAnimalFat","resourceLeather"};

        internal static bool TrySettleHostOverflow(CorpseOverflowEvent action,World world,EntityPlayerLocal local,HarvestReward extra)
            =>TrySettleOverflow(action,world,local,extra,false);

        internal static bool TrySettleRemoteOverflow(CorpseOverflowEvent action,World world,EntityPlayerLocal local,HarvestReward extra)
            =>extra.Meat==0&&TrySettleOverflow(action,world,local,extra,true);

        internal static bool TrySettleRemoteOverflow(CorpseOverflowEvent action,World world,EntityPlayerLocal local,HarvestReward extra,Func<bool> authorized)
            =>authorized!=null&&TrySettleOverflow(action,world,local,extra,true,authorized);

        static bool TrySettleOverflow(CorpseOverflowEvent action,World world,EntityPlayerLocal local,HarvestReward extra,bool remote,Func<bool> authorized=null)
        {
            if(action==null||world==null||GameManager.IsDedicatedServer||local==null||local.isEntityRemote||
               extra.Empty||extra.Meat is <0 or >3||extra.Rot is <0 or >10||extra.Fat is <0 or >10||
               extra.Leather is <0 or >10||
               (extra.Rot==0||extra.Fat==0||extra.Leather==0)&&(extra.Rot!=0||extra.Fat!=0||extra.Leather!=0))
                return false;
            var bag=local.bag;
            var grid=bag?.ItemGrid;
            bool SameBag()=>grid!=null&&grid.Length>0&&!local.IsDead()&&
                (remote?(authorized?.Invoke()??ButcherMapMultiplayer.CanObserve(local)):ConnectionManager.Instance?.IsServer==true)&&
                ReferenceEquals(GameManager.Instance?.World,world)&&
                ReferenceEquals(world.GetPrimaryPlayer(),local)&&ReferenceEquals(local.bag,bag)&&ReferenceEquals(bag.ItemGrid,grid);
            if(!SameBag())return false;
            return action.TrySettle(()=>{
                if(!SameBag())return false;
                if(!EntityClass.list.TryGetValue(Container.GetHashCode(),out var kind))return false;
                var loot=LootContainer.GetLootContainer(kind.Properties.GetString(EntityClass.PropLootList));
                if(loot==null||loot.size.x<=0||loot.size.y<=0)return false;
                long slots=(long)loot.size.x*loot.size.y;
                if(slots>int.MaxValue)return false;
                var counts=new[]{extra.Meat,extra.Rot,extra.Fat,extra.Leather};
                var values=new ItemValue[Items.Length];
                var capacities=new int[Items.Length];
                int worst=0;
                for(int k=0;k<counts.Length;k++)
                {
                    if(counts[k]==0)continue;
                    var value=ItemClass.GetItem(Items[k]);
                    if(value==null||value.type<=0||value.ItemClass==null)return false;
                    for(int j=0;j<k;j++)if(values[j]?.type==value.type)return false;
                    int cap=value.ItemClass.MaxCount;
                    if(cap<1||cap>65535||!new ItemStack(value,1).CanMoveTo(bag.StackLocation))return false;
                    values[k]=value;
                    capacities[k]=cap;
                    worst+=(counts[k]+cap-1)/cap;
                }
                // Check the maximum possible spill before any native bag mutation.
                if(worst>slots)return false;
                List<ItemStack> drops=null;
                for(int k=0;k<counts.Length;k++)
                {
                    int left=counts[k];
                    if(left==0)continue;
                    var stack=new ItemStack(values[k],left);
                    int cap=capacities[k];
                    // Use native per-slot functions: bulk AddItem/TryStackItem do not
                    // honor backpack locks, and the generic UI path touches the belt.
                    for(int i=0;i<grid.Length&&left>0;i++)
                    {
                        if(!SameBag())return false;
                        var slot=grid[i];
                        if(grid.IsLocked(i)||slot==null||slot.IsEmpty()||
                            !slot.itemValue.Equals(values[k])||!slot.CanStackPartlyWith(stack,out _))continue;
                        int moved=grid.ChangeCount(i,left); // native merges, caps and notifies
                        if(moved<0||moved>left)return false;
                        left-=moved;
                        stack.count=left;
                    }
                    for(int i=0;i<grid.Length&&left>0;i++)
                    {
                        if(!SameBag())return false;
                        var slot=grid[i];
                        if(grid.IsLocked(i)||(slot!=null&&!slot.IsEmpty()))continue;
                        int moved=Math.Min(left,cap);
                        grid.SetItem(i,new ItemStack(values[k],moved)); // native clones, binds and notifies
                        var placed=grid[i];
                        if(placed==null||placed.count!=moved||!placed.itemValue.Equals(values[k]))return false;
                        left-=moved;
                    }
                    while(left>0)
                    {
                        int n=Math.Min(left,cap);
                        (drops??=new List<ItemStack>(worst)).Add(new ItemStack(values[k],n));
                        left-=n;
                    }
                }
                if(drops!=null)
                {
                    if(!SameBag()||drops.Count>slots)return false;
                    GameManager.Instance.DropContentInLootContainerServer(local.entityId,Container,
                        local.GetDropPosition(),drops.ToArray(),_skipIfEmpty:true);
                }
                return true;
            });
        }
    }
}
