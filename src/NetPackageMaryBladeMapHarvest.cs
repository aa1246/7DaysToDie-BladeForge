using System;
using BladeForgeButcherResearch;

// Use a distinct game-mapped package rather than overloading a vanilla packet.
// Kind 1 = map harvest completion; 2 = host roll; 3 = entity harvest completion.
public sealed class NetPackageMaryBladeMapHarvest : NetPackage
{
    internal byte Kind,Rot,Fat,Leather;
    internal int EntityId,X,Y,Z;
    internal uint Before,After;

    internal NetPackageMaryBladeMapHarvest Completion(ButcherMapReceipt.Stamp s)
    {
        Kind=1;EntityId=0;Rot=Fat=Leather=0;X=s.X;Y=s.Y;Z=s.Z;Before=s.Before;After=s.After;
        return this;
    }
    internal NetPackageMaryBladeMapHarvest EntityCompletion(int body,int type,int previous,int current,int limit)
    {
        Kind=3;EntityId=body;Rot=Fat=Leather=0;X=type;Y=previous;Z=0;Before=(uint)current;After=(uint)limit;
        return this;
    }
    internal NetPackageMaryBladeMapHarvest EntityAward(int body,int type,int previous,int current,int limit,bool meat,HarvestReward r)
    {
        Kind=4;EntityId=body;Rot=(byte)r.Rot;Fat=(byte)r.Fat;Leather=(byte)r.Leather;
        X=type;Y=previous;Z=meat?1:0;Before=(uint)current;After=(uint)limit;
        return this;
    }
    internal NetPackageMaryBladeMapHarvest BleedConfirmation(int target,int item,int strength,int random)
    {
        Kind=5;Rot=Fat=Leather=0;EntityId=target;X=item;Y=strength;Z=random;Before=After=0;
        return this;
    }
    internal NetPackageMaryBladeMapHarvest Award(int player,int rot,int fat,int leather)
    {
        Kind=2;EntityId=player;Rot=(byte)rot;Fat=(byte)fat;Leather=(byte)leather;X=Y=Z=0;Before=After=0;
        return this;
    }
    public override void read(PooledBinaryReader r)
    {
        Kind=r.ReadByte();Rot=r.ReadByte();Fat=r.ReadByte();Leather=r.ReadByte();
        EntityId=r.ReadInt32();X=r.ReadInt32();Y=r.ReadInt32();Z=r.ReadInt32();Before=r.ReadUInt32();After=r.ReadUInt32();
    }
    public override void write(PooledBinaryWriter w)
    {
        base.write(w);System.IO.BinaryWriter raw=w;raw.Write(Kind);raw.Write(Rot);raw.Write(Fat);raw.Write(Leather);
        raw.Write(EntityId);raw.Write(X);raw.Write(Y);raw.Write(Z);raw.Write(Before);raw.Write(After);
    }
    public override void ProcessPackage(World world,GameManager callbacks)
    {
        try {
            if(Kind==1&&EntityId==0&&Rot==0&&Fat==0&&Leather==0&&Before!=After)
                ButcherMapMultiplayer.Complete(world,callbacks,Sender,new ButcherMapReceipt.Stamp(X,Y,Z,Before,After));
            else if(Kind==3&&Rot==0&&Fat==0&&Leather==0&&Z==0)
                ButcherEntityMultiplayer.Complete(world,callbacks,Sender,EntityId,X,Y,Before,After);
            else if(Kind==4&&Z is 0 or 1&&
                ((Rot==0&&Fat==0&&Leather==0&&Z==1)||(Rot is >=1 and <=10&&Fat is >=1 and <=10&&Leather is >=1 and <=10)))
                ButcherEntityMultiplayer.Deliver(world,callbacks,EntityId,X,Y,Before,After,Z,new HarvestReward(0,Rot,Fat,Leather));
            else if(Kind==5&&Rot==0&&Fat==0&&Leather==0&&Before==0&&After==0&&
                EntityId>0&&X>0&&Y is >0 and <=65535)
                ButcherContinueBleed.Complete(world,callbacks,Sender,EntityId,X,Y,Z);
            else if(Kind==2&&X==0&&Y==0&&Z==0&&Before==0&&After==0&&
                Rot is >=1 and <=10&&Fat is >=1 and <=10&&Leather is >=1 and <=10)
                ButcherMapMultiplayer.Deliver(world,callbacks,EntityId,new HarvestReward(0,Rot,Fat,Leather));
        }catch(Exception) { /* never change stock packet processing on mod failure */ }
    }
}
