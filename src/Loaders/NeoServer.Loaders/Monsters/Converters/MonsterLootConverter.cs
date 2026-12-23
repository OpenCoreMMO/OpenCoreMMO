using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Monster.Loot;

namespace NeoServer.Loaders.Monsters.Converters;

public static class MonsterLootConverter
{
    /// <summary>
    ///     Loot chances are out of this number
    /// </summary>
    private const int MaxChance = 100_000;

    /// <summary>
    ///     Converts the &lt;loot&gt; element. A monster without one drops nothing.
    /// </summary>
    public static Loot Convert(XElement loot, MonsterLoadContext context)
    {
        return new Loot(ConvertItems(loot, context));
    }

    private static LootItem[] ConvertItems(XElement parent, MonsterLoadContext context)
    {
        var items = new List<LootItem>();

        foreach (var element in parent?.Elements() ?? [])
        {
            var item = ConvertItem(element, context);
            if (item is null)
            {
                continue;
            }

            items.Add(item);
        }

        return items.ToArray();
    }

    private static LootItem ConvertItem(XElement element, MonsterLoadContext context)
    {
        var itemType = FindItemType(element, context);
        if (itemType is null) return null;

        var amount = (ushort)Math.Clamp(element.Number("countmax", 1), 1, ushort.MaxValue);
        var chance = element.Number("chance", element.Number("chance1", MaxChance));
        if (chance > MaxChance)
        {
            context.Warn($"loot chance {chance} is over the maximum of {MaxChance}");
        }

        // A container's content can be written directly in it or inside an <inside> element
        var children = itemType.Group == ItemGroup.Container
            ? ConvertItems(element.Element("inside") ?? element, context)
            : [];

        ReportUnsupportedAttributes(element, context);

        return new LootItem(itemType, amount, (uint)Math.Clamp(chance, 0, MaxChance), children);
    }

    private static IItemType FindItemType(XElement element, MonsterLoadContext context)
    {
        if (element.TryReadNumber("id", out var id))
        {
            var itemType = context.FindItem(id);
            if (!string.IsNullOrEmpty(itemType?.Name)) return itemType;

            context.Warn($"unknown loot item id {id}");
            return null;
        }

        var name = element.Text("name");
        if (name is null)
        {
            context.Warn("loot entry without an id or a name");
            return null;
        }

        // Items can share a name, as a ring and its worn version do. A name then means the one with the lowest id,
        // and a monster that drops another one has to use its id.
        var namedItem = context.FindItems(name).MinBy(item => item.ServerId);
        if (namedItem is not null) return namedItem;

        context.Warn($"unknown loot item \"{name}\"");
        return null;
    }

    private static void ReportUnsupportedAttributes(XElement element, MonsterLoadContext context)
    {
        if (element.Attribute("subtype") is not null)
        {
            context.Unsupported("loot subtype");
        }

        if (element.Attribute("actionId") is not null)
        {
            context.Unsupported("loot actionId");
        }

        if (element.Attribute("text") is not null)
        {
            context.Unsupported("loot text");
        }
    }
}
