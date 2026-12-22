using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Creatures.Structs;
using NeoServer.Domain.Common.Effects.Parsers;
using NeoServer.Domain.Common.Helpers;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Common.Parsers;
using NeoServer.Domain.Creatures.Conditions.Enums;

namespace NeoServer.Domain.Creatures.Conditions.Implementations;

public class ConditionDamage : BaseCondition
{
    private CooldownTime _cooldown;
    private Queue<ushort> _damageQueue;
    private readonly ushort _maxDamage;
    private readonly ushort _minDamage;

    public ConditionDamage(
        IThing cause,
        ConditionType type,
        uint interval,
        ushort minDamage,
        ushort maxDamage,
        EffectT effect = EffectT.None) : base(0)
    {
        Cause = cause;
        Type = type;
        SetInterval(interval);
        DamageType = type.ToDamageType();
        _maxDamage = maxDamage;
        _minDamage = minDamage;
        Effect = effect;
    }

    public ConditionDamage(IThing cause, ConditionType type, uint interval, byte amount, ushort damage,
        EffectT effect = EffectT.None) : base(0)
    {
        if (amount == 0) return;

        Cause = cause;
        Type = type;
        SetInterval(interval);
        DamageType = type.ToDamageType();
        _maxDamage = damage;
        _minDamage = damage;
        Effect = effect;
        Amount = amount;
    }

    /// <summary>Deals the given damages one by one, <paramref name="interval" /> milliseconds apart.</summary>
    public ConditionDamage(IThing cause, ConditionType type, uint interval, IEnumerable<ushort> damages,
        EffectT effect = EffectT.None) : base(0)
    {
        Cause = cause;
        Type = type;
        SetInterval(interval);
        DamageType = type.ToDamageType();
        Effect = effect;
        _damageQueue = new Queue<ushort>(damages);
    }

    private ConditionDamage(
        IThing cause,
        ConditionType type,
        DamageType damageType,
        uint interval,
        byte amount,
        ushort minDamage,
        ushort maxDamage,
        EffectT effect,
        IEnumerable<ushort> remainingDamages,
        long remainingCooldownMilliseconds) : base(0)
    {
        Cause = cause;
        Type = type;
        DamageType = damageType;
        Effect = effect;
        Amount = amount;
        _minDamage = minDamage;
        _maxDamage = maxDamage;
        _damageQueue = new Queue<ushort>(remainingDamages ?? Array.Empty<ushort>());

        RestoreInterval(interval, remainingCooldownMilliseconds);
    }

    public override bool IsPersistent => false;

    public IThing Cause { get; }
    public byte Amount { get; }
    public override ConditionType Type { get; }
    public DamageType DamageType { get; set; }
    public EffectT Effect { get; }

    public uint Interval { get; private set; }

    private void SetInterval(uint interval)
    {
        Interval = interval;
        _cooldown = new CooldownTime(DateTime.UtcNow, interval);
    }

    private void RestoreInterval(uint interval, long remainingCooldownMilliseconds)
    {
        Interval = interval;

        var clampedRemaining = Math.Clamp(remainingCooldownMilliseconds, 0L, (long)interval);
        var elapsedMilliseconds = (long)interval - clampedRemaining;

        _cooldown = new CooldownTime(
            DateTime.UtcNow.AddMilliseconds(-elapsedMilliseconds),
            interval);
    }

    /// <summary>
    ///     Keeps the time left until the next tick of the condition this one replaces. Otherwise hits that come faster
    ///     than the tick interval would postpone the damage for as long as they keep coming.
    /// </summary>
    public void KeepPendingTick(ConditionDamage replaced)
    {
        RestoreInterval(Interval, (long)replaced._cooldown.Remaining.TotalMilliseconds);
    }

    public ConditionDamageState CaptureState()
    {
        return new ConditionDamageState(
            Type,
            DamageType,
            Effect,
            Interval,
            Math.Max(0, (long)_cooldown.Remaining.TotalMilliseconds),
            _damageQueue?.ToArray() ?? [],
            Amount,
            _minDamage,
            _maxDamage);
    }

