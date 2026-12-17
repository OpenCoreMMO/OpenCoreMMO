using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Location.Structs;

namespace NeoServer.Domain.Creatures.Monster;

/// <summary>
///     The area a monster from a spawn may roam: up to <see cref="Radius" /> sqm from its spawn point on each axis
///     and up to <see cref="FloorRange" /> floors above or below it. A monster that ends up outside it despawns.
///     Set in the game settings under <c>monsterSpawnArea</c>; a value of 0 or less turns that limit off.
/// </summary>
public sealed record MonsterSpawnArea(int Radius = 50, int FloorRange = 2)
{
    /// <summary>
    ///     50 sqm and 2 floors, used when the game settings do not set the area.
    /// </summary>
    public static readonly MonsterSpawnArea Default = new();

    /// <summary>
    ///     Indicates whether the location lies inside the area around the spawn point.
    ///     A monster without a spawn has no area, so every location counts as inside.
    /// </summary>
    public bool Contains(ISpawnPoint spawn, Location location)
    {
        if (spawn is null) return true;

        var spawnLocation = spawn.Location;
        if (Radius > 0 && spawnLocation.GetMaxSqmDistance(location) > Radius) return false;

        return FloorRange <= 0 || spawnLocation.GetFloorDistanceZ(location) <= FloorRange;
    }
}
