using System;
using System.Collections.Generic;

namespace BladeForgeButcherResearch
{
    // The game bridge must establish these facts synchronously for the same original
    // transaction. Client statements about a hit, a meal, or a learned book are not proof.
    internal sealed class RetreatAndMeal
    {
        internal const float Speed = 0.12f;
        internal const int AllVolumes = 0b1111111;
        internal const long RetreatDurationMs = 3000, RetreatCooldownMs = 25000, MealCooldownMs = 120000;
        private readonly Dictionary<Guid, PlayerState> players = new Dictionary<Guid, PlayerState>();
        private readonly object gate = new object();
        private readonly Guid world;
        private readonly int capacity;

        private sealed class PlayerState
        {
            internal long RetreatUntil, RetreatAllowed, MealAllowed;
            internal long RetreatSequence, MealSequence, LastTime=-1;
        }

        internal RetreatAndMeal(Guid world, int capacity)
        {
            if (world==Guid.Empty || capacity<1) throw new ArgumentOutOfRangeException();
            this.world=world; this.capacity=capacity;
        }
        private bool Valid(Guid candidateWorld,Guid player,long now,long sequence) =>
            candidateWorld==world && player!=Guid.Empty && now>=0 &&
            now<=long.MaxValue-MealCooldownMs && sequence>0;
        private static bool Finite(float x) => !float.IsNaN(x)&&!float.IsInfinity(x);
        private PlayerState FindOrCreate(Guid player)
        {
            if (players.TryGetValue(player,out var state)) return state;
            if (players.Count>=capacity) return null;
            players[player]=state=new PlayerState();
            return state;
        }

        internal bool ObserveZombieHit(Guid candidateWorld,Guid player,long now,long sequence,
            bool authority,bool learned,bool nativeDirectHostileZombie,float before,float after,
            float nativeMaxBefore,float nativeMaxAfter)
        {
            if (!Valid(candidateWorld,player,now,sequence)||!authority||!learned||!nativeDirectHostileZombie||
                !Finite(before)||!Finite(after)||!Finite(nativeMaxBefore)||nativeMaxBefore<=0||
                nativeMaxBefore!=nativeMaxAfter||before>nativeMaxBefore||after<=0f||after>=before||
                before<(double)nativeMaxBefore*.4||after>=(double)nativeMaxBefore*.4) return false;
            lock(gate)
            {
                var state=FindOrCreate(player);
                if(state==null||sequence<=state.RetreatSequence||now<state.LastTime)return false;
                state.RetreatSequence=sequence;
                state.LastTime=now;
                if(now<state.RetreatAllowed)return false;
                state.RetreatUntil=now+RetreatDurationMs;
                state.RetreatAllowed=now+RetreatCooldownMs;
                return true;
            }
        }

        // Apply only the incremental positive contribution to the native RunSpeed
        // calculation. Heartbeat's own positive contribution is already present.
        // Debuffs from low heart rate/other sources are not silently stripped.
        internal float AdditionalRunSpeed(Guid candidateWorld,Guid player,long now,
            bool alive,bool learned,bool heartbeatStateVerified,float heartbeatContribution)
        {
            if(!alive||!learned||!heartbeatStateVerified||candidateWorld!=world||
                !Finite(heartbeatContribution))return 0f;
            lock(gate)
            {
                if(!players.TryGetValue(player,out var state)||now<state.LastTime||now>=state.RetreatUntil)
                    return 0f;
                return Math.Max(0f,Speed-Math.Max(0f,heartbeatContribution));
            }
        }

        // The medicine/food bridge may only pass an actually completed, native
        // cooked-meat consume. Use its positive native fullness gain, not item
        // metadata or the player's submitted amount. Does not write a new stat.
        internal float AdditionalMealFullness(Guid candidateWorld,Guid player,long now,long sequence,
            bool authoritative,bool nativeCookedMeatConsumed,int learnedVolumes,
            float actualNativeIncrease,float remainingRoom)
        {
            if(!Valid(candidateWorld,player,now,sequence)||!authoritative||!nativeCookedMeatConsumed||
               (learnedVolumes&AllVolumes)!=AllVolumes||!Finite(actualNativeIncrease)||actualNativeIncrease<=0||
               !Finite(remainingRoom)||remainingRoom<=0)return 0f;
            var benefit=Math.Min(remainingRoom,Math.Min(8f,actualNativeIncrease*.20f));
            if(benefit<=0f)return 0f;
            lock(gate)
            {
                var state=FindOrCreate(player);
                if(state==null||sequence<=state.MealSequence||now<state.LastTime)return 0f;
                state.MealSequence=sequence;
                state.LastTime=now;
                if(now<state.MealAllowed)return 0f;
                state.MealAllowed=now+MealCooldownMs;
                return benefit;
            }
        }
    }
}
