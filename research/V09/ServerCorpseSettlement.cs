using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    // The native adapter alone assigns instance GUIDs. Block coordinates, entity
    // IDs and client messages are never sufficient; those values can be reused.
    internal readonly record struct CorpseKey(Guid Save,Guid Instance);
    internal readonly record struct HarvestReward(int Meat,int Rot,int Fat,int Leather)
    {
        internal bool Empty=>Meat==0&&Rot==0&&Fat==0&&Leather==0;
    }

    internal sealed class ServerCorpseSettlement
    {
        // Durable implementation: unique (Save,Instance) plus confirmed recipient
        // and exact material counts in the same transaction; never create a new
        // grant on replay. No in-memory fallback when the native store is absent.
        internal interface IOnce
        {
            bool Commit(CorpseKey key,Guid recipient,HarvestReward all);
        }

        sealed class Row
        {
            internal bool Wild,Fenced,Done;
            internal long Stamp,Meat;
            internal Guid First;
        }

        readonly Guid world;
        readonly int capacity;
        readonly object gate=new();
        readonly Dictionary<CorpseKey,Row> rows=new();

        internal ServerCorpseSettlement(Guid save,int capacity)
        {
            if(save==Guid.Empty||capacity<1)throw new ArgumentException();
            world=save;this.capacity=capacity;
        }

        internal bool ObserveNewCorpse(CorpseKey key,bool authorized,bool eligible,bool intactWild)
        {
            lock(gate) {
                if(!authorized||!eligible||key.Save!=world||key.Instance==Guid.Empty||rows.Count>=capacity)
                    return false;
                return rows.TryAdd(key,new Row{Wild=intactWild});
            }
        }

        // Caller combines all confirmed native payouts from ONE action into one
        // transfer before notifying us; misses poison meat accounting, not stock.
        internal bool ObserveStockAction(CorpseKey key,long ordinal,Guid harvester,long nativeRawMeat,bool authoritative)
        {
            lock(gate) {
                if(!authoritative||!rows.TryGetValue(key,out var row)||row.Done||ordinal<=row.Stamp)return false;
                if(ordinal-row.Stamp!=1||harvester==Guid.Empty||nativeRawMeat<0||nativeRawMeat>int.MaxValue||
                   row.Meat>int.MaxValue-nativeRawMeat) {
                    row.Fenced=true;row.Stamp=ordinal;return false;
                }
                if(row.First==Guid.Empty)row.First=harvester;
                else if(row.First!=harvester)row.Fenced=true;
                row.Meat+=nativeRawMeat;row.Stamp=ordinal;return true;
            }
        }

        internal bool Finish(CorpseKey key,long lastObservedOrdinal,Guid authenticatedFinisher,
            bool worldHost,bool originalTerminalTransition,bool book3,bool book4,Func<int> roll1Through10,
            IOnce journal)
        {
            lock(gate){
                if(!worldHost||!originalTerminalTransition||lastObservedOrdinal<1||
                    authenticatedFinisher==Guid.Empty||!rows.TryGetValue(key,out var row)||row.Done||
                    lastObservedOrdinal!=row.Stamp)return false;
                row.Done=true; // never turn a failed/uncertain native write into a second grant
                int meat=0,rot=0,fat=0,leather=0;
                if(book3&&row.Wild&&!row.Fenced&&row.First==authenticatedFinisher&&row.Meat>0)
                    meat=(int)CleanCut.AdditionalRawMeat(row.Meat,true,true,true,true,true,true);
                if(book4&&roll1Through10!=null) {
                    int a=roll1Through10(),b=roll1Through10(),c=roll1Through10();
                    if(a is >=1 and <=10&&b is >=1 and <=10&&c is >=1 and <=10)
                        (rot,fat,leather)=(a,b,c);
                }
                var bonus=new HarvestReward(meat,rot,fat,leather);
                return !bonus.Empty&&journal!=null&&journal.Commit(key,authenticatedFinisher,bonus);
            }
        }
    }
}
