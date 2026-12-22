using System;
using System.Xml.Linq;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Effects.Parsers;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Parsers;

namespace NeoServer.Loaders.Monsters.Converters;

/// <summary>
///     The settings that every entry under a monster's attacks and defenses has in common
/// </summary>
public class MonsterSpellEntry
{
    private const int DefaultInterval = 2000;
    private const int MaxChance = 100;
    private const int MaxRange = 22;
    private const int SlowestSpeedChange = -1000;

    private MonsterSpellEntry()
    {
    }

    public XElement Element { get; private init; }

    /// <summary>
    ///     Name as written; null for scripted entries
    /// </summary>
    public string Name { get; private init; }

    public bool IsScript { get; private init; }
    public uint Interval { get; private init; }
    public byte Chance { get; private init; }

    /// <summary>
    ///     How far the target can be; zero when not limited
    /// </summary>
    public byte Range { get; private init; }

    /// <summary>
    ///     The smaller and larger of the "min" and "max" values, without their sign
    /// </summary>
    public ushort MinValue { get; private init; }

    public ushort MaxValue { get; private init; }
    public ShootType ShootType { get; private set; }

    /// <summary>
    ///     None when the entry does not set one, so that a hit shows the effect of its damage type
    /// </summary>
    public EffectT AreaEffect { get; private set; } = EffectT.None;

    public static MonsterSpellEntry Read(XElement element, MonsterLoadContext context)
    {
        var name = element.Text("name");
        var isScript = element.Attribute("script") is not null;

        if (name is null && !isScript)
        {
            context.Warn($"<{element.Name.LocalName}> entry without a name");
            return null;
        }

        var min = Math.Abs((long)element.Number("min"));
        var max = Math.Abs((long)element.Number("max"));
        var interval = element.Interval();

        var entry = new MonsterSpellEntry
        {
            Element = element,
            Name = isScript ? null : name,
            IsScript = isScript,
            Interval = interval is null
                ? DefaultInterval
                : (uint)Math.Max(1, MonsterXmlReader.ParseNumber(interval.Value)),
            Chance = ReadChance(element, name, context),
            Range = (byte)Math.Min(unchecked((uint)element.Number("range")), MaxRange),
            MinValue = (ushort)Math.Min(Math.Min(min, max), ushort.MaxValue),
            MaxValue = (ushort)Math.Min(Math.Max(min, max), ushort.MaxValue)
        };

        entry.ReadEffects(context);

        return entry;
    }

    /// <summary>
    ///     Duration in milliseconds, or the fallback when the entry does not set one
    /// </summary>
    public uint Duration(int fallback = 10000)
    {
        return (uint)Math.Max(0, Element.Number("duration", fallback));
    }

    /// <summary>
    ///     Reads "speedchange", or "minspeedchange" and "maxspeedchange". With "speedchange" alone the change is rolled
    ///     between zero and that value.
    /// </summary>
    public bool TryReadSpeedChange(MonsterLoadContext context, out SpeedChange speedChange)
    {
        speedChange = default;
        var min = Element.Number("speedchange");
        var max = 0;

        if (Element.Attribute("speedchange") is null)
        {
            min = Element.Number("minspeedchange");
            max = Element.Number("maxspeedchange", min);
            max = max == 0 ? min : max;
        }

        if (min == 0)
        {
            context.Warn("speed without a speedchange value");
            return false;
        }

        if (min < SlowestSpeedChange)
        {
            context.Warn("speedchange cannot reduce speed below -1000");
            min = SlowestSpeedChange;
        }

        speedChange = new SpeedChange(min, max);
        return true;
    }

    /// <summary>
    ///     Reads which monster an outfit entry turns into
    /// </summary>
    public bool TryReadOutfitMonster(MonsterLoadContext context, out string monsterName)
    {
        monsterName = Element.Text("monster");

        if (monsterName is null && Element.Attribute("item") is not null)
        {
            context.Unsupported("outfit changes into an item");
            return false;
        }

        if (monsterName is not null && context.MonsterExists(monsterName)) return true;

        context.Warn($"outfit refers to the unknown monster \"{monsterName}\"");
        return false;
    }

    private static byte ReadChance(XElement element, string name, MonsterLoadContext context)
    {
        if (element.TryReadNumber("chance", out var chance))
        {
            return (byte)Math.Min(unchecked((uint)chance), MaxChance);
        }

        if (!"melee".Equals(name, StringComparison.InvariantCultureIgnoreCase))
        {
            context.Warn($"\"{name}\" has no chance value");
        }

        return MaxChance;
    }

    /// <summary>
    ///     Reads the child &lt;attribute key="..." value="..."/&gt; elements
    /// </summary>
    private void ReadEffects(MonsterLoadContext context)
    {
        foreach (var child in Element.Elements())
        {
            var key = child.Text("key");
            var value = child.Text("value");
            if (key is null || value is null)
            {
                continue;
            }

            if (key.Equals("shootEffect", StringComparison.InvariantCultureIgnoreCase))
            {
                ShootType = ShootTypeParser.Parse(value.ToLowerInvariant());
                if (ShootType == ShootType.None)
                {
                    context.Warn($"unknown shootEffect \"{value}\"");
                }

                continue;
            }

            if (key.Equals("areaEffect", StringComparison.InvariantCultureIgnoreCase))
            {
                AreaEffect = EffectParser.Parse(value.ToLowerInvariant());
                if (AreaEffect == EffectT.None)
                {
                    context.Warn($"unknown areaEffect \"{value}\"");
                }

                continue;
            }

            context.Warn($"unknown effect type \"{key}\"");
        }
    }
}
