
using System;
using System.Collections.Generic;
using System.Linq;
using BladeForgeButcherResearch;

static class BusySwingChecks
{
    static void Ensure(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
    }

    static bool Hit(EntityPlayerLocal player, CorpseOverflowEvent once)
    {
        return NativeCorpseBackpack.TrySettleHostOverflow(once, GameManager.Instance.World,
            player, new HarvestReward(0, 3, 4, 8));
    }

    static void CheckCaptureScope()
    {
        var row=0;
        foreach(var book3 in new[]{false,true})
        foreach(var book4 in new[]{false,true})
        foreach(var animal in new[]{false,true})
        foreach(var terminal in new[]{false,true})
        {
            // Bit order of the explicit expected table:
            // vol III, vol IV, stock animal, terminal.
            bool[] expected={false,false,false,false,false,true,false,true,
                             false,false,true,true,false,true,true,true};
            Ensure(ButcherHarvestInterest.ObserveEntity(book3,book4,animal,terminal)==expected[row++],
                "corpse capture scope "+row);
        }
        Ensure(!ButcherHarvestInterest.ObserveBlock(false)&&ButcherHarvestInterest.ObserveBlock(true),
            "only vol IV observes corpse blocks");
        foreach(bool natural in new[]{false,true})
        foreach(bool requested in new[]{false,true})
            Ensure(ButcherHarvestInterest.TrackMeat(natural,requested)==(natural&&requested),"only III can retain a receipt total");
        var stockCallback=false;
        Ensure(ButcherHarvestInterest.TryReportOnce(ref stockCallback),"stock callback reports once");
        Ensure(!ButcherHarvestInterest.TryReportOnce(ref stockCallback),"duplicate callback cannot reuse the same native proof");
        var fence=new NativeHarvestActionFence();
        Ensure(fence.Observe(40,50,50,true)&&fence.Closed&&!fence.Exact,"IV terminal-only event accepted");
        Ensure(!fence.Observe(40,50,50,true),"IV terminal duplicate not accepted");
        Ensure(CleanCut.AdditionalRawMeat(8,true,true,true,true,true,fence.Exact)==0,
            "late reader cannot claim unobserved III meat");
        var full=new NativeHarvestActionFence();
        Ensure(full.Observe(0,40,50,false)&&full.Observe(40,50,50,true)&&full.Exact,
            "III still observes the whole animal");
        Ensure(CleanCut.AdditionalRawMeat(8,true,true,true,true,true,full.Exact)==3,
            "full original meat bonus unchanged");
    }

    static void CheckNativeIntervals()
    {
        for(int limit=1;limit<=50;limit++)
        for(int total=1;total<=limit+6;total++)
        {
            int after=Math.Min(total,limit);
            for(int prior=0;prior<after;prior++)
            {
                Ensure(ButcherStockCorpseRules.Capture(-total,total,after-prior,limit,limit,
                    after==limit,out int before,out int current)&&before==prior&&current==after,"native interval");
            }
        }
        static bool Accepted(int hp,float total,int given,int cap,float reported,bool terminal)
            => ButcherStockCorpseRules.Capture(hp,total,given,cap,reported,terminal,out _,out _);
        Ensure(!Accepted(-40,40,int.MinValue,40,40,true),"negative increment rejected");
        Ensure(!Accepted(int.MinValue,float.PositiveInfinity,30,40,40,true),"overflow and infinity rejected");
        Ensure(!Accepted(-40,40,41,40,40,true),"not more than cumulative applied");
        Ensure(!Accepted(-39,39,10,40,40,true),"not finished on a nonterminal hit");
        Ensure(!Accepted(-39,39,1,40,39,false),"different native limit rejected");
        Ensure(!Accepted(0,0,1,40,40,false),"living/initial state rejected");
        Ensure(!Accepted(-40,40,0,40,40,true),"already spent body and passive removal do not complete an action");
        Ensure(ButcherStockCorpseRules.CorpsesTool(4.5f)&&ButcherStockCorpseRules.CorpsesTool(5f)&&
            ButcherStockCorpseRules.CorpsesTool(4.7f)&&!ButcherStockCorpseRules.ResourceYield(0f),
            "stock bone knife, hunting knife and machete have damage but zero base Butcher yield");
        Ensure(ButcherStockCorpseRules.SameAction(-19,-42,40,19,40),"one real terminal strike retains native overflow");
        Ensure(!ButcherStockCorpseRules.SameAction(-40,-42,40,19,40),"stale last-hit details cannot revive a finished body");
        Ensure(!ButcherStockCorpseRules.SameAction(-19,-19,40,19,40),"no native damage never consumes a corpse");
        Ensure(!ButcherStockCorpseRules.SameAction(1,-40,40,0,40),"living pre-hit value is not a corpse");
        Ensure(!ButcherStockCorpseRules.CorpsesTool(1f)&&!ButcherStockCorpseRules.CorpsesTool(float.PositiveInfinity)&&
            !ButcherStockCorpseRules.CorpsesTool(float.NaN),"ordinary, invalid or nonfinite damage bonuses do not qualify");
    }

