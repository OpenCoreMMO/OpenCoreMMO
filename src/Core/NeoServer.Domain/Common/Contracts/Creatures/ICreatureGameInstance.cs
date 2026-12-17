using System.Collections.Immutable;

namespace NeoServer.Domain.Common.Contracts.Creatures;

public interface ICreatureGameInstance
{
    bool TryGetCreature(uint id, out ICreature creature);
    void Add(ICreature creature);
    IEnumerable<ICreature> All();
    bool TryRemove(uint id);

    /// <summary>
    ///     Keeps a monster from a spawn, after it died or despawned, until its spawn brings it back.
    ///     Its spawn time is counted from now. Monsters without a spawn are ignored.
    /// </summary>
    void AddKilledMonsters(IMonster monster);

    /// <summary>
    ///     Monsters waiting to respawn, each with the moment its spawn time started counting.
    /// </summary>
    ImmutableList<Tuple<IMonster, DateTimeOffset>> AllKilledMonsters();

    bool TryRemoveFromKilledMonsters(uint id);

    /// <summary>
    ///     Makes a waiting monster wait its whole spawn time again, counted from now.
    /// </summary>
    void RestartRespawnTimer(uint id);

    void AddPlayer(IPlayer player);
    bool TryGetPlayer(uint playerId, out IPlayer player);
    bool TryRemoveFromLoggedPlayers(uint id);
    IEnumerable<IPlayer> AllLoggedPlayers();
    int CountOnlinePlayers();
    List<ICreature> GetCreaturesToCheck(int index);
    void RemoveCreatureFromCheck(int group, int index);
}