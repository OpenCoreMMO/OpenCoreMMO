using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using NeoServer.Domain.Common.Contracts.Creatures.Monsters;
using NeoServer.Domain.Creatures.Monster.Summon;

namespace NeoServer.Loaders.Monsters.Converters;

public static class MonsterSummonConverter
{
    private const int SummonLimit = 100;
    private const int DefaultInterval = 1000;
    private const int MaxChance = 100;

    /// <summary>
    ///     Converts the &lt;summons&gt; element
    /// </summary>
    public static (byte MaxSummons, IMonsterSummon[] Summons) Convert(XElement summons, MonsterLoadContext context)
    {
        var maxSummons = Math.Clamp(summons?.Number("maxSummons") ?? 0, 0, SummonLimit);
        if (maxSummons == 0) return (0, null);

        var converted = new List<IMonsterSummon>();

        foreach (var element in summons.Elements())
        {
            var name = element.Text("name");
            if (name is null)
            {
                context.Warn("summon without a name");
                continue;
            }

            var chance = Math.Min(element.Number("chance", MaxChance), MaxChance);
            var max = element.Number("max", maxSummons);
            if (chance <= 0 || max <= 0)
            {
                continue;
            }

            if (!context.MonsterExists(name))
            {
                context.Warn($"summons the unknown monster \"{name}\"");
                continue;
            }

            if (element.IsTrue("force"))
            {
                context.Unsupported("forced summons");
            }

            if (element.Elements().Any())
            {
                context.Unsupported("summon effects");
            }

            var interval = element.Interval();

            converted.Add(new MonsterSummon(name,
                interval is null
                    ? DefaultInterval
                    : (uint)Math.Max(1, MonsterXmlReader.ParseNumber(interval.Value)),
                (byte)chance,
                MonsterXmlReader.ToByte(max)));
        }

        return ((byte)maxSummons, converted.ToArray());
    }
}
