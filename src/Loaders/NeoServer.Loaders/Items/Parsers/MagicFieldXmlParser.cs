using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Items;

namespace NeoServer.Loaders.Items.Parsers;

/// <summary>
///     Reads the <c>field</c> attribute of <c>items.xml</c>. A field deals <c>initdamage</c> to a creature stepping
///     on it, then one damage every <c>ticks</c> milliseconds: each <c>damage</c> repeats <c>count</c> times or,
///     after a <c>start</c>, fades from that value until it adds up to the damage.
/// </summary>
public static class MagicFieldXmlParser
{
    private const int ShortestInterval = 1000;

    public static void Parse(ItemTypeAttributeList attributes, XElement fieldElement, string fieldName)
    {
        var interval = 0;
        var count = 1;
        var start = 0;
        var initialDamage = 0;
        var damages = new List<ushort>();

        // The order matters: count and start only apply to the damages that come after them.
        foreach (var element in fieldElement.Elements())
        {
            var key = element.Attribute("key")?.Value.ToLowerInvariant();
            if (!int.TryParse(element.Attribute("value")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out var value))
            {
                continue;
            }

            switch (key)
            {
                case "initdamage":
                    initialDamage = value;
                    break;
                case "ticks":
                    interval = value;
                    break;
                case "count":
                    count = Math.Max(1, value);
                    break;
                case "start":
                    start = Math.Max(0, value);
                    break;
                case "damage":
                    AddDamages(damages, value, count, start);
                    start = 0;
                    break;
            }
        }

        var field = new ItemTypeAttributeList();
        field.SetAttribute(ItemTypeAttribute.Ticks, (uint)Math.Max(ShortestInterval, interval));
        field.SetAttribute(ItemTypeAttribute.InitialDamage, (ushort)Math.Max(0, initialDamage));
        field.SetAttribute(ItemTypeAttribute.Damage, values: damages.ToArray());

        attributes.SetAttribute(ItemTypeAttribute.Field, fieldName, field);
        attributes.SetAttribute(ItemTypeAttribute.Type, "magicfield");
    }

    private static void AddDamages(List<ushort> damages, int damage, int count, int start)
    {
        if (start > 0)
        {
            ConditionDamage.AddFadingDamages(damages, damage, start);
            return;
        }

        for (var i = 0; i < count; i++)
        {
            damages.Add((ushort)Math.Abs(damage));
        }
    }
}
