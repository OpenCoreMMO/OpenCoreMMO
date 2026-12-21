using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Parsers;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Spells;

namespace NeoServer.Loaders.Monsters.Converters;

public class MonsterAttackConverter(SpellListManager spellListManager)
{
    /// <summary>
    ///     Reach of an attack aimed at the target when its file sets no range. Monsters do not see farther.
    /// </summary>
    private const byte UnlimitedRange = 11;

    private const int DefaultBeamSpread = 3;

    /// <summary>
    ///     Conditions a melee hit can cause, by precedence: only the first one written is applied
    /// </summary>
    private static readonly (string Attribute, ConditionType Type, int Interval)[] MeleeConditions =
    [
        ("fire", ConditionType.Burning, 9000),
        ("poison", ConditionType.Poisoned, 4000),
        ("energy", ConditionType.Electrified, 10000),
        ("drown", ConditionType.Drowning, 5000),
        ("freeze", ConditionType.Freezing, 8000),
        ("dazzle", ConditionType.Dazzled, 10000),
        ("curse", ConditionType.Cursed, 4000)
    ];

    private static readonly Dictionary<string, (ConditionType Type, int Interval)> DamageConditions = new()
    {
        ["firecondition"] = (ConditionType.Burning, 10000),
        ["poisoncondition"] = (ConditionType.Poisoned, 4000),
        ["earthcondition"] = (ConditionType.Poisoned, 4000),
        ["energycondition"] = (ConditionType.Electrified, 10000),
        ["drowncondition"] = (ConditionType.Drowning, 5000),
        ["freezecondition"] = (ConditionType.Freezing, 10000),
        ["icecondition"] = (ConditionType.Freezing, 10000),
        ["cursecondition"] = (ConditionType.Cursed, 4000),
        ["deathcondition"] = (ConditionType.Cursed, 4000),
        ["dazzlecondition"] = (ConditionType.Dazzled, 10000),
        ["holycondition"] = (ConditionType.Dazzled, 10000),
        ["physicalcondition"] = (ConditionType.Bleeding, 4000),
        ["bleedcondition"] = (ConditionType.Bleeding, 4000)
    };

    /// <summary>
    ///     Converts the entries under &lt;attacks&gt;
    /// </summary>
    /// <param name="attacks">The &lt;attacks&gt; element, if the file has one</param>
    /// <param name="context">State of the load in progress</param>
    /// <param name="longestRange">Longest range written for an attack other than melee</param>
    public MonsterCombatType[] Convert(XElement attacks, MonsterLoadContext context, out byte longestRange)
    {
        longestRange = 0;
        var converted = new List<MonsterCombatType>();

        foreach (var element in attacks?.Elements() ?? [])
        {
            var entry = MonsterSpellEntry.Read(element, context);
            if (entry is null)
            {
                continue;
            }

            var attack = ConvertAttack(entry, context);
            if (attack is null)
            {
                continue;
            }

            converted.Add(attack);

            if (!IsMelee(entry))
            {
                longestRange = Math.Max(longestRange, entry.Range);
            }
        }

        // The likeliest attacks are tried first
        return converted.OrderByDescending(attack => attack.AttackChance).ToArray();
    }

    private MonsterCombatType ConvertAttack(MonsterSpellEntry entry, MonsterLoadContext context)
    {
        if (entry.IsScript)
        {
            context.Unsupported("attacks and defenses run by a Lua script");
            return null;
        }

        var attack = new MonsterCombatType
        {
            AttackChance = entry.Chance,
            Interval = entry.Interval
        };

        attack.CombatParameter = new CombatParameter
        {
            CooldownId = attack.Id,
            MinDamage = entry.MinValue,
            MaxDamage = entry.MaxValue,
            Range = entry.Range,
            ShootType = entry.ShootType,
            Effect = entry.AreaEffect
        };

        // A registered spell with the same name replaces the attack's own behavior
        attack.Spell = spellListManager.GetByName(entry.Name);
        if (attack.Spell is not null) return attack;

        if (!TryApplyArea(entry, attack, context)) return null;
        if (!TryApplyKind(entry, attack.CombatParameter, context)) return null;

        if (IsMelee(entry)) return attack;

        if (attack.NeedTarget && entry.Range == 0)
        {
            attack.CombatParameter.Range = UnlimitedRange;
        }

        ReportAreaLimits(entry, attack, context);

        return attack;
    }

    private static bool IsMelee(MonsterSpellEntry entry)
    {
        return "melee".Equals(entry.Name, StringComparison.InvariantCultureIgnoreCase);
    }

    private static bool TryApplyArea(MonsterSpellEntry entry, MonsterCombatType attack, MonsterLoadContext context)
    {
        var element = entry.Element;

        if (element.Attribute("ring") is not null)
        {
            context.Unsupported("ring shaped areas");
            return false;
        }

        var length = element.Number("length");
        if (length > 0)
        {
            // Beams start at the monster and follow the direction it faces
            var spread = element.Number("spread", DefaultBeamSpread);
            if (spread == 1)
            {
                context.Unsupported("beams with spread 1 (cast as a straight line)");
            }

            attack.CombatParameter.Length = MonsterXmlReader.ToByte(length);
            attack.CombatParameter.Spread = MonsterXmlReader.ToByte(spread);
            attack.NeedTarget = false;
        }

        var radius = element.Number("radius");
        if (radius > 0)
        {
            // Circles are centred on the target or on the monster
            attack.CombatParameter.Radius = MonsterXmlReader.ToByte(radius);
            attack.NeedTarget = element.IsTrue("target");
        }

        return true;
    }

