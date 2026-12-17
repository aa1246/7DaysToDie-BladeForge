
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
                Ensure(NativeHarvestActionFence.TryNativeInterval(-total,total,after-prior,limit,limit,
                    after==limit,out int before,out int current)&&before==prior&&current==after,"native interval");
            }
        }
        static bool Accepted(int hp,float total,int given,int cap,float reported,bool terminal)
            => NativeHarvestActionFence.TryNativeInterval(hp,total,given,cap,reported,terminal,out _,out _);
        Ensure(!Accepted(-40,40,int.MinValue,40,40,true),"negative increment rejected");
        Ensure(!Accepted(int.MinValue,float.PositiveInfinity,30,40,40,true),"overflow and infinity rejected");
        Ensure(!Accepted(-40,40,41,40,40,true),"not more than cumulative applied");
        Ensure(!Accepted(-39,39,10,40,40,true),"not finished on a nonterminal hit");
        Ensure(!Accepted(-39,39,1,40,39,false),"different native limit rejected");
        Ensure(!Accepted(0,0,1,40,40,false),"living/initial state rejected");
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
        int uninstalled=0;
        Ensure(ButcherHarvestInstall.Install(()=>true,()=>uninstalled++,null,()=>throw new Exception(),
            null,()=>throw new Exception())==default&&uninstalled==1,"absent routes never installed");
    }

    public static void Main()
    {
        CheckCaptureScope();
        CheckNativeIntervals();
        CheckInstallIsolation();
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
        Ensure(player.bag.Updates == 1 && manager.Syncs == 1, "one backpack update and native sync");
        Ensure(!Hit(player, once) && manager.Drops.Count == 1, "same terminal action cannot pay twice");

        grid.Items[1] = new ItemStack(new ItemValue(20), 1);
        Ensure(Hit(player, new CorpseOverflowEvent()) &&
              manager.Drops.Count == 2 && player.bag.Updates == 1 && manager.Syncs == 1,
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
        Ensure(grid[0]==null && manager.Drops.Count==3 && player.bag.Updates==1 && manager.Syncs==1,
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
        Console.WriteLine("Harvest interest, complete-corpse proof, and stock overflow: 125 baseline checks plus exhaustive stock-interval cases passed.");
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
    internal int Updates;
    internal void SetSlots(ItemStack[] slots,bool _resize) { ItemGrid.Items = slots; ++Updates; }
}
sealed class Grid
{
    internal readonly bool[] Lock = new bool[2];
    internal ItemStack[] Items = new ItemStack[2];
    internal int Length => Items.Length;
    internal ItemStack this[int i] => Items[i];
    internal bool IsLocked(int i) => Lock[i];
    internal ItemStack[] CloneItems() => Items.Select(s => s == null ? null : new ItemStack(s.itemValue.Clone(),s.count)).ToArray();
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
    internal readonly int count;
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
