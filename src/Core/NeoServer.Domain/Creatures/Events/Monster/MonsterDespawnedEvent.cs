using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Creatures;

namespace NeoServer.Domain.Creatures.Events.Monster;

/// <summary>
///     Raised when a monster leaves the world without dying, so it leaves no corpse, loot or experience.
/// </summary>
public record MonsterDespawnedEvent(IMonster Monster) : IEvent;
