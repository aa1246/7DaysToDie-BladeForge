using System;
using System.Security.Cryptography;
using System.Text;

namespace MaryBladeForge.CorpseRewards
{
    public readonly struct CorpseKey : IEquatable<CorpseKey>
    {
        public readonly Guid Save, Corpse;
        public CorpseKey(Guid save, Guid corpse) { Save = save; Corpse = corpse; }
        public bool IsValid => Save != Guid.Empty && Corpse != Guid.Empty;
        public bool Equals(CorpseKey k) => Save == k.Save && Corpse == k.Corpse;
        public override bool Equals(object x) => x is CorpseKey k && Equals(k);
        public override int GetHashCode() => unchecked((Save.GetHashCode() * 397) ^ Corpse.GetHashCode());
        public override string ToString() => Save.ToString("N") + ":" + Corpse.ToString("N");
    }

    public readonly struct Bonus
    {
        public readonly int RottenMeat, AnimalFat, Leather;
        public Bonus(int meat, int fat, int leather) { RottenMeat = meat; AnimalFat = fat; Leather = leather; }
        public bool IsValid => RottenMeat >= 1 && RottenMeat <= 10 && AnimalFat >= 1 && AnimalFat <= 10 && Leather >= 1 && Leather <= 10;
    }

    public enum HostEvent { ConfirmedFreshCorpseSalvage = 1, ConfirmedOrdinaryHarvest = 2 }

    // Construct this only from trusted host state. Do not deserialize this type from the network.
    public readonly struct VerifiedEvent
    {
        public readonly CorpseKey Key;
        public readonly string Recipient;
        public readonly HostEvent Origin;
        public readonly bool Eligible;
        public VerifiedEvent(CorpseKey key, string recipient, HostEvent origin, bool eligible)
        { Key = key; Recipient = recipient; Origin = origin; Eligible = eligible; }
    }

    public sealed class Claim
    {
        public CorpseKey Key { get; }
        public string Recipient { get; }
        public HostEvent Origin { get; }
        public Bonus Bonus { get; }
        public string Receipt => "MaryBladeForge:CorpseBonus:v1:" + Key;
        public Claim(CorpseKey key, string recipient, HostEvent origin, Bonus bonus)
        {
            Key = key; Recipient = recipient; Origin = origin; Bonus = bonus;
            if (!key.IsValid || string.IsNullOrWhiteSpace(recipient) || recipient.Length > 128 ||
                (origin != HostEvent.ConfirmedFreshCorpseSalvage && origin != HostEvent.ConfirmedOrdinaryHarvest) || !bonus.IsValid)
                throw new ArgumentException("Invalid durable claim");
        }
    }

    public interface IClaimOutbox
    {
        // Atomically insert exactly one immutable claim per CorpseKey and durably commit before returning true.
        bool TryStage(Claim claim);
        // Return the persisted immutable claim, only if not yet granted.
        Claim GetPending(CorpseKey key);
        // Mark the stored claim granted only when its receipt exactly matches; idempotent.
        void MarkGranted(CorpseKey key, string receipt);
    }

    public enum GrantResult { Deferred = 0, Applied = 1, AlreadyApplied = 2 }

    public interface IIdempotentGrant
    {
        // Must durably commit receipt and ALL THREE additive inventory/mailbox changes atomically.
        // A receipt maps to one immutable recipient and payload. On mismatch, throw/reject.
        // A drop, capacity check failure, unsafe host mode, or unavailable transaction must return Deferred.
        GrantResult CommitOnce(Claim claim);
    }

    public sealed class BonusRoller : IDisposable
    {
        private readonly byte[] secret;
        public BonusRoller(byte[] savedHostSecret)
        {
            if (savedHostSecret == null || savedHostSecret.Length < 32) throw new ArgumentException("Persist a server-only secret of at least 32 bytes.");
            secret = (byte[])savedHostSecret.Clone();
        }

        public Bonus Roll(CorpseKey key)
        {
            if (!key.IsValid) throw new ArgumentException("Invalid corpse identity.");
            return new Bonus(RollResource(key, "rotten-meat"), RollResource(key, "animal-fat"), RollResource(key, "leather"));
        }

        public static int SelectBandValue(int bandRoll, int offset)
        {
            if ((uint)bandRoll >= 100u) throw new ArgumentOutOfRangeException(nameof(bandRoll));
            int width = bandRoll >= 97 ? 4 : 3;
            if ((uint)offset >= (uint)width) throw new ArgumentOutOfRangeException(nameof(offset));
            return (bandRoll < 80 ? 1 : bandRoll < 97 ? 4 : 7) + offset;
        }

        private int RollResource(CorpseKey key, string resource)
        {
            int band = Uniform(key, resource, "band", 100);
            int offset = Uniform(key, resource, "offset", band >= 97 ? 4u : 3u);
            return SelectBandValue(band, offset);
        }

        private int Uniform(CorpseKey key, string resource, string phase, uint max)
        {
            using var hmac = new HMACSHA256(secret);
            ulong limit = (1UL << 32) - ((1UL << 32) % max);
            var domain = "MaryBladeForge/corpse-bonus/v1/" + key + "/" + resource + "/" + phase + "/";
            for (int attempt = 0; attempt < 32; attempt++)
            {
                var digest = hmac.ComputeHash(Encoding.UTF8.GetBytes(domain + attempt.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                uint word = ((uint)digest[0] << 24) | ((uint)digest[1] << 16) | ((uint)digest[2] << 8) | digest[3];
                if (word < limit) return (int)(word % max);
            }
            throw new InvalidOperationException("Unbiased sample could not be obtained.");
        }

        public void Dispose() => Array.Clear(secret, 0, secret.Length);
    }

    public sealed class RewardService
    {
        private readonly Guid currentSave;
        private readonly BonusRoller roller;
        private readonly IClaimOutbox outbox;
        private readonly IIdempotentGrant receiver;
        private readonly bool enabled;

        public RewardService(Guid save, BonusRoller roller, IClaimOutbox outbox, IIdempotentGrant receiver, bool enabled = false)
        {
            if (save == Guid.Empty) throw new ArgumentException("Missing host save ID.");
            currentSave = save; this.roller = roller ?? throw new ArgumentNullException(nameof(roller));
            this.outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
            this.receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
            this.enabled = enabled;
        }

        public bool Stage(VerifiedEvent e)
        {
            if (!enabled || !e.Eligible || !e.Key.IsValid || e.Key.Save != currentSave ||
                string.IsNullOrWhiteSpace(e.Recipient) || e.Recipient.Length > 128 ||
                (e.Origin != HostEvent.ConfirmedFreshCorpseSalvage && e.Origin != HostEvent.ConfirmedOrdinaryHarvest))
                return false;
            return outbox.TryStage(new Claim(e.Key, e.Recipient, e.Origin, roller.Roll(e.Key)));
        }

        public bool Deliver(CorpseKey key)
        {
            if (!enabled || !key.IsValid || key.Save != currentSave) return false;
            var pending = outbox.GetPending(key);
            if (pending == null) return false;
            if (!pending.Key.Equals(key)) throw new InvalidOperationException("Outbox returned an unrelated claim.");
            var result = receiver.CommitOnce(pending);
            if (result != GrantResult.Applied && result != GrantResult.AlreadyApplied) return false;
            outbox.MarkGranted(key, pending.Receipt);
            return true;
        }
    }
}
