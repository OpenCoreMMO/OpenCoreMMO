using NeoServer.Domain.Combat;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Common.Results;
using NeoServer.Domain.Creatures.Conditions;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Models.Bases.Events;
using NeoServer.Domain.Creatures.Monster.Loot;
using NeoServer.Domain.Creatures.Monster.Summon;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Creatures.Player.Outfit;

namespace NeoServer.Domain.Creatures.Models.Bases;

public abstract class CombatActor(ICreatureType type, IMapTool mapTool, Outfit outfit = null, uint healthPoints = 0)
    : WalkableCreature(type, mapTool, outfit,
        healthPoints), ICombatActor
{
    private const byte BLOCK_LIMIT = 2;

    private byte _blockCount;

    public byte DamageReceivedPercentage { get; private set; }

    public DamageRecordList ReceivedDamages { get; } = new();

    public abstract int DefendUsingShield(int attack);
    public abstract int DefendUsingArmor(int attack);

    public virtual void AddCondition(ICondition condition)
    {
        if (condition is not BaseCondition conditionToAdd)
        {
            return;
        }

        if (!condition.IsPersistent)
        {
            var conditionRemoved = Conditions.RemoveNonPersistentByType(condition.Type);
            if (conditionRemoved is BaseCondition conditionBaseRemoved)
            {
                conditionBaseRemoved.End();
            }
        }

        conditionToAdd.Start(this);
        Conditions.Add(conditionToAdd);

        EventAggregator.Invoke(new CreatureConditionAddedEvent(this, condition));
    }

    public virtual void RemoveCondition(ICondition condition)
    {
        if (condition is not BaseCondition conditionToRemove)
        {
            return;
        }

        Conditions.Remove(conditionToRemove);
        conditionToRemove.End();

        EventAggregator.Invoke(new CreatureConditionRemovedEvent(this, condition));
    }

    public void RemoveAllConditions()
    {
        foreach (var condition in Conditions.GetAll())
        {
            if (condition is BaseCondition conditionToRemove)
            {
                conditionToRemove.End();
            }
        }
        Conditions.Clear();
    }

    public void DisableCondition(ConditionType type)
    {
        ICondition firstCondition = null;
        foreach (var condition in Conditions.GetByType(type))
        {
            firstCondition ??= condition;
            condition.Disable();
        }

        if (firstCondition is null) return;

        EventAggregator.Invoke(new CreatureConditionRemovedEvent(this, firstCondition));
    }

    public void EnableCondition(ConditionType type)
    {
        ICondition firstCondition = null;
        foreach (var condition in Conditions.GetByType(type))
        {
            firstCondition ??= condition;
            condition.Enable();
        }

        if (firstCondition is null) return;

        EventAggregator.Invoke(new CreatureConditionAddedEvent(this, firstCondition));
    }

    public virtual void RemoveCondition(ConditionType type)
    {
        var toRemove = Conditions.GetByType(type);
        if (toRemove.Count == 0) return;

        var snapshot = new List<ICondition>(toRemove.Count);
        for (var i = 0; i < toRemove.Count; i++)
        {
            snapshot.Add(toRemove[i]);
        }

        foreach (var condition in snapshot)
        {
            if (condition is BaseCondition conditionToRemove)
            {
                conditionToRemove.End();
            }
        }

        Conditions.RemoveByType(type);
        EventAggregator.Invoke(new CreatureConditionRemovedEvent(this, snapshot[0]));
    }

    public virtual IReadOnlyList<ICondition> GetConditions() => Conditions.GetAll();

    public virtual IReadOnlyList<ICondition> GetFiniteConditions() => Conditions.GetFiniteConditions();

    public virtual bool HasCondition(ConditionType type, out ICondition condition) =>
        Conditions.HasAnyEnabledConditionOf(type, out condition);

    public virtual bool HasCondition(ConditionType type)
    {
        return Conditions.HasAnyEnabledConditionOf(type);
    }

    public virtual bool HasAnyCondition() => Conditions.Count > 0;

    public ICondition GetCondition(ConditionType type) => Conditions.GetFirstConditionOfType(type);

    public void ResetHealthPoints()
    {
        Heal(MaxHealthPoints, this);
    }

    public virtual void GainExperience(long experience)
    {
        EventAggregator.Invoke(new CreatureGainedExperienceEvent(this, experience));
    }

    public virtual void LoseExperience(long exp)
    {
        EventAggregator.Invoke(new CreatureLoseExperienceEvent(this, exp));
    }

    public virtual CombatDamage ReduceDamage(CombatDamage attack)
    {
        int damage = attack.Damage;

        damage += damage * DamageReceivedPercentage / 100;

        if (CanBlock(attack.Type))
        {
            damage = DefendUsingShield(damage);

            if (damage <= 0)
            {
                damage = 0;

                Block();
                EventAggregator.Invoke(new CreatureBlockedAttackEvent(this, BlockType.Shield));
                attack.SetNewDamage((ushort)damage);
                return attack;
            }
        }

        if (!attack.IsElementalDamage)
        {
            damage = DefendUsingArmor(damage);

            if (damage <= 0)
            {
                damage = 0;
                EventAggregator.Invoke(new CreatureBlockedAttackEvent(this, BlockType.Armor));
            }
        }

        attack.SetNewDamage((ushort)damage);

        if (attack.Damage <= 0) return attack;

        attack = OnImmunityDefense(attack);

        if (attack.Damage <= 0) EventAggregator.Invoke(new CreatureBlockedAttackEvent(this, BlockType.Armor));

        return attack;
    }

    public virtual void StopAttack(bool force = false)
    {
        if (force is false && !IsAttacking) return;

        StopFollowing();
        CurrentTarget = null;

        if (Summons is { Count: > 0 })
        {
            foreach (var summon in Summons)
            {
                if (!summon.IsAttacking) continue;

                summon.StopAttack();
            }
        }

        EventAggregator.Invoke(new CreatureStoppedAttackEvent(this));
    }

    public virtual bool IsTargetLost(ICreature target)
    {
        if (target is null) return false;

        if (target is CombatActor combatTarget)
        {
            if (combatTarget.IsDead) return true;
            if (combatTarget.Tile?.ProtectionZone ?? false) return true;
        }

        if (target is Player.Player { Online: false }) return true;

        if (target is IMonster { IsDespawned: true }) return true;

        if (!CanSee(target.Location) || !Location.SameFloorAs(target.Location)) return true;

        if (!CanSeeInvisible && !CanSee(target)) return true;

        return false;
    }

    public virtual bool IsTargetLost()
    {
        return IsTargetLost(CurrentTarget);
    }

    public virtual Result CanAttack(CombatParameter combatParameter)
    {
        if (IsDead) return Result.Fail(InvalidOperation.CreatureIsDead);

        if (combatParameter.CooldownType is not CooldownType.None && !Cooldowns.Expired(combatParameter.CooldownType))
            return Result.Fail(InvalidOperation.CannotAttackThatFast);

        if (this is IPlayer player && player.Group.FlagIsEnabled(PlayerFlag.IgnoreProtectionZone))
            return Result.Success;

        if (Tile?.ProtectionZone ?? false)
            return Result.Fail(InvalidOperation.CannotAttackWhileInProtectionZone);

        return Result.Success;
    }

    public DamageResult TakeDamage(IThing enemy, CombatDamage damages)
    {
        return TakeDamage(enemy, new CombatDamageList(damages));
    }

    public override void Appear(Location location, ICylinderSpectator[] spectators)
    {
        base.Appear(location, spectators);
        foreach (var cylinderSpectator in spectators)
        {
            var spectator = cylinderSpectator.Spectator;

            if (spectator is IPlayer player && player.Group.FlagIsEnabled(PlayerFlag.IgnoredByMonsters)) continue;
            if (spectator is not ICombatActor spectatorEnemy) continue;
            if (spectator.GetType() == GetType()) continue;

            spectatorEnemy.OnEnemyAppears(this);

            if (!spectatorEnemy.IsHostileTo(this)) continue;
            if (!spectatorEnemy.Location.SameFloorAs(Location)) continue;


            SetAsEnemy(spectatorEnemy);
        }
    }

    public abstract bool IsHostileTo(ICombatActor enemy);

    public virtual void OnEnemyAppears(ICombatActor enemy)
    {
        if (!enemy.IsHostileTo(this)) return;
        SetAsEnemy(enemy);
    }

    public virtual Result SetAttackTarget(ICreature target)
    {
        if (target is not ICombatActor enemy) return Result.NotPossible;
        if (target?.CreatureId == AutoAttackTargetId) return Result.NotPossible;

        var oldAttackTarget = AutoAttackTargetId;
        CurrentTarget = target;

        if (target?.CreatureId == 0)
        {
            StopAttack();
            StopFollowing();
        }

        if (Summons is not null && Summons.Count > 0)
        {
            foreach (var summon in Summons)
            {
                summon.OnMasterChangeTarget(this);
            }
        }

        EventAggregator.Invoke(new CreatureChangedAttackTargetEvent(this, oldAttackTarget, (uint)target?.CreatureId));
        return Result.Success;
    }

    public virtual void Heal(uint increasing, ICreature healedBy)
    {
        if (increasing <= 0) return;

        if (HealthPoints == MaxHealthPoints) increasing = 0;

        var oldHealthPoints = HealthPoints;

        HealthPoints = Math.Min(HealthPoints + increasing, MaxHealthPoints);

        EventAggregator.Invoke(new CreatureHealedEvent(this, healedBy, (ushort)Math.Min(increasing, ushort.MaxValue)));
        EventAggregator.Invoke(new CreatureHealthChangedEvent(this, oldHealthPoints, HealthPoints));
    }

    public virtual void TurnInvisible()
    {
        if (IsInvisible) return;

        IsInvisible = true;
        OnVisibilityChanged();
    }

    public override Direction GetNextStep()
    {
        if (IsDead) return Direction.None;
        return base.GetNextStep();
    }

    public virtual void TurnVisible()
    {
        if (!IsInvisible) return;

        IsInvisible = false;
        OnVisibilityChanged();
    }

    protected virtual void OnVisibilityChanged()
    {
        EventAggregator.Invoke(new CreatureChangedVisibilityEvent(this));
    }

    public void StartCooldown(Guid cooldownId, uint duration)
    {
        Cooldowns.Start(cooldownId, duration);
    }

    public void StartCooldown(IHasCooldown cooldown)
    {
        Cooldowns.Start(cooldown);
    }

    public bool CooldownHasExpired(IHasCooldown cooldown)
    {
        return Cooldowns.Expired(cooldown);
    }

    public bool CooldownHasExpired(CooldownType type)
    {
        return Cooldowns.Expired(type);
    }

    public TimeSpan GetCooldownRemaining(CooldownType type)
    {
        return Cooldowns.Remaining(type);
    }

    public virtual DamageResult TakeDamage(IThing enemy, CombatDamageList damages)
    {
        if (enemy?.Equals(this) ?? false) return new DamageResult(damages, false);
        if (!CanBeAttacked) return new DamageResult(damages, false);
        if (IsDead) return new DamageResult(damages, false);

        if (enemy is ICreature c) SetAsEnemy(c);

        var wasDamaged = false;

        foreach (var damage in damages)
        {
            if (damage.Type is DamageType.None) continue;

            ReduceDamage(damage);

            if (damage.Damage <= 0) continue;

            if (damage.Damage > HealthPoints) damage.SetNewDamage((ushort)HealthPoints);

            wasDamaged = true;
        }

        OnDamage(enemy, this, damages);

        return new DamageResult(damages, wasDamaged);
    }

    public abstract void SetAsEnemy(ICreature actor);

    public void IncreaseDamageReceived(byte percentage)
    {
        DamageReceivedPercentage += percentage;
    }

    public void DecreaseDamageReceived(byte percentage)
    {
        DamageReceivedPercentage -= percentage;
    }

    public void RaiseDroppedLootEvent(ICombatActor actor, Loot loot)
    {
        EventAggregator.Invoke(new CreatureDroppedLootEvent(actor, loot));
    }

    public virtual void Kill(ICombatActor enemy, bool lastHit = false, bool unjustified = false)
    {
        EventAggregator.Invoke(new CreatureKillEvent(this, enemy, lastHit, unjustified));
    }

    public virtual void PreAttack(CombatContext combatContext)
    {
        Cooldowns.Start(combatContext.CombatParameters.CooldownType, combatContext.CombatParameters.CooldownDuration);
    }

    public virtual CalculatedAttackDamage CalculateAttackDamage()
    {
        return new CalculatedAttackDamage();
    }

    public abstract bool IsImmune(Immunity immunity);

    public virtual bool CanBlock(DamageType damage)
    {
        if (damage != DamageType.Melee && damage != DamageType.Physical) return false;
        var hasCoolDownExpired = Cooldowns.Expired(CooldownType.Block);

        if (!hasCoolDownExpired && _blockCount >= BLOCK_LIMIT) return false;
        return true;
    }

    private void Block()
    {
        if (Cooldowns.Expired(CooldownType.Block))
        {
            Cooldowns.Start(CooldownType.Block, 2000);
            _blockCount = 0;
        }

        _blockCount++;
    }

    protected void ReduceHealth(CombatDamage damage)
    {
        ReduceHealth(damage.Damage);
    }

    protected void ReduceHealth(ushort damage)
    {
        if (damage == 0) return;
        HealthPoints = damage > HealthPoints ? 0 : HealthPoints - damage;
    }

    public virtual void Death(IThing by)
    {
        var summonsCopy = Summons.ToList();
        foreach (var summon in summonsCopy) summon.OnMasterKilled();

        if (by is ICombatActor combatActor)
            EventAggregator.Invoke(new CreatureBeforeDeathEvent(this, combatActor, 0));

        EventAggregator.Invoke(new CreatureDeathEvent(this, by));

        Dismiss();
    }

    public virtual void Dismiss()
    {
        StopAttack();
        StopFollowing();
        StopWalking();
        RemoveAllConditions();
        ReceivedDamages.Clear();
    }

    public abstract void OnDamage(IThing enemy, CombatDamageList damages);

    private void OnDamage(IThing enemy, ICombatActor actor, CombatDamageList damages)
    {
        OnDamage(enemy, damages);

        ReceivedDamages.AddOrUpdateDamage(enemy, damages.TotalDamage, damages.Unjustified);

        EventAggregator.Invoke(new CreatureInjuredEvent(enemy, this, damages));

        if (IsDead) Death(enemy);
    }

    public abstract CombatDamage OnImmunityDefense(CombatDamage damage);

    protected void InvokeAttackCanceled()
    {
        EventAggregator.Invoke(new CreatureAttackCanceledEvent(this));
    }

    #region Events

    #endregion

    #region Properties

    public bool IsDead => HealthPoints <= 0;
    public virtual decimal AttackSpeed => 2000M;
    public decimal BaseDefenseSpeed { get; }
    public abstract ushort ArmorRating { get; }
    public uint AutoAttackTargetId => CurrentTarget?.CreatureId ?? default;
    public ICreature CurrentTarget { get; private set; }
    public bool IsAttacking => AutoAttackTargetId > 0;
    public abstract ushort MinimumAttackPower { get; }
    public abstract bool UsingDistanceWeapon { get; }
    public uint AttackEvent { get; set; }
    public virtual bool CanBeAttacked => !(Tile?.ProtectionZone ?? false) && !IsDead; //todo: set as a flag

    // public IDictionary<ConditionType, ICondition> Conditions { get; set; } =
    //     new Dictionary<ConditionType, ICondition>();

    private ConditionList Conditions { get; } = new();

    public abstract ushort MaximumAttackPower { get; }
    public abstract ushort MaximumElementalAttackPower { get; }

    #endregion
}