    public override bool HasExpired => _damageQueue is { Count: <= 0 };

    public void Execute(ICombatActor creature)
    {
        if (!_cooldown.Expired) return;

        _cooldown.Reset();
        if (!DealNextDamage(creature))
        {
            End();
        }
    }

    /// <summary>Deals the next damage without waiting for the tick. Returns false when there is none left.</summary>
    public bool DealNextDamage(ICombatActor creature)
    {
        if (_damageQueue is null || !_damageQueue.TryDequeue(out var damage)) return false;

        var cause = new DamageElement(DamageType, creature.Location);

        creature.TakeDamage(cause, new CombatDamage(damage, DamageType, DamageEffectParser.Parse(DamageType)));
        return true;
    }

    public static ConditionDamage Restore(ConditionDamageState state)
    {
        return new ConditionDamage(
            null,
            state.Type,
            state.DamageType,
            state.Interval,
            state.Amount,
            state.MinDamage,
            state.MaxDamage,
            state.Effect,
            state.RemainingDamages,
            state.RemainingCooldownMilliseconds);
    }
    
    internal override bool Start(ICreature creature)
    {
        if (_damageQueue is null)
        {
            if (Amount == 0)
                GenerateDamageList();
            else
                GenerateDamageList(Amount);
        }

        base.Start(creature);
        return true;
    }

    private int GetStartDamage(int maxDamage, int amount)
    {
        var startDamage = 0;
        if (startDamage > maxDamage)
        {
            startDamage = maxDamage;
            return startDamage;
        }

        return (int)Math.Max(1, Math.Ceiling(amount / 20.0));
    }

    private void GenerateDamageList(byte amount)
    {
        _damageQueue ??= new Queue<ushort>();
        var amountToAdd = amount - _damageQueue.Count;
        for (var i = 0; i < amountToAdd; i++)
        {
            _damageQueue.Enqueue(_maxDamage);
        }
    }

    private void GenerateDamageList()
    {
        int amount = (ushort)GameRandom.Random.Next(_minDamage, maxValue: _maxDamage);
        var start = GetStartDamage(_maxDamage, amount);

        var damages = new List<ushort>();
        AddFadingDamages(damages, amount, start);

        _damageQueue = new Queue<ushort>(damages);
    }

    /// <summary>
    ///     Appends damages that start at <paramref name="start" /> and fade until they add up to
    ///     <paramref name="amount" />.
    /// </summary>
    public static void AddFadingDamages(ICollection<ushort> damages, int amount, int start)
    {
        amount = Math.Abs(amount);
        var sum = 0;
        double x1, x2;

        for (var i = start; i > 0; --i)
        {
            var n = start + 1 - i;
            var med = n * amount / start;

            do
            {
                sum += i;
                damages.Add((ushort)i);

                x1 = Math.Abs(1.0 - ((float)sum + i) / med);
                x2 = Math.Abs(1.0 - (float)sum / med);
            } while (x1 < x2);
        }
    }
}

public record DamageElement : IThing
{
    public DamageElement(DamageType damageType, Location location)
    {
        Location = location;
        Name = DamageTypeParser.Parse(damageType);
    }
    public void Use(IPlayer usedBy)
    {
        throw new NotImplementedException();
    }

    public string Name { get; }
    public Location Location { get; private set; }
    public string GetLookText(bool isClose = false, bool showInternalDetails = false) => Name;

    public void SetNewLocation(Location location, bool force = false) => Location = location;
}

public sealed record ConditionDamageState(
    ConditionType Type,
    DamageType DamageType,
    EffectT Effect,
    uint Interval,
    long RemainingCooldownMilliseconds,
    ushort[] RemainingDamages,
    byte Amount,
    ushort MinDamage,
    ushort MaxDamage);