    static void CheckExactStockMaterialReceipts()
    {
        int scenarios=0;
        for(int total=1;total<=50;total++)
        for(int left=0;left<=total;left++)
        for(int flags=0;flags<4;flags++)
        {
            bool rawBag=(flags&1)!=0,rawDrop=(flags&2)!=0;
            var receipt=new ButcherStockHarvestReceipt();
            receipt.Add(total,left,left==0,rawBag);
            if(left>0)receipt.Drop(left,rawDrop);
            Ensure(receipt.TryRead(true,out var actual)&&actual==(rawBag?total-left:0)+(rawDrop?left:0),
                "reconcile the actual original bag and drop item types independently");
            if(left>0){
                receipt.Drop(left,rawDrop);
                Ensure(!receipt.TryRead(true,out _),"a second drop is not counted");
            }
            scenarios++;
        }
        var missed=new ButcherStockHarvestReceipt();
        Ensure(missed.TryRead(false,out var noMeat)&&noMeat==0&&!missed.TryRead(true,out _),"native RNG failure is not harvest");
        missed.Add(8,3,false,true);
        Ensure(!missed.TryRead(true,out _),"claimed overflow must have an original drop");
        missed.Drop(4,true);
        Ensure(!missed.TryRead(true,out _),"unmatched overflow cannot count as original meat");
        var invalid=new ButcherStockHarvestReceipt();
        invalid.Add(8,3,true,true);
        Ensure(!invalid.TryRead(true,out _),"an inconsistent native handoff is uncertain");
        Console.WriteLine($"{scenarios} exact stock harvest receipt scenarios passed.");
    }

    static void CheckNativeCorpseBlockTransition()
    {
        Ensure(ButcherStockCorpseRules.StockBlockFinished(50,50,18,0,true),"native removed stock corpse");
        Ensure(ButcherStockCorpseRules.StockBlockFinished(50,50,18,22,false),"native replaced stock corpse with remains");
        Ensure(!ButcherStockCorpseRules.StockBlockFinished(50,50,18,18,false),"native Keep is not a harvest even when it reports max damage");
        Ensure(!ButcherStockCorpseRules.StockBlockFinished(49,50,18,0,true),"partial damage plus independent removal is not a harvest");
        Ensure(!ButcherStockCorpseRules.StockBlockFinished(50,50,0,22,false),"no original corpse");
    }

    static void CheckStockDeferredCallback()
    {
        int original=0, verified=0;
        var corpse=new object();
        var next=new object();
        var action=ButcherStockDeferredHarvest.Wrap(()=>original++,corpse,(proof,call)=>{
            Ensure(ReferenceEquals(proof,corpse),"only exact native proof");
            verified++;
            call();
        });
        Ensure(original==0&&verified==0,"mod does not start or hurry the stock coroutine");
        action();
        action();
        Ensure(original==2&&verified==1,"native always runs, proof only attaches once");
        Action throwing=()=>{original++;throw new InvalidOperationException("stock failure");};
        var bad=ButcherStockDeferredHarvest.Wrap(throwing,corpse,(proof,call)=>{verified++;call();});
        for(int i=0;i<2;i++){try{bad();}catch(InvalidOperationException){}}
        Ensure(original==4&&verified==2,"failed original callback cannot retry a proof");
        Ensure(ButcherStockDeferredHarvest.SameDeferredAction(corpse,corpse,18f,18f),"same native action can resume");
        Ensure(!ButcherStockDeferredHarvest.SameDeferredAction(corpse,next,18f,18f),"different action cannot resume");
        Ensure(!ButcherStockDeferredHarvest.SameDeferredAction(corpse,corpse,18f,19f),"reused action cannot inherit old proof");
        Ensure(!ButcherStockDeferredHarvest.SameDeferredAction(corpse,corpse,float.PositiveInfinity,float.PositiveInfinity),
            "invalid timestamp cannot claim deferred proof");
        for(int mask=0;mask<4;mask++)
        {
            bool defer=(mask&1)!=0,terminal=(mask&2)!=0;
            Ensure(ButcherStockDeferredHarvest.CanUseCorpse(corpse,corpse,defer,terminal),"correct live instance");
            Ensure(!ButcherStockDeferredHarvest.CanUseCorpse(next,corpse,defer,terminal),"reused id is never same body");
            Ensure(ButcherStockDeferredHarvest.CanUseCorpse(null,corpse,defer,terminal)==(defer&&terminal),
                "original consumed corpse accepted only in the matching delayed terminal action");
        }
    }

