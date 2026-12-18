using AutoFixture;
using NeoServer.Domain.Chat;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Monster.Combat;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterYellTests
{
    [Fact]
    public void Monster_doesnt_yell_if_has_no_voices()
    {
        var monster = MonsterTestDataBuilder.Build();
        monster.Metadata.Voices = [];
        monster.Metadata.VoiceConfig = new IntervalChance(100, 50);
        var yelled = false;
        EventAggregatorTestHelper.SetupEventAggregator<CreatureSayEvent>(_ => yelled = true);

        monster.Yell([]);

        yelled.Should().BeFalse();
    }

    [Fact]
    public void Monster_yells()
    {
        var sentence = new Fixture().Create<string>();

        var monster = MonsterTestDataBuilder.Build();
        monster.Metadata.Voices = [new Voice(sentence, SpeechType.Say)];
        monster.Metadata.VoiceConfig = new IntervalChance(100, 100);
        string yelledMessage = null;
        var listener = PlayerTestDataBuilder.Build();

        EventAggregatorTestHelper.SetupEventAggregator<CreatureSayEvent>(e => yelledMessage = e.Message);

        monster.Yell([listener]);

        yelledMessage.Should().Be(sentence);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Dead_monster_does_not_yell()
    {
        // Arrange
        var monster = MonsterTestDataBuilder.Build();
        monster.Metadata.Voices = [new Voice(new Fixture().Create<string>(), SpeechType.Say)];
        monster.Metadata.VoiceConfig = new IntervalChance(100, 100);
        var listener = PlayerTestDataBuilder.Build();

        var yelled = false;
        EventAggregatorTestHelper.SetupEventAggregator<CreatureSayEvent>(_ => yelled = true);
        monster.TakeDamage(listener, new CombatDamage(10_000, DamageType.Melee));

        // Act
        monster.Yell([listener]);

        // Assert
        yelled.Should().BeFalse();
    }
}
