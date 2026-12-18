using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Creatures.Player;

namespace NeoServer.Domain.World.Models.Spawns;

public class SpawnManager(
    World world,
    IMap map,
    ICreatureGameInstance creatureGameInstance,
    ICreatureFactory creatureFactory,
    TimeProvider timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>
    ///     Brings back the monsters whose spawn time has passed since they died or despawned. While the spawn is
    ///     blocked the monster stays away and its spawn time starts again.
    /// </summary>
    public void Respawn()
    {
        var now = _timeProvider.GetUtcNow();

        foreach (var (monster, waitingSince) in creatureGameInstance.AllKilledMonsters())
        {
            if (monster.Spawn is not null)
            {
                var spawnTime = TimeSpan.FromSeconds(monster.Spawn.SpawnTime);

                if (now < waitingSince + spawnTime) continue;

                if (IsSpawnBlocked(monster))
                {
                    creatureGameInstance.RestartRespawnTimer(monster.CreatureId);
                    continue;
                }
            }

            if (creatureGameInstance.TryRemoveFromKilledMonsters(monster.CreatureId))
            {
                monster.Reborn();
            }
        }
    }

    /// <summary>
    ///     A spawn is blocked while the monster cannot enter its spawn tile, such as while a creature stands on it. It is
    ///     also blocked while a player has it on screen, unless that player is ignored by monsters or the monster ignores
    ///     the spawn block.
    /// </summary>
    private bool IsSpawnBlocked(IMonster monster)
    {
        var spawnLocation = monster.Spawn.Location;

        if (map[spawnLocation] is not IDynamicTile spawnTile || !spawnTile.CanEnter(monster)) return true;

        if (monster.Metadata.HasFlag(CreatureFlagAttribute.IgnoreSpawnBlock)) return false;

        foreach (var spectator in map.GetPlayersAtPositionZone(spawnLocation))
        {
            if (spectator is not IPlayer player) continue;
            if (player.Group.FlagIsEnabled(PlayerFlag.IgnoredByMonsters)) continue;
            if (player.CanSee(spawnLocation)) return true;
        }

        return false;
    }

    public void StartSpawn()
    {
        var monsters = world.Spawns
            .Where(x => x.Monsters is not null)
            .SelectMany(x => x.Monsters)
            .ToList();

        var npcs = world.Spawns
            .Where(x => x.Npcs is not null)
            .SelectMany(x => x.Npcs)
            .ToList();

        foreach (var monsterToSpawn in monsters)
        {
            var monster = creatureFactory.CreateMonster(monsterToSpawn.Name, monsterToSpawn.Spawn);

            if (monster == null) continue;
            monster.Born(monsterToSpawn.Spawn.Location);
        }

        foreach (var npcToSpawn in npcs)
        {
            var npc = creatureFactory.CreateNpc(npcToSpawn.Name, npcToSpawn.Spawn);
            if (npc is null) continue;

            creatureGameInstance.Add(npc);
            PlaceCreature(npcToSpawn, npc);
        }
    }

    private void PlaceCreature(ISpawn.ICreature monsterToSpawn, ICreature creature)
    {
        creature.SetNewLocation(monsterToSpawn.Spawn.Location);
        map.PlaceCreature(creature);
    }
}