    static void CheckInstallIsolation()
    {
        for (int common=0;common<3;common++)
        for (int entity=0;entity<3;entity++)
        for (int block=0;block<3;block++)
        {
            int uc=0,ue=0,ub=0,ec=0,bc=0;
            bool Attempt(int value) => value==2 ? throw new InvalidOperationException() : value==1;
            var actual=ButcherHarvestInstall.Install(()=>Attempt(common),()=>uc++,
                ()=>{ec++;return Attempt(entity);},()=>ue++,
                ()=>{bc++;return Attempt(block);},()=>ub++);
            Ensure(actual==(common==1&&entity==1,common==1&&block==1),"independent routes");
            Ensure(ec==(common==1?1:0)&&bc==ec,"neither route starts without common hook");
            Ensure(uc==(actual.entity||actual.block?0:1)&&ue==(common==1&&entity!=1?1:0)&&
                ub==(common==1&&block!=1?1:0),"only failed owner removed");
        }
        for(int entity=0;entity<2;entity++)
        for(int receipt=0;receipt<3;receipt++)
        {
            int calls=0,undo=0;
            bool available=ButcherHarvestInstall.InstallOptionalReceipt(entity==1,()=>{
                calls++;
                if(receipt==2)throw new InvalidOperationException();
                return receipt==1;
            },()=>undo++);
            Ensure(available==(entity==1&&receipt==1),"receipt may fall back separately from IV");
            Ensure(calls==entity&&undo==(entity==1&&receipt!=1?1:0),"only receipt hook is attempted and rolled back");
        }
        int uninstalled=0;
        Ensure(ButcherHarvestInstall.Install(()=>true,()=>uninstalled++,null,()=>throw new Exception(),
            null,()=>throw new Exception())==default&&uninstalled==1,"absent routes never installed");
    }

    static void CheckNativeDeliveryConservation()
    {
        var rng=new Random(7119);
        for(int trial=0;trial<1200;trial++)
        {
            int cap=ItemClass.Model.MaxCount=rng.Next(1,101);
            LootContainer.Size=(8,8);
            var player=new EntityPlayerLocal();
            var world=new World{Player=player};
            var manager=GameManager.Instance=new GameManager{World=world};
            var grid=player.bag.ItemGrid=new Grid(12);
            for(int i=0;i<grid.Length;i++)
            {
                int type=rng.Next(0,6);
                grid.Items[i]=type==0?null:new ItemStack(new ItemValue(type),rng.Next(1,cap+1));
                grid.Lock[i]=rng.Next(0,4)==0;
            }
            int[] total(ItemStack[] items)=>Enumerable.Range(1,5).Select(type=>
                items.Where(x=>x?.itemValue.type==type).Sum(x=>x.count)).ToArray();
            var before=total(grid.Items);
            var locked=grid.Items.Select(s=>s==null?null:new ItemStack(s.itemValue.Clone(),s.count)).ToArray();
            var reward=new HarvestReward(rng.Next(0,4),rng.Next(1,11),rng.Next(1,11),rng.Next(1,11));
            var expected=new[]{reward.Meat,reward.Rot,reward.Fat,reward.Leather,0};
            var action=new CorpseOverflowEvent();
            Ensure(NativeCorpseBackpack.TrySettleHostOverflow(action,world,player,reward),"one native delivery");
            Ensure(!NativeCorpseBackpack.TrySettleHostOverflow(action,world,player,reward),"repeat cannot pay");
            var got=total(grid.Items);
            var spill=total(manager.Drops.SingleOrDefault()??Array.Empty<ItemStack>());
            for(int i=0;i<expected.Length;i++)
                Ensure(got[i]+spill[i]-before[i]==expected[i],"native bag and one spill conserve each material");
            for(int i=0;i<grid.Length;i++)
                if(grid.Lock[i]||locked[i]?.itemValue.type==5)
                    Ensure(Equals(grid.Items[i],locked[i]),"locked and unrelated slots do not change");
            Ensure(manager.Drops.Count<=1&&manager.Syncs==0&&
                manager.Drops.SelectMany(x=>x).All(x=>x.count>0&&x.count<=cap),
                "at most one bag, no manual sync and native stack limits");
        }
        ItemClass.Model.MaxCount=100;
        LootContainer.Size=(3,3);
        Console.WriteLine("1,200 seeded native-slot delivery simulations passed.");
    }

