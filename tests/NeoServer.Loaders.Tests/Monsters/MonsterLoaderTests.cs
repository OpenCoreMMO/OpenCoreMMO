using System;
using System.IO;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Spells;
using NeoServer.Loaders.Monsters;
using NeoServer.Loaders.Monsters.Converters;
using NeoServer.Server.Configurations;
using Serilog.Core;
using Xunit;

namespace NeoServer.Loaders.Tests.Monsters;

public class MonsterLoaderTests : IDisposable
{
    private readonly string _dataPath = Directory.CreateTempSubdirectory("monsters").FullName;
    private readonly MonsterTypeStore _monsterTypeStore = new();

    public void Dispose()
    {
        Directory.Delete(_dataPath, true);
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData("Rats/rat.xml")]
    [InlineData("Arena/greenhorn/rat.xml")]
    [InlineData("monsters/rat.xml")]
    public void Monster_file_is_found_relative_to_the_index(string file)
    {
        WriteIndex($"""<monster name="Rat" file="{file}" />""");
        WriteMonster(file, "Rat");

        Load();

        _monsterTypeStore.Get("Rat").Name.Should().Be("Rat");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_is_known_by_the_name_in_the_index()
    {
        WriteIndex("""<monster name="Bone Beast" file="Skeletons/bonebeast.xml" />""");
        WriteMonster("Skeletons/bonebeast.xml", "Bonebeast");

        Load();

        _monsterTypeStore.Get("bone beast").Name.Should().Be("Bonebeast");
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Broken_monster_file_does_not_stop_the_others_from_loading()
    {
        WriteIndex("""
                   <monster name="Broken" file="Rats/broken.xml" />
                   <monster name="Missing" file="Rats/missing.xml" />
                   <monster name="Rat" file="Rats/rat.xml" />
                   """);
        WriteMonster("Rats/rat.xml", "Rat");
        File.WriteAllText(MonsterPath("Rats/broken.xml"), "<monster");

        Load();

        _monsterTypeStore.Map.Keys.Should().Equal("Rat");
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void First_entry_is_used_when_the_index_repeats_a_name()
    {
        WriteIndex("""
                   <monster name="Rat" file="Rats/rat.xml" />
                   <monster name="rat" file="Rats/cave_rat.xml" />
                   """);
        WriteMonster("Rats/rat.xml", "Rat");
        WriteMonster("Rats/cave_rat.xml", "Cave Rat");

        Load();

        _monsterTypeStore.Get("Rat").Name.Should().Be("Rat");
    }

    private void Load()
    {
        var spellListManager = new SpellListManager();
        var converter = new MonsterConverter(new MonsterAttackConverter(spellListManager),
            new MonsterDefenseConverter(spellListManager), _monsterTypeStore);

        var serverConfiguration = new ServerConfiguration(860, 860, null, null, _dataPath, null, null, null, 0, 0,
            false, false, null);

        new MonsterLoader(_monsterTypeStore, new ItemTypeStore(), Logger.None, serverConfiguration, converter).Load();
    }

    private void WriteIndex(string entries)
    {
        Directory.CreateDirectory(Path.Combine(_dataPath, "monsters"));
        File.WriteAllText(MonsterPath("monsters.xml"), $"<monsters>{entries}</monsters>");
    }

    private void WriteMonster(string file, string name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MonsterPath(file))!);
        File.WriteAllText(MonsterPath(file),
            $"""<monster name="{name}"><health now="20" max="20" /><look type="21" /></monster>""");
    }

    private string MonsterPath(string file)
    {
        return Path.Combine(_dataPath, "monsters", file);
    }
}
