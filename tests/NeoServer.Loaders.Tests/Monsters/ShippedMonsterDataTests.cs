using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Spells;
using NeoServer.Loaders.Items;
using NeoServer.Loaders.Monsters;
using NeoServer.Loaders.Monsters.Converters;
using NeoServer.Server.Configurations;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace NeoServer.Loaders.Tests.Monsters;

/// <summary>
///     Loads the monster files in the data folder together with the items they are played with
/// </summary>
public class ShippedMonsterDataTests : ILogEventSink
{
    private readonly List<string> _messages = [];

    public void Emit(LogEvent logEvent)
    {
        _messages.Add(logEvent.RenderMessage());
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Shipped_monsters_only_name_corpses_loot_and_summons_that_exist()
    {
        var dataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data"));
        var serverConfiguration = new ServerConfiguration(860, 860, null, "items.otb", dataPath, null, null, null, 0, 0,
            false, false, null);
        var logger = new LoggerConfiguration().WriteTo.Sink(this).CreateLogger();

        var itemTypeStore = new ItemTypeStore();
        new ItemTypeLoader(logger, serverConfiguration, itemTypeStore, new ItemClientServerIdMapStore(),
            new CoinTypeStore()).Load();

        var monsterTypeStore = new MonsterTypeStore();
        var spellListManager = new SpellListManager();
        var converter = new MonsterConverter(new MonsterAttackConverter(spellListManager),
            new MonsterDefenseConverter(spellListManager), monsterTypeStore);

        new MonsterLoader(monsterTypeStore, itemTypeStore, logger, serverConfiguration, converter).Load();

        monsterTypeStore.Map.Should().NotBeEmpty();
        _messages.Should().NotContain(message =>
            message.Contains("unknown corpse item") || message.Contains("unknown loot item") ||
            message.Contains("summons the unknown monster"));
    }
}
