using Moq;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Npcs;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Events;
using NeoServer.Networking.EventHandlers.World.Tiles;
using NeoServer.Networking.Packets.Messages;
using NeoServer.Networking.Packets.Outgoing.Effect;
using NeoServer.Server.Common.Contracts.Network;
using Serilog.Core;

namespace NeoServer.Domain.Tests.World;

public class ThingRemovedFromTileEventHandlerTests
{
    private static readonly Location LeavingLocation = new(101, 100, 7);
    private static readonly Location WatcherLocation = new(104, 100, 7);

    public enum LeavingCreature
    {
        LoggingOutPlayer,
        DeadPlayer,
        Summon,
        DespawnedMonster,
        KilledMonster,
        Npc
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    [InlineData(LeavingCreature.LoggingOutPlayer)]
    [InlineData(LeavingCreature.Summon)]
    [InlineData(LeavingCreature.DespawnedMonster)]
    public void Players_see_a_poff_when_a_creature_that_leaves_no_corpse_leaves_the_map(
        LeavingCreature leavingCreature)
    {
        // Arrange
        var scenario = WatchedTileScenario.Create();
        var creature = scenario.Place(leavingCreature);

        // Act
        scenario.Map.RemoveCreature(creature);

        // Assert
        scenario.SentEffects().Should().Equal(EffectT.Puff);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    [InlineData(LeavingCreature.DeadPlayer)]
    [InlineData(LeavingCreature.KilledMonster)]
    [InlineData(LeavingCreature.Npc)]
    public void Players_see_no_poff_when_a_dead_creature_or_an_npc_leaves_the_map(LeavingCreature leavingCreature)
    {
        // Arrange
        var scenario = WatchedTileScenario.Create();
        var creature = scenario.Place(leavingCreature);

        // Act
        scenario.Map.RemoveCreature(creature);

        // Assert
        scenario.SentEffects().Should().BeEmpty();
    }

    /// <summary>
    ///     A player watching the tile a creature leaves, with every packet sent to that player kept for inspection.
    /// </summary>
    private sealed record WatchedTileScenario(IMap Map, Queue<IOutgoingPacket> SentPackets)
    {
        public static WatchedTileScenario Create()
        {
            EventAggregatorTestHelper.SetupEmptyEventAggregator();

            var mapEventAggregator = new Mock<IEventAggregator>();
            var map = MapTestDataBuilder.Build(mapEventAggregator.Object,
                () => MapTestDataBuilder.CreateTile(LeavingLocation),
                () => MapTestDataBuilder.CreateTile(WatcherLocation));

            var game = GameServerTestBuilder.Build(map);
            var handler = new ThingRemovedFromTileEventHandler(game, ScriptManagerTestBuilder.Build());
            mapEventAggregator
                .Setup(x => x.InvokeEvent(It.IsAny<ThingRemovedFromTileEvent>()))
                .Callback<IEvent>(e => handler.Handle((ThingRemovedFromTileEvent)e));

            var watcher = PlayerTestDataBuilder.Build(map: map);
            watcher.SetNewLocation(WatcherLocation);
            map.PlaceCreature(watcher);

            var sentPackets = new Queue<IOutgoingPacket>();
            var connection = new Mock<IConnection>();
            connection.Setup(x => x.OutgoingPackets).Returns(sentPackets);
            game.CreatureManager.AddPlayer(watcher, connection.Object);

            return new WatchedTileScenario(map, sentPackets);
        }

        public ICreature Place(LeavingCreature leavingCreature)
        {
            return leavingCreature switch
            {
                LeavingCreature.LoggingOutPlayer => PlacePlayer(),
                LeavingCreature.DeadPlayer => PlaceDeadPlayer(),
                LeavingCreature.Summon => PlaceSummon(),
                LeavingCreature.DespawnedMonster => PlaceDespawnedMonster(),
                LeavingCreature.KilledMonster => PlaceKilledMonster(),
                LeavingCreature.Npc => PlaceNpc(),
                _ => throw new ArgumentOutOfRangeException(nameof(leavingCreature), leavingCreature, null)
            };
        }

        public List<EffectT> SentEffects()
        {
            var effects = new List<EffectT>();
            foreach (var packet in SentPackets)
            {
                if (packet is not MagicEffectPacket effect) continue;

                var message = new NetworkMessage();
                effect.WriteToMessage(message);
                effects.Add((EffectT)message.GetMessageInBytes()[^1]);
            }

            return effects;
        }

        private IPlayer PlacePlayer()
        {
            return PlaceOnLeavingTile(PlayerTestDataBuilder.Build(2, "Leaving player", map: Map));
        }

        private IPlayer PlaceDeadPlayer()
        {
            // Enough experience that the death penalty takes no level, since losing a level restores health
            var player = PlaceOnLeavingTile(
                PlayerTestDataBuilder.Build(2, "Leaving player", experience: 12_000, map: Map));
            player.TakeDamage(MonsterTestDataBuilder.Build(map: Map), LethalBlow());
            return player;
        }

        private IMonster PlaceSummon()
        {
            var master = MonsterTestDataBuilder.Build(map: Map);
            return PlaceOnLeavingTile(MonsterTestDataBuilder.BuildSummon(master, map: Map));
        }

        private IMonster PlaceDespawnedMonster()
        {
            var monster = PlaceOnLeavingTile(MonsterTestDataBuilder.Build(map: Map));
            monster.Despawn();
            return monster;
        }

        private IMonster PlaceKilledMonster()
        {
            var monster = PlaceOnLeavingTile(MonsterTestDataBuilder.Build(map: Map));
            monster.TakeDamage(PlayerTestDataBuilder.Build(3, "Killer"), LethalBlow());
            return monster;
        }

        private INpc PlaceNpc()
        {
            var npcType = new NpcType { Name = "Eryn", MaxHealth = 100, Speed = 100 };
            var creatureFactory = CreatureFactoryTestBuilder.Build(Map, new CreatureGameInstance(Logger.None),
                npcTypes: [npcType]);

            return PlaceOnLeavingTile(creatureFactory.CreateNpc(npcType.Name));
        }

        private T PlaceOnLeavingTile<T>(T creature) where T : ICreature
        {
            creature.SetNewLocation(LeavingLocation);
            Map.PlaceCreature(creature);
            return creature;
        }

        private static CombatDamage LethalBlow()
        {
            return new CombatDamage(10_000, DamageType.Melee);
        }
    }
}
