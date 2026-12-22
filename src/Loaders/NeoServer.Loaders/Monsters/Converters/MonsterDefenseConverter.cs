using System;
using System.Collections.Generic;
using System.Xml.Linq;
using NeoServer.Domain.Combat.Defenses;
using NeoServer.Domain.Common.Contracts.Combat;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Spells;

namespace NeoServer.Loaders.Monsters.Converters;

public class MonsterDefenseConverter(SpellListManager spellListManager)
{
    /// <summary>
    ///     Converts the entries under &lt;defenses&gt;
    /// </summary>
    public ICombatDefense[] Convert(XElement defenses, IMonsterTypeStore monsterTypeStore, MonsterLoadContext context)
    {
        var converted = new List<ICombatDefense>();

        foreach (var element in defenses?.Elements() ?? [])
        {
            var entry = MonsterSpellEntry.Read(element, context);
            if (entry is null)
            {
                continue;
            }

            var defense = ConvertDefense(entry, monsterTypeStore, context);
            if (defense is null)
            {
                continue;
            }

            converted.Add(defense);
        }

        return converted.ToArray();
    }

    private ICombatDefense ConvertDefense(MonsterSpellEntry entry, IMonsterTypeStore monsterTypeStore,
        MonsterLoadContext context)
    {
        if (entry.IsScript)
        {
            context.Unsupported("attacks and defenses run by a Lua script");
            return null;
        }

        if (spellListManager.GetByName(entry.Name) is not null)
        {
            context.Unsupported("registered spells used as defenses");
            return null;
        }

        var name = entry.Name.ToLowerInvariant();
        var interval = (ushort)Math.Min(entry.Interval, ushort.MaxValue);

        switch (name)
        {
            case "healing":
                return new HealCombatDefense(entry.MinValue, entry.MaxValue, entry.AreaEffect)
                {
                    Chance = entry.Chance,
                    Interval = interval
                };
            case "speed":
                return ConvertHaste(entry, interval, context);
            case "invisible":
                return new InvisibleCombatDefense(entry.Duration(), entry.AreaEffect)
                {
                    Chance = entry.Chance,
                    Interval = interval
                };
            case "outfit":
                return ConvertOutfit(entry, interval, monsterTypeStore, context);
            case "effect" or "strength":
                context.Unsupported("defenses that only show an effect");
                return null;
            default:
                context.Unsupported($"{name} defenses");
                return null;
        }
    }

    private static ICombatDefense ConvertHaste(MonsterSpellEntry entry, ushort interval, MonsterLoadContext context)
    {
        if (!entry.TryReadSpeedChange(context, out var speedChange)) return null;

        if (speedChange.Min < 0)
        {
            context.Unsupported("speed defenses that slow the monster");
            return null;
        }

        return new HasteCombatDefense(entry.Duration(), speedChange, entry.AreaEffect)
        {
            Chance = entry.Chance,
            Interval = interval
        };
    }

    private static ICombatDefense ConvertOutfit(MonsterSpellEntry entry, ushort interval,
        IMonsterTypeStore monsterTypeStore, MonsterLoadContext context)
    {
        if (!entry.TryReadOutfitMonster(context, out var monsterName)) return null;

        return new IllusionCombatDefense(entry.Duration(), monsterName, entry.AreaEffect, monsterTypeStore)
        {
            Chance = entry.Chance,
            Interval = interval
        };
    }
}
