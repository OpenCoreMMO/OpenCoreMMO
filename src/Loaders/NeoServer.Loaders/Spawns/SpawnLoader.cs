using System.IO;
using NeoServer.Server.Configurations;
using NeoServer.Server.Helpers.Extensions;
using Serilog;

namespace NeoServer.Loaders.Spawns;

public class SpawnLoader(
    Domain.World.World world,
    ServerConfiguration serverConfiguration,
    SpawnXmlParser spawnXmlParser,
    ILogger logger)
{
    public void Load()
    {
        logger.Step("Loading spawns...", "{n} spawns loaded", () =>
        {
            var spawns = spawnXmlParser.Parse(GetSpawnFilePath());

            world.LoadSpawns(spawns);
            return [spawns.Count];
        });
    }

    private string GetSpawnFilePath()
    {
        var basePath = $"{serverConfiguration.Data}/world/";

        return Path.Combine(basePath, serverConfiguration.OTBM.Replace(".otbm", "-spawn.xml"));
    }
}
