using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Items;
using NeoServer.Loaders.OTB.Parsers;
using Serilog;

namespace NeoServer.Loaders.Items.Parsers;

/// <summary>
///     Applies the definitions of <c>items.xml</c> to the item types read from the OTB file.
/// </summary>
public class ItemTypeXmlParser(IReadOnlyDictionary<ushort, IItemType> itemTypes, ILogger logger)
{
    /// <summary>Capacity of a container whose definition has no <c>containerSize</c>.</summary>
    private const byte DefaultContainerCapacity = 8;

    public void Parse(string filePath)
    {
        var document = XDocument.Load(filePath);
        if (document.Root is null) return;

        foreach (var itemElement in document.Root.Elements())
        {
            ParseItem(itemElement);
        }

        SetDefaultContainerCapacity();
    }

    private void ParseItem(XElement itemElement)
    {
        if (TryReadId(itemElement, "id", out var id))
        {
            AddDefinition(itemElement, id);
            return;
        }

        if (!TryReadId(itemElement, "fromid", out var fromId))
        {
            logger.Warning("Item definition without id");
            return;
        }

        if (!TryReadId(itemElement, "toid", out var toId))
        {
            logger.Warning("Item definition with fromid {FromId} and without toid", fromId);
            return;
        }

        for (int itemId = fromId; itemId <= toId; itemId++)
        {
            AddDefinition(itemElement, (ushort)itemId);
        }
    }

    private static bool TryReadId(XElement itemElement, string attributeName, out ushort id)
    {
        return ushort.TryParse(itemElement.Attribute(attributeName)?.Value, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out id);
    }

    private void AddDefinition(XElement itemElement, ushort itemId)
    {
        if (!itemTypes.TryGetValue(itemId, out var itemType)) return;

        // The first definition of an item wins.
        if (!string.IsNullOrEmpty(itemType.Name))
        {
            logger.Debug("Item {ItemId} is defined more than once", itemId);
            return;
        }

        itemType.SetName(itemElement.Attribute("name")?.Value);

        if (itemElement.Attribute("article") is { } article) itemType.SetArticle(article.Value);
        if (itemElement.Attribute("plural") is { } plural) itemType.SetPlural(plural.Value);

        foreach (var attributeElement in itemElement.Elements())
        {
            SetAttribute(itemType.Attributes, attributeElement);
        }

        itemType.SetGroupIfNone();
    }

    private static void SetAttribute(ItemTypeAttributeList attributes, XElement attributeElement)
    {
        var key = attributeElement.Attribute("key")?.Value;
        if (key is null) return;

        var value = attributeElement.Attribute("value")?.Value;
        string maximumValue = null;

        // A range, such as the duration of a magic wall, has minvalue and maxvalue instead of value.
        if (value is null)
        {
            value = attributeElement.Attribute("minvalue")?.Value;
            maximumValue = attributeElement.Attribute("maxvalue")?.Value;

            if (value is null || maximumValue is null) return;
        }

        var attribute = ItemAttributeTranslation.Translate(key, out var isKnownAttribute);

        if (!isKnownAttribute)
        {
            attributes.SetCustomAttribute(key, value);
            return;
        }

        switch (attribute)
        {
            case ItemTypeAttribute.Weight:
                // The file has hundredths of an ounce.
                attributes.SetAttribute(attribute, int.Parse(value, CultureInfo.InvariantCulture) / 100f);
                return;
            case ItemTypeAttribute.Type:
            case ItemTypeAttribute.FloorChange:
                attributes.SetAttribute(attribute, value.ToLowerInvariant());
                return;
            case ItemTypeAttribute.Field:
                MagicFieldXmlParser.Parse(attributes, attributeElement, value.ToLowerInvariant());
                return;
        }

        attributes.SetAttribute(attribute, value);

        if (attribute == ItemTypeAttribute.Duration && maximumValue is not null)
        {
            attributes.SetAttribute(ItemTypeAttribute.DurationMax, maximumValue);
        }
    }

    private void SetDefaultContainerCapacity()
    {
        foreach (var itemType in itemTypes.Values)
        {
            if (itemType.Group != ItemGroup.Container) continue;
            if (itemType.Attributes.HasAttribute(ItemTypeAttribute.Capacity)) continue;

            itemType.Attributes.SetAttribute(ItemTypeAttribute.Capacity, DefaultContainerCapacity);
        }
    }
}
