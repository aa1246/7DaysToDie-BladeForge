using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HarmonyLib;
using UnityEngine;

namespace BladeForgeButcherResearch;
internal static class ButcherMapMultiplayer
{
    internal const string Marker="buffMaryBladeButcherMapRemoteV1";
    const string PatchId="aa1246.mary.bladeforge.butcher.map.remote";
    static readonly ConditionalWeakTable<ClientInfo,ButcherMapReceipt> Receipts=new();
    static readonly System.Random Material=new();
    static readonly System.Diagnostics.Stopwatch Clock=System.Diagnostics.Stopwatch.StartNew();
    static readonly MethodInfo Native=AccessTools.DeclaredMethod(typeof(GameManager),nameof(GameManager.ChangeBlocks),
        new[]{typeof(PlatformUserIdentifierAbs),typeof(List<BlockChangeInfo>)});
    static int thread;
    static bool enabled,rewritten;
    internal static bool Enabled=>enabled&&Mapped();
    sealed record Frame(ClientInfo Peer,EntityPlayer Player,Chunk Chunk,BlockValueRef At,ButcherMapReceipt.Stamp Stamp);

    internal static bool TryInstall()
    {
        var stock=AccessTools.DeclaredMethod(typeof(NetPackageSetBlock),nameof(NetPackageSetBlock.ProcessPackage),
            new[]{typeof(World),typeof(GameManager)});
        var il=stock?.GetMethodBody()?.GetILAsByteArray();
        if(Native==null||il==null)return false;
        using var sha=SHA256.Create();
        if(BitConverter.ToString(sha.ComputeHash(il)).Replace("-","").ToLowerInvariant()!=
             "1eb5a8029bab18af17a5de062b19de36444c2f322229cf7f7a82db80af51ce93")return false;
        var h=new Harmony(PatchId);
        try {
            thread=Environment.CurrentManagedThreadId;
            h.Patch(stock,transpiler:new HarmonyMethod(typeof(ButcherMapMultiplayer),nameof(Rewrite)));
            if(rewritten)return enabled=true;
        }catch(Exception){}
        h.UnpatchSelf();
        return false;
    }
    static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var sites=code.Select((c,i)=>(c,i)).Where(x=>x.c.opcode==OpCodes.Callvirt&&Equals(x.c.operand,Native)).ToArray();
        rewritten=false;
        if(sites.Length!=1||sites[0].c.blocks.Count!=0)return code;
        var spot=sites[0];
        spot.c.opcode=OpCodes.Ldarg_0;spot.c.operand=null;
        code.Insert(spot.i+1,new CodeInstruction(OpCodes.Ldarg_1));
        code.Insert(spot.i+2,new CodeInstruction(OpCodes.Call,
            AccessTools.DeclaredMethod(typeof(ButcherMapMultiplayer),nameof(ObserveStock))));
        rewritten=true;
        return code;
    }
    internal static bool Current(World w,GameManager manager)=>
        enabled&&Environment.CurrentManagedThreadId==thread&&w!=null&&manager!=null&&
        !w.IsEditor()&&ReferenceEquals(manager,GameManager.Instance)&&ReferenceEquals(w,manager.World);
    static bool Mapped()
    {
        try{return NetPackageManager.packageClassToPackageId?.ContainsKey(typeof(NetPackageMaryBladeMapHarvest))==true;}
        catch{return false;}
    }
    static bool Book(EntityPlayer p)=>p?.Progression?.GetProgressionValue(ButcherHarvestInterest.Book4)?.Level==1;
    internal static bool CanObserve(EntityPlayerLocal p)=>Guest(p)&&Book(p)&&ButcherMeal.HostEnablesRemote(Marker);
    internal static bool Guest(EntityPlayerLocal p)=>
        p!=null&&!p.IsDead()&&!p.isEntityRemote&&Current(p.world,GameManager.Instance)&&
        ReferenceEquals(p.world.GetPrimaryPlayer(),p)&&p.world.IsRemote()&&Mapped();

    internal static void Report(NativeCorpseBlockHarvest.Evidence block)
    {
        if(!CanObserve(block.Owner)||!block.StillRemoved()||!block.At.TryGetBlockPos(out var pos))return;
        var stamp=new ButcherMapReceipt.Stamp(pos.x,pos.y,pos.z,block.Before,block.Replacement);
        ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>().Completion(stamp));
    }

    internal static EntityPlayer Remote(World world,ClientInfo peer,bool requireBook4=true)
    {
        var connection=ConnectionManager.Instance;
        if(world==null||world.IsRemote()||connection?.IsServer!=true||peer==null||!peer.loginDone||
            !peer.bAttachedToEntity||peer.entityId<=0||!ReferenceEquals(connection.Clients.ForEntityId(peer.entityId),peer))
            return null;
        return world.GetEntity(peer.entityId) is EntityPlayer player&&player.isEntityRemote&&!player.IsDead()&&(!requireBook4||Book(player))?player:null;
    }
    static bool Close(EntityPlayer p,Vector3i pos)
    {
        var q=p.GetPosition();
        float x=q.x-(pos.x+.5f),y=q.y+1f-(pos.y+.5f),z=q.z-(pos.z+.5f);
        return x*x+y*y+z*z<=36f;
    }
    static bool Eligible(Block block,ItemValue held)
    {
        var actions=held?.ItemClass?.Actions;
        if(actions==null||block?.itemsToDrop==null||
            !block.itemsToDrop.TryGetValue(EnumDropEvent.Harvest,out var drops)||drops==null)return false;
        foreach(var a in actions)
            if((a is ItemActionMelee||a is ItemActionDynamicMelee)&&a is ItemActionAttack attack&&
                NativeCorpseBlockHarvest.ToolMatches(drops,attack.ToolBonuses))return true;
        return false;
    }
    static bool StockReplacement(BlockValue old,BlockValue next)
        =>next.isair || (!old.Block.DowngradeBlock.isair &&
            old.Block.DowngradeBlock.type==next.type && old.rotation==next.rotation && old.meta==next.meta);

    static Frame ObserveBefore(World w,GameManager manager,NetPackageSetBlock packet,List<BlockChangeInfo> changes)
    {
        if(!Current(w,manager)||packet?.Sender==null||packet.Sender.entityId!=packet.localPlayerThatChanged||changes==null||changes.Count==0||changes.Count>64||!Mapped()||
            Remote(w,packet?.Sender) is not EntityPlayer p)return null;
        // This adapter is called only inside the stock identity checks, not by
        // an arbitrary client completion packet.
        Frame found=null;
        foreach(var x in changes)
        {
            if(x==null||!x.bChangeBlockValue||x.bChangeDamage||x.blockValueRef.Type!=BlockValueRefType.Block||
                !x.blockValueRef.TryGetBlockPos(out var pos)||!Close(p,pos))continue;
            var at=x.blockValueRef;
            var chunk=w.ChunkCache?.GetChunkFromWorldPos(at) as Chunk;
            if(chunk==null)continue;
            var old=w.GetBlock(at);var replacement=x.blockValue;
            if(old.isair||old.ischild||old.type==replacement.type||old.Block.MaxDamage<=old.damage||
                !StockReplacement(old,replacement)||
                !NativeCorpseBlockHarvest.IsStockCorpse(old.Block.GetBlockName())||
                !Eligible(old.Block,p.inventory?.holdingItemItemValue))continue;
            if(found!=null)return null;
            found=new Frame(packet.Sender,p,chunk,at,new ButcherMapReceipt.Stamp(pos.x,pos.y,pos.z,old.rawData,replacement.rawData));
        }
        return found!=null&&changes.Count(x=>x!=null&&x.blockValueRef.Equals(found.At))!=1?null:found;
    }
    internal static void ObserveStock(GameManager manager,PlatformUserIdentifierAbs user,List<BlockChangeInfo> changes,
        NetPackageSetBlock packet,World world)
    {
        Frame frame=null;
        try {frame=ObserveBefore(world,manager,packet,changes);}catch(Exception){}
        manager.ChangeBlocks(user,changes); // original exactly once, exceptions propagate as before
        try {
            if(frame==null||!ReferenceEquals(Remote(world,frame.Peer),frame.Player)||
                !ReferenceEquals(world.ChunkCache?.GetChunkFromWorldPos(frame.At),frame.Chunk)||
                world.GetBlock(frame.At).rawData!=frame.Stamp.After)return;
            Receipts.GetValue(frame.Peer,_=>new ButcherMapReceipt()).Remember(frame.Stamp,
                new ButcherMapReceipt.Context(world,frame.Player,frame.Chunk),Clock.ElapsedMilliseconds);
        }catch(Exception){}
    }
    internal static void Complete(World world,GameManager manager,ClientInfo peer,ButcherMapReceipt.Stamp stamp)
    {
        if(!Current(world,manager)||Remote(world,peer) is not EntityPlayer player||!Mapped()||
            !Receipts.TryGetValue(peer,out var receipt))return;
        var pos=new Vector3i(stamp.X,stamp.Y,stamp.Z);
        if(!Close(player,pos))return;
        BlockValueRef at=pos;
        var chunk=world.ChunkCache?.GetChunkFromWorldPos(at) as Chunk;
        if(chunk==null||world.GetBlock(at).rawData!=stamp.After||
            !receipt.Take(stamp,new ButcherMapReceipt.Context(world,player,chunk),Clock.ElapsedMilliseconds))return;
        Award(peer,player);
    }
    internal static HarvestReward Roll()=>new(0,Material.Next(1,11),Material.Next(1,11),Material.Next(1,11));
    internal static void Award(ClientInfo peer,EntityPlayer player)
    {
        var r=Roll();
        peer.SendPackage(NetPackageManager.GetPackage<NetPackageMaryBladeMapHarvest>()
            .Award(player.entityId,r.Rot,r.Fat,r.Leather));
    }
    internal static void Deliver(World world,GameManager manager,int player,HarvestReward reward)
    {
        if(!Current(world,manager)||world.GetPrimaryPlayer() is not EntityPlayerLocal p||p.entityId!=player||!CanObserve(p))return;
        NativeCorpseBackpack.TrySettleRemoteOverflow(new CorpseOverflowEvent(),world,p,reward);
    }
}
