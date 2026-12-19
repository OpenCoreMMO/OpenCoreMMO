using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using FluentAssertions;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Loaders.Spawns;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace NeoServer.Loaders.Tests.Spawns;

public class SpawnXmlParserTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Parser_reads_the_center_and_radius_of_a_spawn()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1018" centery="1019" centerz="7" radius="3">
                <monster name="Troll" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        var spawn = spawns.Should().ContainSingle().Subject;
        spawn.Location.Should().Be(new Location(1018, 1019, 7));
        spawn.Radius.Should().Be(3);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Parser_places_a_creature_relative_to_the_center_of_its_spawn()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1018" centery="1019" centerz="7" radius="3">
                <monster name="Dragon Lord" x="2" y="-3" z="7" spawntime="45" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        var monster = spawns[0].Monsters.Should().ContainSingle().Subject;
        monster.Name.Should().Be("Dragon Lord");
        monster.Spawn.Location.Should().Be(new Location(1020, 1016, 7));
        monster.Spawn.SpawnTime.Should().Be(45);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Parser_keeps_monsters_and_npcs_of_a_spawn_in_separate_lists_in_file_order()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="2">
                <monster name="Troll" x="0" y="0" z="7" spawntime="60" />
                <npc name="Eryn" x="1" y="0" z="7" spawntime="60" />
                <monster name="Rat" x="-1" y="1" z="7" spawntime="30" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        var spawn = spawns.Should().ContainSingle().Subject;
        spawn.Monsters.Select(monster => monster.Name).Should().Equal("Troll", "Rat");
        spawn.Npcs.Select(npc => npc.Name).Should().Equal("Eryn");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Parser_returns_every_spawn_of_the_file_in_file_order()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1018" centery="1018" centerz="7" radius="1">
                <monster name="Trainer" x="0" y="0" z="7" spawntime="60" />
              </spawn>
              <spawn centerx="1023" centery="1025" centerz="7" radius="1">
                <monster name="Troll" x="0" y="0" z="7" spawntime="60" />
              </spawn>
              <spawn centerx="1024" centery="1030" centerz="7" radius="1">
                <npc name="Eryn" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Select(spawn => spawn.Location).Should().Equal(
            new Location(1018, 1018, 7), new Location(1023, 1025, 7), new Location(1024, 1030, 7));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_keeps_a_spawn_that_has_no_creatures()
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="33328" centery="32032" centerz="0" radius="1" />
            </spawns>
            """);

        var spawns = parser.Parse(document);

        var spawn = spawns.Should().ContainSingle().Subject;
        spawn.Monsters.Should().BeNull();
        spawn.Npcs.Should().BeNull();
        logs.Warnings.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_returns_nothing_when_the_file_has_no_spawns()
    {
        var (parser, logs) = CreateParser();

        var spawns = parser.Parse(XDocument.Parse("""<spawns />"""));

        spawns.Should().BeEmpty();
        logs.Warnings.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_puts_a_creature_on_the_floor_of_its_spawn_when_it_has_no_z()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="9" radius="1">
                <monster name="Troll" x="1" y="1" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns[0].Monsters.Should().ContainSingle().Which.Spawn.Location.Should().Be(new Location(1001, 1001, 9));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_puts_a_creature_on_its_own_floor_when_it_has_a_z()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <monster name="Troll" x="0" y="0" z="8" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns[0].Monsters.Should().ContainSingle().Which.Spawn.Location.Z.Should().Be(8);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_makes_a_creature_face_north_when_it_has_no_direction()
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <npc name="Eryn" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns[0].Npcs.Should().ContainSingle().Which.Spawn.Direction.Should().Be(Direction.North);
    }

    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData("0", Direction.North)]
    [InlineData("1", Direction.East)]
    [InlineData("2", Direction.South)]
    [InlineData("3", Direction.West)]
    [InlineData("7", Direction.NorthEast)]
    [InlineData("south", Direction.South)]
    [InlineData("West", Direction.West)]
    public void Parser_reads_the_direction_of_a_creature_as_a_number_or_a_name(string direction,
        Direction expectedDirection)
    {
        var (parser, _) = CreateParser();
        var document = XDocument.Parse($"""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <npc name="Eryn" x="0" y="0" z="7" spawntime="60" direction="{direction}" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns[0].Npcs.Should().ContainSingle().Which.Spawn.Direction.Should().Be(expectedDirection);
    }

    [Theory]
    [Trait("Category", "Validation")]
    [InlineData("""centery="1000" centerz="7" """)]
    [InlineData("""centerx="abc" centery="1000" centerz="7" """)]
    [InlineData("""centerx="-1" centery="1000" centerz="7" """)]
    [InlineData("""centerx="65536" centery="1000" centerz="7" """)]
    [InlineData("""centerx="1000" centery="1000" centerz="16" """)]
    [InlineData("""centerx="1000" centery="1000" """)]
    [InlineData("""centerx="1000" centery="1000" centerz="7" radius="300" """)]
    public void Parser_skips_a_spawn_with_an_invalid_center_and_keeps_the_others(string spawnAttributes)
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse($"""
            <spawns>
              <spawn {spawnAttributes}>
                <monster name="Troll" x="0" y="0" z="7" spawntime="60" />
              </spawn>
              <spawn centerx="2000" centery="2000" centerz="7" radius="1">
                <monster name="Rat" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Should().ContainSingle().Which.Location.Should().Be(new Location(2000, 2000, 7));
        logs.Warnings.Should().ContainSingle().Which.Should().Contain("Skipping spawn");
    }

    [Theory]
    [Trait("Category", "Validation")]
    [InlineData("""name="" x="0" y="0" z="7" spawntime="60" """)]
    [InlineData("""name="   " x="0" y="0" z="7" spawntime="60" """)]
    [InlineData("""x="0" y="0" z="7" spawntime="60" """)]
    public void Parser_skips_a_creature_without_a_name_and_keeps_the_others(string creatureAttributes)
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse($"""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <monster {creatureAttributes} />
                <monster name="Rat" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Should().ContainSingle().Which.Monsters.Should().ContainSingle().Which.Name.Should().Be("Rat");
        logs.Warnings.Should().ContainSingle().Which.Should().Contain("'name'");
    }

    [Theory]
    [Trait("Category", "Validation")]
    [InlineData("""name="Troll" x="abc" y="0" z="7" spawntime="60" """, "'x'")]
    [InlineData("""name="Troll" x="0" y="" z="7" spawntime="60" """, "'y'")]
    [InlineData("""name="Troll" x="40000" y="0" z="7" spawntime="60" """, "'x'")]
    [InlineData("""name="Troll" x="0" y="0" z="16" spawntime="60" """, "'z'")]
    [InlineData("""name="Troll" x="0" y="0" z="7" spawntime="-1" """, "'spawntime'")]
    [InlineData("""name="Troll" x="0" y="0" z="7" spawntime="soon" """, "'spawntime'")]
    [InlineData("""name="Troll" x="0" y="0" z="7" spawntime="60" direction="sideways" """, "'direction'")]
    [InlineData("""name="Troll" x="0" y="0" z="7" spawntime="60" direction="255" """, "'direction'")]
    public void Parser_skips_a_creature_with_an_invalid_attribute_and_keeps_the_others(string creatureAttributes,
        string expectedReason)
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse($"""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <monster {creatureAttributes} />
                <monster name="Rat" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Should().ContainSingle().Which.Monsters.Should().ContainSingle().Which.Name.Should().Be("Rat");
        logs.Warnings.Should().ContainSingle().Which.Should().Contain(expectedReason);
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(5, -10)]
    [InlineData(65535, 1)]
    public void Parser_skips_a_creature_whose_offset_places_it_outside_the_map(int centerX, int offsetX)
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse($"""
            <spawns>
              <spawn centerx="{centerX}" centery="1000" centerz="7" radius="1">
                <monster name="Troll" x="{offsetX}" y="0" z="7" spawntime="60" />
                <monster name="Rat" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Should().ContainSingle().Which.Monsters.Should().ContainSingle().Which.Name.Should().Be("Rat");
        logs.Warnings.Should().ContainSingle().Which.Should().Contain("outside the map");
    }

    [Fact]
    [Trait("Category", "Validation")]
    public void Parser_ignores_an_unexpected_element_inside_a_spawn_and_keeps_its_creatures()
    {
        var (parser, logs) = CreateParser();
        var document = XDocument.Parse("""
            <spawns>
              <spawn centerx="1000" centery="1000" centerz="7" radius="1">
                <monsters spawntime="60" x="0" y="0">
                  <monster name="Troll" />
                </monsters>
                <monster name="Rat" x="0" y="0" z="7" spawntime="60" />
              </spawn>
            </spawns>
            """);

        var spawns = parser.Parse(document);

        spawns.Should().ContainSingle().Which.Monsters.Should().ContainSingle().Which.Name.Should().Be("Rat");
        logs.Warnings.Should().ContainSingle().Which.Should().Contain("<monsters");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Parser_reads_the_spawns_of_an_xml_file()
    {
        var (parser, logs) = CreateParser();
        var directory = Directory.CreateTempSubdirectory("spawn-xml-parser-tests");

        try
        {
            var filePath = Path.Combine(directory.FullName, "small-spawn.xml");
            File.WriteAllText(filePath, """
                <?xml version="1.0"?>
                <spawns>
                	<spawn centerx="1018" centery="1018" centerz="7" radius="1">
                		<monster name="Trainer" x="0" y="0" z="7" spawntime="60" />
                	</spawn>
                	<spawn centerx="1024" centery="1030" centerz="7" radius="1">
                		<npc name="Eryn" x="0" y="0" z="7" spawntime="60" />
                	</spawn>
                </spawns>
                """);

            var spawns = parser.Parse(filePath);

            spawns.Should().HaveCount(2);
            spawns[0].Monsters.Should().ContainSingle().Which.Name.Should().Be("Trainer");
            spawns[1].Npcs.Should().ContainSingle().Which.Name.Should().Be("Eryn");
            logs.Warnings.Should().BeEmpty();
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Parser_returns_nothing_and_warns_when_the_file_does_not_exist()
    {
        var (parser, logs) = CreateParser();
        var missingFilePath = Path.Combine(Path.GetTempPath(), "spawn-xml-parser-tests", "missing-spawn.xml");

        var spawns = parser.Parse(missingFilePath);

        spawns.Should().BeEmpty();
        logs.Warnings.Should().ContainSingle().Which.Should().Contain("missing-spawn.xml");
    }

    private static (SpawnXmlParser Parser, WarningCollector Logs) CreateParser()
    {
        var logs = new WarningCollector();
        var logger = new LoggerConfiguration().WriteTo.Sink(logs).CreateLogger();

        return (new SpawnXmlParser(logger), logs);
    }

    private sealed class WarningCollector : ILogEventSink
    {
        public List<string> Warnings { get; } = [];

        public void Emit(LogEvent logEvent)
        {
            if (logEvent.Level != LogEventLevel.Warning) return;

            Warnings.Add(logEvent.RenderMessage());
        }
    }
}
