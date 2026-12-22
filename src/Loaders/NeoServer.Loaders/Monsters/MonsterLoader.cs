using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Server.Configurations;
using NeoServer.Server.Helpers.Extensions;
using Serilog;

namespace NeoServer.Loaders.Monsters;

/// <summary>
///     Loads the monsters listed in monsters/monsters.xml. The name there identifies the monster and the file it
///     points to, relative to that folder, describes it.
/// </summary>
public class MonsterLoader(
    IMonsterTypeStore monsterTypeStore,
    IItemTypeStore itemTypeStore,
    ILogger logger,
    ServerConfiguration serverConfiguration,
    MonsterConverter monsterConverter)
{
    public void Load()
    {
        logger.Step("Loading monsters...", "{n} monsters loaded", () =>
        {
            var count = LoadMonsters();
            return [count];
        });
    }

    private int LoadMonsters()
    {
        var basePath = Path.Combine(serverConfiguration.Data, "monsters");
        var index = ReadIndex(Path.Combine(basePath, "monsters.xml"));
        var context = new MonsterLoadContext(index.Keys, itemTypeStore);
        var count = 0;

        foreach (var (name, file) in index)
        {
            context.CurrentMonster = name;

            var monster = ReadMonster(Path.Combine(basePath, file), context);
            if (monster is null)
            {
                continue;
            }

            monsterTypeStore.AddOrUpdate(name, monster);
            count++;
        }

        context.Log(logger);

        return count;
    }

    private Dictionary<string, string> ReadIndex(string path)
    {
        var root = XDocument.Load(path).Element("monsters") ??
                   throw new InvalidDataException($"{path} has no <monsters> element");

        var index = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase);

        foreach (var element in root.Elements())
        {
            var name = element.Text("name");
            var file = element.Text("file");

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(file))
            {
                logger.Warning("Monster index entry without a name or a file: {Entry}", element.ToString());
                continue;
            }

            if (!index.TryAdd(name, file))
            {
                logger.Warning("Monster {Monster} is listed more than once, the first entry is used", name);
            }
        }

        return index;
    }

    private IMonsterType ReadMonster(string path, MonsterLoadContext context)
    {
        try
        {
            var element = XDocument.Load(path).Element("monster");
            if (element is not null) return monsterConverter.Convert(element, context);

            context.Warn($"{path} has no <monster> element");
            return null;
        }
        catch (Exception exception)
        {
            // One broken file must not keep the server from starting
            logger.Error(exception, "Monster {Monster} could not be loaded from {Path}", context.CurrentMonster, path);
            return null;
        }
    }
}
