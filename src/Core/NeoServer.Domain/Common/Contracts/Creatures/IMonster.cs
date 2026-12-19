using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Creatures.Monster.Combat;

namespace NeoServer.Domain.Common.Contracts.Creatures;

public interface IMonster : IWalkableMonster, ICombatActor
{
    /// <summary>
    ///     Monster metadata
    /// </summary>
    IMonsterType Metadata { get; }

    /// <summary>
    ///     Monster spawn location
    /// </summary>
    public ISpawnPoint Spawn { get; }

    /// <summary>
    ///     Indicates whether monster born from spawn
    /// </summary>
    public bool BornFromSpawn => Spawn != null;

    /// <summary>
    ///     Indicates that the monster left the world without dying, because it strayed too far from its spawn or its
    ///     master did. It stays off the map until it is born again.
    /// </summary>
    bool IsDespawned { get; }

    /// <summary>
    ///     Monster state
    /// </summary>
    MonsterState State { get; }

    /// <summary>
    ///     Base experience that monster can give, before the experience rate or stage of the player is applied
    /// </summary>
    uint Experience { get; }

    /// <summary>
    ///     Indicates that monster is in combat
    /// </summary>
    bool IsInCombat { get; }

    bool Defending { get; }

    /// <summary>
    ///     Indicates if monster is sleeping
    /// </summary>
    bool IsSleeping { get; }

    bool IsSummon { get; }
    bool IsHostile { get; }
    MonsterTargetList Targets { get; set; }
    bool IsPushable { get; }

    void Reborn();

    /// <summary>
    ///     Indicates whether the location is inside the area the monster may roam around its spawn.
    ///     A monster without a spawn may go anywhere.
    /// </summary>
    bool IsInsideSpawnArea(Location.Structs.Location location);

    /// <summary>
    ///     Takes the monster and its summons out of the world without a death: no corpse, no loot and no experience.
    ///     A monster from a spawn comes back after its spawn time, the same as after a death.
    /// </summary>
    void Despawn();

    /// <summary>
    ///     Executes defense action
    /// </summary>
    /// <returns>interval</returns>
    ushort Defend();

    void MoveAroundEnemy();
    void Sleep();
    
    /// <summary>
    /// Emits a yell that can be heard by a specified list of creatures.
    /// </summary>
    /// <param name="listenersToYell">The list of creatures that can hear the yell.</param>
    void Yell(List<ICreature> listenersToYell);

    /// <summary>
    ///     Changes monster's state based on targets and condition
    /// </summary>
    void UpdateState();

    void Escape();
    void Born(Location.Structs.Location location);
    void CreateSummon(ISummonService summonService);
    void PostAttack(MonsterCombatType type);
    bool IsImmune(Immunity immunity);
    bool IsImmune(DamageType damageType);
}