    public static void Main()
    {
        CheckCaptureScope();
        CheckNativeIntervals();
        CheckStockDeferredCallback();
        CheckNativeCorpseBlockTransition();
        CheckExactStockMaterialReceipts();
        CheckInstallIsolation();
        CheckNativeDeliveryConservation();
        var player = new EntityPlayerLocal();
        var world = new World { Player = player };
        var manager = new GameManager { World = world };
        GameManager.Instance = manager;
        var grid = player.bag.ItemGrid;
        grid.Items[0] = new ItemStack(new ItemValue(3), 98);
        grid.Items[1] = new ItemStack(new ItemValue(2), 5);
        grid.Lock[1] = true;
        var once = new CorpseOverflowEvent();
        Ensure(player.inventory.IsHoldingItemActionRunning(), "simulate unfinished native swing");
        Ensure(Hit(player, once), "terminal harvest pays while the swing is in progress");
        Ensure(grid[0].count == 100, "fat filled the available capacity");
        Ensure(grid[1].count == 5, "locked stack untouched");
        Ensure(player.inventory.IsHoldingItemActionRunning(), "held action untouched");
        Ensure(manager.Drops.Count == 1 && manager.LastDropName == "DroppedLootContainer" &&
               manager.LastDropPosition == player.GetDropPosition(), "one stock bag at the stock position");
        Ensure(manager.Drops[0].Select(x => (x.itemValue.type, x.count))
            .SequenceEqual(new[]{(2,3),(3,2),(4,8)}), "one bag contains all exact material overflow");
        Ensure(player.bag.ItemGrid.Updates == 1 && manager.Syncs == 0, "native slot notification only; no manual sync");
        Ensure(!Hit(player, once) && manager.Drops.Count == 1, "same terminal action cannot pay twice");

        grid.Items[1] = new ItemStack(new ItemValue(20), 1);
        Ensure(Hit(player, new CorpseOverflowEvent()) &&
              manager.Drops.Count == 2 && player.bag.ItemGrid.Updates == 1 && manager.Syncs == 0,
              "completely full bag gets one ground package and no backpack event");
        ItemClass.Model.MaxCount = 2;
        Ensure(Hit(player, new CorpseOverflowEvent()), "one bag accepts re-stacked overflow");
        var split = manager.Drops.Last();
        Ensure(manager.Drops.Count == 3 && split.Length == 8, "all split stacks are in exactly one native bag");
        Ensure(split.All(i => i.count is >0 and <=2), "no oversized native stacks");
        Ensure(split.GroupBy(i => i.itemValue.type).Select(g => (g.Key,g.Sum(i => i.count)))
            .SequenceEqual(new[]{(2,3),(3,4),(4,8)}), "split keeps all exact amounts");
        LootContainer.Size = (2,2);
        grid.Items[0] = null; // would admit 2 rotten meat if an unsafe partial write were allowed
        Ensure(!Hit(player, new CorpseOverflowEvent()), "undersized bag rejected before any payout");
        Ensure(grid[0]==null && manager.Drops.Count==3 && player.bag.ItemGrid.Updates==1 && manager.Syncs==0,
            "no partial inventory edit or second bag on rejection");
        ItemClass.Model.MaxCount = 100;
        LootContainer.Size = (65536,65536);
        Ensure(!Hit(player, new CorpseOverflowEvent())&&grid[0]==null&&manager.Drops.Count==3,
            "reject values that overflow original container size before payout");
        LootContainer.Size = (3,3);
        ItemStack.NoBackpackType = 2;
        Ensure(!Hit(player, new CorpseOverflowEvent())&&grid[0]==null&&manager.Drops.Count==3,
            "native backpack movement restrictions fail closed before inventory and ground writes");
        ItemStack.NoBackpackType = 0;
        player.isEntityRemote = true;
        Ensure(!Hit(player, new CorpseOverflowEvent()), "remote actor cannot trigger payout");
        player.isEntityRemote = false;
        GameManager.IsDedicatedServer = true;
        Ensure(!Hit(player, new CorpseOverflowEvent()), "dedicated unchanged");
        GameManager.IsDedicatedServer = false;
        ConnectionManager.Instance.IsServer = false;
        Ensure(!Hit(player, new CorpseOverflowEvent()), "non-host unchanged");
        Console.WriteLine("Harvest interest, stock termination, delay, and native-slot overflow checks passed.");
    }
}