    private static bool TryApplyKind(MonsterSpellEntry entry, CombatParameter parameter, MonsterLoadContext context)
    {
        var name = entry.Name.ToLowerInvariant();

        switch (name)
        {
            case "melee":
                ApplyMelee(entry, parameter);
                return true;
            case "physical" or "bleed" or "poison" or "earth" or "fire" or "energy" or "drown" or "ice" or "holy"
                or "death" or "lifedrain" or "manadrain":
                parameter.DamageType = DamageTypeParser.Parse(name);
                return true;
            case "firefield" or "poisonfield" or "energyfield":
                parameter.FieldAttack = true;
                parameter.DamageType = DamageTypeParser.Parse(name.Replace("field", string.Empty));
                parameter.MinDamage = 0;
                parameter.MaxDamage = 0;
                return true;
            case "speed":
                return TryApplySlow(entry, parameter, context);
            case "outfit":
                return TryApplyOutfit(entry, parameter, context);
            case "drunk":
                ApplyDrunk(entry, parameter, context);
                return true;
            case "effect" or "strength":
                // Deals no damage and only shows its effect
                return true;
            case "healing" or "invisible":
                context.Unsupported($"{name} attacks");
                return false;
        }

        if (DamageConditions.TryGetValue(name, out var condition))
        {
            ApplyDamageCondition(entry, parameter, condition, context);
            return true;
        }

        context.Warn($"unknown attack \"{entry.Name}\"");
        return false;
    }

    private static void ApplyMelee(MonsterSpellEntry entry, CombatParameter parameter)
    {
        var element = entry.Element;

        parameter.DamageType = DamageType.Melee;
        parameter.Range = 0;

        if (element.TryReadNumber("attack", out var attackValue) && element.TryReadNumber("skill", out var skill))
        {
            var maxDamage = Math.Ceiling(skill * (attackValue * 0.05) + attackValue * 0.5);

            parameter.MinDamage = 0;
            parameter.MaxDamage = MonsterXmlReader.ToUInt16((int)maxDamage);
        }

        parameter.Condition = ReadMeleeCondition(element);
    }

    private static CombatParameter.AttackCondition ReadMeleeCondition(XElement element)
    {
        var tick = element.Number("tick");

        foreach (var (attribute, type, interval) in MeleeConditions)
        {
            if (!element.TryReadNumber(attribute, out var value))
            {
                continue;
            }

            var damage = MonsterXmlReader.ToUInt16(Math.Abs(value));
            if (damage == 0) return null;

            return new CombatParameter.AttackCondition(type, (uint)(tick > 0 ? tick : interval))
            {
                MinDamage = damage,
                MaxDamage = damage
            };
        }

        return null;
    }

    private static bool TryApplySlow(MonsterSpellEntry entry, CombatParameter parameter, MonsterLoadContext context)
    {
        if (!entry.TryReadSpeedChange(context, out var speedChange)) return false;

        if (speedChange.Min > 0)
        {
            context.Unsupported("speed attacks that haste their target");
            return false;
        }

        parameter.Condition = new CombatParameter.AttackCondition(ConditionType.Paralyze, entry.Duration())
        {
            Value = speedChange
        };

        return true;
    }

    private static bool TryApplyOutfit(MonsterSpellEntry entry, CombatParameter parameter, MonsterLoadContext context)
    {
        if (!entry.TryReadOutfitMonster(context, out var monsterName)) return false;

        parameter.Condition = new CombatParameter.AttackCondition(ConditionType.Outfit, entry.Duration())
        {
            Value = monsterName
        };

        return true;
    }

    private static void ApplyDrunk(MonsterSpellEntry entry, CombatParameter parameter, MonsterLoadContext context)
    {
        parameter.Condition = new CombatParameter.AttackCondition(ConditionType.Drunk, entry.Duration());

        if (entry.Element.Attribute("drunkenness") is not null)
        {
            context.Unsupported("drunkenness strength");
        }
    }

    private static void ApplyDamageCondition(MonsterSpellEntry entry, CombatParameter parameter,
        (ConditionType Type, int Interval) condition, MonsterLoadContext context)
    {
        if (entry.Element.Attribute("start") is not null)
        {
            context.Unsupported("start damage of conditions");
        }

        if (entry.MaxValue == 0) return;

        var tick = entry.Element.Number("tick");

        parameter.Condition = new CombatParameter.AttackCondition(condition.Type,
            (uint)(tick > 0 ? tick : condition.Interval))
        {
            MinDamage = entry.MinValue,
            MaxDamage = entry.MaxValue
        };
    }

    private static void ReportAreaLimits(MonsterSpellEntry entry, MonsterCombatType attack, MonsterLoadContext context)
    {
        var parameter = attack.CombatParameter;
        if (parameter.Radius == 0 && parameter.Length == 0) return;

        if (parameter.Condition is not null)
        {
            context.Unsupported("conditions of area attacks (they only reach the monster's target)");
        }

        if (!attack.NeedTarget && entry.Range > 0)
        {
            context.Unsupported("range limits of areas that start at the monster");
        }
    }
}
