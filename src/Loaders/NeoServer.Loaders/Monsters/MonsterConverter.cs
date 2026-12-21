using System;
using System.Collections.Generic;
using System.Xml.Linq;
using NeoServer.Domain.Chat;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Creatures.Monster.Combat;
using NeoServer.Loaders.Monsters.Converters;

namespace NeoServer.Loaders.Monsters;

/// <summary>
///     Converts the &lt;monster&gt; element of a monster file into a monster type
/// </summary>
public class MonsterConverter(
    MonsterAttackConverter monsterAttackConverter,
    MonsterDefenseConverter monsterDefenseConverter,
    IMonsterTypeStore monsterTypeStore)
{
    private const int DefaultHealth = 100;
    private const int DefaultSpeed = 200;
    private const int DefaultStaticAttack = 95;

    /// <summary>
    ///     Returns null when the element cannot be used
    /// </summary>
    public IMonsterType Convert(XElement element, MonsterLoadContext context)
    {
        var name = element.Text("name");
        if (name is null)
        {
            context.Warn("the monster has no name");
            return null;
        }

        var monster = new MonsterType
        {
            Name = name,
            Description = element.Text("nameDescription") ?? $"a {name.ToLowerInvariant()}",
            Race = ReadRace(element.Text("race"), context),
            Experience = (uint)Math.Max(0, element.Number("experience")),
            Speed = MonsterXmlReader.ToUInt16(element.Number("speed", DefaultSpeed)),
            ManaCost = MonsterXmlReader.ToUInt16(element.Number("manacost")),
            Flags = ReadFlags(element.Element("flags"), context),
            Look = ReadLook(element.Element("look"), context),
            TargetChance = ReadIntervalChance(element.Element("targetchange")),
            ElementResistance = MonsterResistanceConverter.Convert(element.Element("elements"), context),
            Immunities = MonsterImmunityConverter.Convert(element.Element("immunities"), context),
            Loot = MonsterLootConverter.Convert(element.Element("loot"), context)
        };

        SetHealth(monster, element.Element("health"), context);
        SetAttacks(monster, element.Element("attacks"), context);
        SetDefenses(monster, element.Element("defenses"), context);
        SetVoices(monster, element.Element("voices"), context);
        (monster.MaxSummons, monster.Summons) = MonsterSummonConverter.Convert(element.Element("summons"), context);

        ReportUnsupportedFeatures(element, context);

        return monster;
    }

    private void SetAttacks(MonsterType monster, XElement attacks, MonsterLoadContext context)
    {
        monster.Attacks = monsterAttackConverter.Convert(attacks, context, out var longestRange);
        monster.HasDistanceAttack = longestRange > 0;
        monster.MaxRangeDistanceAttack = longestRange;
        monster.Spells = new Dictionary<string, MonsterCombatType>();

        foreach (var attack in monster.Attacks)
        {
            if (attack.Spell is null)
            {
                continue;
            }

            monster.Spells.TryAdd(attack.Spell.Name, attack);
        }
    }

    private void SetDefenses(MonsterType monster, XElement defenses, MonsterLoadContext context)
    {
        monster.Armor = MonsterXmlReader.ToUInt16(defenses?.Number("armor") ?? 0);
        monster.Defense = MonsterXmlReader.ToUInt16(defenses?.Number("defense") ?? 0);
        monster.Defenses = monsterDefenseConverter.Convert(defenses, monsterTypeStore, context);
    }

    private static void SetHealth(MonsterType monster, XElement health, MonsterLoadContext context)
    {
        if (health?.Attribute("now") is null || health.Attribute("max") is null)
        {
            context.Warn("health needs both now and max");
        }

        var max = Math.Max(0, health?.Number("max", DefaultHealth) ?? DefaultHealth);
        var current = Math.Max(0, health?.Number("now", DefaultHealth) ?? DefaultHealth);

        if (current > max)
        {
            context.Warn("health now is greater than health max");
            current = max;
        }

        monster.MaxHealth = (uint)max;
        monster.Health = (uint)current;
    }

    private static void SetVoices(MonsterType monster, XElement voices, MonsterLoadContext context)
    {
        if (voices is null) return;

        var sentences = new List<Voice>();

        foreach (var element in voices.Elements())
        {
            var sentence = element.Text("sentence");
            if (sentence is null)
            {
                context.Warn("voice without a sentence");
                continue;
            }

            var speechType = element.IsTrue("yell") ? SpeechType.MonsterYell : SpeechType.MonsterSay;
            sentences.Add(new Voice(sentence, speechType));
        }

        if (sentences.Count == 0) return;

        monster.Voices = sentences.ToArray();
        monster.VoiceConfig = ReadIntervalChance(voices);
    }

    /// <summary>
    ///     How often and how likely something happens. Without an interval it never does.
    /// </summary>
    private static IntervalChance ReadIntervalChance(XElement element)
    {
        var attribute = element?.Interval();
        var interval = MonsterXmlReader.ToUInt16(attribute is null
            ? 0
            : MonsterXmlReader.ParseNumber(attribute.Value));

        var chance = interval == 0 ? 0 : Math.Clamp(element?.Number("chance") ?? 0, 0, 100);

        return new IntervalChance(interval, (byte)chance);
    }

    private static Race ReadRace(string race, MonsterLoadContext context)
    {
        switch (race?.ToLowerInvariant())
        {
            case null or "blood" or "2": return Race.Bood;
            case "venom" or "1": return Race.Venom;
            case "undead" or "3": return Race.Undead;
            case "fire" or "4": return Race.Fire;
            case "energy" or "5": return Race.Energy;
            default:
                context.Warn($"unknown race \"{race}\"");
                return Race.Bood;
        }
    }

    private static Dictionary<LookType, ushort> ReadLook(XElement look, MonsterLoadContext context)
    {
        CheckLookType(look, context);
        CheckCorpse(look, context);

        return new Dictionary<LookType, ushort>
        {
            { LookType.Type, ReadLookValue(look, "type") },
            { LookType.Head, ReadLookValue(look, "head") },
            { LookType.Body, ReadLookValue(look, "body") },
            { LookType.Legs, ReadLookValue(look, "legs") },
            { LookType.Feet, ReadLookValue(look, "feet") },
            { LookType.Addon, ReadLookValue(look, "addons") },
            { LookType.Corpse, ReadLookValue(look, "corpse") }
        };
    }

    private static void CheckCorpse(XElement look, MonsterLoadContext context)
    {
        var corpse = ReadLookValue(look, "corpse");
        if (corpse == 0 || context.FindItem(corpse) is not null) return;

        context.Warn($"unknown corpse item {corpse}, so it leaves no corpse and drops no loot");
    }

    private static ushort ReadLookValue(XElement look, string name)
    {
        return MonsterXmlReader.ToUInt16(look?.Number(name) ?? 0);
    }

    private static void CheckLookType(XElement look, MonsterLoadContext context)
    {
        if (look?.Attribute("type") is not null) return;

        if (look?.Attribute("typeex") is not null)
        {
            context.Unsupported("monsters that look like an item (look typeex)");
            return;
        }

        context.Warn("look without a type");
    }

    private static Dictionary<CreatureFlagAttribute, ushort> ReadFlags(XElement flags, MonsterLoadContext context)
    {
        var values = new Dictionary<CreatureFlagAttribute, ushort>
        {
            { CreatureFlagAttribute.Attackable, 1 },
            { CreatureFlagAttribute.Hostile, 1 },
            { CreatureFlagAttribute.Pushable, 1 },
            { CreatureFlagAttribute.StaticAttack, DefaultStaticAttack },
            { CreatureFlagAttribute.TargetDistance, 1 }
        };

        foreach (var element in flags?.Elements() ?? [])
        {
            var attribute = element.FirstAttribute;
            if (attribute is null)
            {
                continue;
            }

            ReadFlag(attribute, values, context);
        }

        // A monster that pushes creatures cannot be pushed itself
        if (values.GetValueOrDefault(CreatureFlagAttribute.CanPushCreatures) > 0)
        {
            values[CreatureFlagAttribute.Pushable] = 0;
        }

        return values;
    }

    private static void ReadFlag(XAttribute attribute, Dictionary<CreatureFlagAttribute, ushort> values,
        MonsterLoadContext context)
    {
        var name = attribute.Name.LocalName.ToLowerInvariant();
        var enabled = (ushort)(attribute.IsTrue() ? 1 : 0);
        var number = MonsterXmlReader.ParseNumber(attribute.Value);

        switch (name)
        {
            case "summonable":
                values[CreatureFlagAttribute.Summonable] = enabled;
                return;
            case "attackable":
                values[CreatureFlagAttribute.Attackable] = enabled;
                return;
            case "hostile":
                values[CreatureFlagAttribute.Hostile] = enabled;
                return;
            case "illusionable":
                values[CreatureFlagAttribute.Illusionable] = enabled;
                return;
            case "convinceable":
                values[CreatureFlagAttribute.Convinceable] = enabled;
                return;
            case "pushable":
                values[CreatureFlagAttribute.Pushable] = enabled;
                return;
            case "canpushitems":
                values[CreatureFlagAttribute.CanPushItems] = enabled;
                return;
            case "canpushcreatures":
                values[CreatureFlagAttribute.CanPushCreatures] = enabled;
                return;
            case "isboss":
                values[CreatureFlagAttribute.IsBoss] = enabled;
                return;
            case "rewardboss":
                values[CreatureFlagAttribute.RewardBoss] = enabled;
                return;
            case "ignorespawnblock":
                values[CreatureFlagAttribute.IgnoreSpawnBlock] = enabled;
                return;
            case "lightcolor":
                values[CreatureFlagAttribute.LightColor] = MonsterXmlReader.ToUInt16(number);
                return;
            case "staticattack":
                values[CreatureFlagAttribute.StaticAttack] = (ushort)Math.Clamp(number, 0, 100);
                return;
            case "targetdistance":
                values[CreatureFlagAttribute.TargetDistance] = (ushort)Math.Clamp(number, 1, byte.MaxValue);
                return;
            case "runonhealth":
                values[CreatureFlagAttribute.RunOnHealth] = MonsterXmlReader.ToUInt16(number);
                return;
            case "challengeable" or "canwalkonenergy" or "canwalkonfire" or "canwalkonpoison":
                if (enabled == 0)
                {
                    context.Unsupported($"flag {name}=\"0\"");
                }

                return;
            case "hidehealth" or "lightlevel":
                if (number != 0 || enabled != 0)
                {
                    context.Unsupported($"flag {name}");
                }

                return;
            default:
                context.Warn($"unknown flag \"{name}\"");
                return;
        }
    }

    private static void ReportUnsupportedFeatures(XElement monster, MonsterLoadContext context)
    {
        if (monster.Attribute("skull") is not null)
        {
            context.Unsupported("monster skulls");
        }

        if (monster.Attribute("raceId") is not null)
        {
            context.Unsupported("bestiary race ids");
        }

        if (monster.Attribute("script") is not null)
        {
            context.Unsupported("monster Lua scripts");
        }

        if (monster.Element("script") is not null)
        {
            context.Unsupported("creature script events");
        }
    }
}
