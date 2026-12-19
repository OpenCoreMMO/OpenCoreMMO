using System;
using System.IO;
using FluentAssertions;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Loaders.Spawns;
using NeoServer.Server.Configurations;
using Serilog;
using Xunit;

namespace NeoServer.Loaders.Tests.Spawns;

public class SpawnLoaderTests
{
    private const string TrollSpawnXml = """
        <spawns>
          <spawn centerx="1000" centery="1001" centerz="7" radius="1">
            <monster name="Troll" x="0" y="0" z="7" spawntime="60" />
          </spawn>
        </spawns>
        """;

    private const string DecoySpawnJson = """
        [{"centerx":"5","centery":"5","centerz":"7","radius":"1","monster":{"name":"Decoy","x":"0","y":"0","z":"7","spawntime":"60"}}]
        """;

    [Fact]
    [Trait("Category", "Integration")]
    public void Loader_loads_the_spawns_of_the_spawn_xml_named_after_the_map()
    {
        using var data = new TemporaryDataDirectory();
        data.WriteWorldFile("lonely-map-spawn.xml", TrollSpawnXml);
        var world = new NeoServer.Domain.World.World();

        CreateLoader(world, data, "lonely-map.otbm").Load();

        var spawn = world.Spawns.Should().ContainSingle().Subject;
        spawn.Location.Should().Be(new Location(1000, 1001, 7));
        spawn.Monsters.Should().ContainSingle().Which.Name.Should().Be("Troll");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Loader_ignores_a_spawn_json_file_that_sits_next_to_the_map()
    {
        using var data = new TemporaryDataDirectory();
        data.WriteWorldFile("lonely-map-spawn.xml", TrollSpawnXml);
        data.WriteWorldFile("lonely-map-spawn.json", DecoySpawnJson);
        var world = new NeoServer.Domain.World.World();

        CreateLoader(world, data, "lonely-map.otbm").Load();

        world.Spawns.Should().ContainSingle().Which.Location.Should().Be(new Location(1000, 1001, 7));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Loader_loads_no_spawns_when_the_map_has_only_a_spawn_json_file()
    {
        using var data = new TemporaryDataDirectory();
        data.WriteWorldFile("lonely-map-spawn.json", DecoySpawnJson);
        var world = new NeoServer.Domain.World.World();

        CreateLoader(world, data, "lonely-map.otbm").Load();

        world.Spawns.Should().BeEmpty();
    }

    private static SpawnLoader CreateLoader(NeoServer.Domain.World.World world, TemporaryDataDirectory data,
        string mapFileName)
    {
        var logger = new LoggerConfiguration().CreateLogger();
        var configuration = new ServerConfiguration(860, 860, mapFileName, "items.otb", data.Path, "OpenCore",
            "127.0.0.1", "extensions", 7171, 7172, false, false, null);

        return new SpawnLoader(world, configuration, new SpawnXmlParser(logger), logger);
    }

    private sealed class TemporaryDataDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("spawn-loader-tests");

        public TemporaryDataDirectory()
        {
            Directory.CreateDirectory(System.IO.Path.Combine(Path, "world"));
        }

        public string Path => _directory.FullName;

        public void Dispose()
        {
            _directory.Delete(true);
        }

        public void WriteWorldFile(string fileName, string content)
        {
            File.WriteAllText(System.IO.Path.Combine(Path, "world", fileName), content);
        }
    }
}
