using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml.Linq;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.World.Models;
using NeoServer.Domain.World.Models.Spawns;
using Serilog;

namespace NeoServer.Loaders.Spawns;

/// <summary>
///     Reads the spawns of a map from its spawn XML file, named after the map (<c>small.otbm</c> has <c>small-spawn.xml</c>).
/// </summary>
/// <remarks>
///     A <c>spawn</c> element is centered on <c>centerx</c>, <c>centery</c> and <c>centerz</c>. Each <c>monster</c> or
///     <c>npc</c> inside it gives its <c>name</c>, its <c>x</c> and <c>y</c> offset from the center and its
///     <c>spawntime</c> in seconds. The <c>z</c> floor defaults to the floor of the center and the <c>direction</c> the
///     creature faces (a number or a name) defaults to north. An entry that cannot be used is logged and skipped, so one
///     bad entry does not keep the rest of the map from loading.
/// </remarks>
public class SpawnXmlParser(ILogger logger)
{
    private const byte MaxFloor = Sector.MAP_MAX_LAYERS - 1;

    public List<Spawn> Parse(string filePath)
    {
        if (!File.Exists(filePath))
        {
            logger.Warning("Spawn file not found: {SpawnFilePath}", filePath);
            return [];
        }

        return Parse(XDocument.Load(filePath));
    }

    public List<Spawn> Parse(XDocument document)
    {
        var spawns = new List<Spawn>();
        if (document.Root is null) return spawns;

        foreach (var spawnElement in document.Root.Elements("spawn"))
        {
            var spawn = ParseSpawn(spawnElement);
            if (spawn is null)
            {
                continue;
            }

            spawns.Add(spawn);
        }

        return spawns;
    }

    private Spawn ParseSpawn(XElement spawnElement)
    {
        if (!TryReadInteger(spawnElement, "centerx", null, 0, ushort.MaxValue, out var centerX, out var error) ||
            !TryReadInteger(spawnElement, "centery", null, 0, ushort.MaxValue, out var centerY, out error) ||
            !TryReadInteger(spawnElement, "centerz", null, 0, MaxFloor, out var centerZ, out error) ||
            !TryReadInteger(spawnElement, "radius", 0, 0, byte.MaxValue, out var radius, out error))
        {
            logger.Warning("Skipping spawn {Spawn}: {Reason}", Describe(spawnElement), error);
            return null;
        }

        var center = new Location((ushort)centerX, (ushort)centerY, (byte)centerZ);

        List<ISpawn.ICreature> monsters = null;
        List<ISpawn.ICreature> npcs = null;

        foreach (var childElement in spawnElement.Elements())
        {
            var elementName = childElement.Name.LocalName;
            if (elementName is not ("monster" or "npc"))
            {
                logger.Warning("Ignoring unexpected element {Element} in the spawn at {SpawnCenter}",
                    Describe(childElement), center);
                continue;
            }

            var creature = ParseCreature(childElement, center);
            if (creature is null)
            {
                continue;
            }

            if (elementName == "monster")
            {
                monsters ??= [];
                monsters.Add(creature);
                continue;
            }

            npcs ??= [];
            npcs.Add(creature);
        }

        return new Spawn
        {
            Location = center,
            Radius = (byte)radius,
            Monsters = monsters?.ToArray(),
            Npcs = npcs?.ToArray()
        };
    }

    private Spawn.Creature ParseCreature(XElement creatureElement, Location spawnCenter)
    {
        var name = (string)creatureElement.Attribute("name");
        if (string.IsNullOrWhiteSpace(name))
        {
            LogSkippedCreature(creatureElement, spawnCenter, "attribute 'name' is missing");
            return null;
        }

        if (!TryReadInteger(creatureElement, "x", 0, short.MinValue, short.MaxValue, out var offsetX, out var error) ||
            !TryReadInteger(creatureElement, "y", 0, short.MinValue, short.MaxValue, out var offsetY, out error) ||
            !TryReadInteger(creatureElement, "z", spawnCenter.Z, 0, MaxFloor, out var floor, out error) ||
            !TryReadInteger(creatureElement, "spawntime", 0, 0, int.MaxValue, out var spawnTime, out error) ||
            !TryReadDirection(creatureElement, out var direction, out error))
        {
            LogSkippedCreature(creatureElement, spawnCenter, error);
            return null;
        }

        var creatureX = spawnCenter.X + offsetX;
        var creatureY = spawnCenter.Y + offsetY;
        if (creatureX is < 0 or > ushort.MaxValue || creatureY is < 0 or > ushort.MaxValue)
        {
            LogSkippedCreature(creatureElement, spawnCenter, "its offset places it outside the map");
            return null;
        }

        var location = new Location((ushort)creatureX, (ushort)creatureY, (byte)floor);

        return new Spawn.Creature
        {
            Name = name,
            Spawn = new SpawnPoint(location, spawnTime, direction)
        };
    }

    /// <summary>
    ///     Reads a whole number attribute. When the attribute is absent, <paramref name="defaultValue" /> is used, or it
    ///     is an error if there is no default. A value that is not a whole number within the range is an error.
    /// </summary>
    private static bool TryReadInteger(XElement element, string attributeName, int? defaultValue, int minimum,
        int maximum, out int value, out string error)
    {
        value = defaultValue ?? 0;
        error = null;

        var attribute = element.Attribute(attributeName);
        if (attribute is null)
        {
            if (defaultValue is not null)
            {
                return true;
            }

            error = $"attribute '{attributeName}' is missing";
            return false;
        }

        if (int.TryParse(attribute.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) &&
            value >= minimum && value <= maximum)
        {
            return true;
        }

        error = $"attribute '{attributeName}' must be a whole number from {minimum} to {maximum}, " +
                $"but is '{attribute.Value}'";
        return false;
    }

    /// <summary>
    ///     Reads the optional <c>direction</c> attribute, either as a number or as a direction name. Without it the
    ///     creature faces north.
    /// </summary>
    private static bool TryReadDirection(XElement element, out Direction direction, out string error)
    {
        direction = Direction.North;
        error = null;

        var attribute = element.Attribute("direction");
        if (attribute is null) return true;

        if (Enum.TryParse(attribute.Value, true, out direction) && direction.IsValid()) return true;

        direction = Direction.North;
        error = $"attribute 'direction' is not a valid direction: '{attribute.Value}'";
        return false;
    }

    private void LogSkippedCreature(XElement creatureElement, Location spawnCenter, string reason)
    {
        logger.Warning("Skipping {Creature} in the spawn at {SpawnCenter}: {Reason}", Describe(creatureElement),
            spawnCenter, reason);
    }

    private static string Describe(XElement element)
    {
        return $"<{element.Name.LocalName} {string.Join(' ', element.Attributes())}>";
    }
}