sealed class World
{
    internal EntityPlayerLocal Player;
    internal EntityPlayerLocal GetPrimaryPlayer() => Player;
}
sealed class ConnectionManager { internal static ConnectionManager Instance = new(); internal bool IsServer = true; }
sealed class GameManager
{
    internal static GameManager Instance;
    internal static bool IsDedicatedServer;
    internal World World;
    internal readonly List<ItemStack[]> Drops = new();
    internal int Syncs, LastDropPosition;
    internal string LastDropName;
    internal void DropContentInLootContainerServer(int id, string kind, int pos, ItemStack[] drops, bool _skipIfEmpty)
    {
        LastDropName = kind; LastDropPosition = pos; Drops.Add(drops);
    }
    internal void TriggerSendOfLocalPlayerDataFile(float d) => ++Syncs;
}
sealed class EntityPlayerLocal
{
    internal bool isEntityRemote;
    internal int entityId = 10;
    internal Inventory inventory = new();
    internal Bag bag = new();
    internal bool IsDead() => false;
    internal int GetDropPosition() => 101;
}
sealed class Inventory { internal bool IsHoldingItemActionRunning() => true; }
sealed class Bag
{
    internal Grid ItemGrid = new();
    internal int StackLocation => 1;

}
sealed class Grid
{
    internal readonly bool[] Lock;
    internal ItemStack[] Items;
    internal Grid(int size=2){Lock=new bool[size];Items=new ItemStack[size];}
    internal int Length => Items.Length;
    internal ItemStack this[int i] => Items[i];
    internal bool IsLocked(int i) => Lock[i];
    internal int Updates;
    internal int ChangeCount(int i,int delta)
    {
        if(Lock[i])throw new Exception("caller touched a locked slot");
        var slot=Items[i];
        int moved=Math.Max(0,Math.Min(delta,slot.itemValue.ItemClass.MaxCount-slot.count));
        if(moved>0){slot.count+=moved;Updates++;}
        return moved;
    }
    internal void SetItem(int i,ItemStack value)
    {
        if(Lock[i])throw new Exception("caller touched a locked slot");
        Items[i]=new ItemStack(value.itemValue.Clone(),value.count);
        Updates++;
    }
}
sealed class ItemClass
{
    internal static ItemClass Model = new();
    internal int MaxCount = 100;
    internal static ItemValue GetItem(string name) => new(Array.IndexOf(
        new[]{"foodRawMeat","foodRottingFlesh","resourceAnimalFat","resourceLeather"}, name)+1);
}
sealed class ItemValue
{
    internal ItemValue(int t) {type=t;}
    internal readonly int type;
    internal ItemClass ItemClass => ItemClass.Model;
    internal ItemValue Clone() => new(type);
    public override bool Equals(object o) => o is ItemValue v && v.type==type;
    public override int GetHashCode() => type;
}
sealed class ItemStack
{
    internal static int NoBackpackType;
    internal bool CanMoveTo(int location) => location!=1||itemValue.type!=NoBackpackType;
    internal ItemStack(ItemValue v, int n) {itemValue=v;count=n;}
    internal readonly ItemValue itemValue;
    internal int count;
    internal bool CanStackPartlyWith(ItemStack other,out int moved)
    {
        moved=itemValue.Equals(other.itemValue)?Math.Max(0,Math.Min(other.count,itemValue.ItemClass.MaxCount-count)):0;
        return moved>0;
    }
    internal bool IsEmpty() => count==0;
    public override bool Equals(object o) => o is ItemStack s && s.count==count && s.itemValue.Equals(itemValue);
    public override int GetHashCode() => HashCode.Combine(count,itemValue);
}
sealed class EntityClass
{
    internal const string PropLootList = "LootList";
    internal static readonly Dictionary<int,EntityClass> list = new(){{"DroppedLootContainer".GetHashCode(), new()}};
    internal P Properties = new();
    internal sealed class P { internal string GetString(string s) => s; }
}
sealed class LootContainer
{
    internal static LootContainer GetLootContainer(string s) => new();
    internal static (int x,int y) Size = (3,3);
    internal (int x,int y) size => Size;
}


// Existing inventory simulation exercises the local path. Remote delivery
// and authenticated receipt behavior are covered by the map adapter tests.
namespace BladeForgeButcherResearch {
    internal static class ButcherMapMultiplayer {
        internal static bool CanObserve(EntityPlayerLocal player)=>false;
    }
}
