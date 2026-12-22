using System.Collections.Generic;
using System.IO;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Loaders.Items.Parsers;
using NeoServer.Loaders.OTB.Parsers;
using NeoServer.Loaders.OTB.Structure;
using NeoServer.Server.Configurations;
using NeoServer.Server.Helpers.Extensions;
using Serilog;

namespace NeoServer.Loaders.Items;

public class ItemTypeLoader(
    ILogger logger,
    ServerConfiguration serverConfiguration,
    IItemTypeStore itemTypeStore,
    IItemClientServerIdMapStore itemClientServerIdMapStore,
    ICoinTypeStore coinTypeStore)
{
    /// <summary>
    ///     Loads the OTB and XML files into a collection of ItemType objects
    /// </summary>
    public void Load()
    {
        logger.Step("Loading items", "{n} item types loaded", () =>
        {
            var basePath = $"{serverConfiguration.Data}/items/";

            var itemTypes = LoadOtb(basePath);

            new ItemTypeXmlParser(itemTypes, logger).Parse(Path.Combine(basePath, "items.xml"));

            foreach (var item in itemTypes)
            {
                itemTypeStore.AddOrUpdate(item.Key, item.Value);
                itemClientServerIdMapStore.AddOrUpdate(item.Value.ClientId, item.Key);

                // Currencies are the items that are worth something.
                if (item.Value.Attributes.HasAttribute(ItemTypeAttribute.Worth))
                {
                    coinTypeStore.AddOrUpdate(item.Key, item.Value);
                }
            }

            return [itemTypes.Count];
        });
    }

    private Dictionary<ushort, IItemType> LoadOtb(string basePath)
    {
        var fileStream = File.ReadAllBytes(Path.Combine(basePath, serverConfiguration.OTB));

        var otbNode = OtbBinaryTreeBuilder.Deserialize(fileStream);
        var otb = new Otb(otbNode);

        var items = otb.ItemNodes;
        var itemTypes = new Dictionary<ushort, IItemType>(items.Length);

        foreach (var node in items)
        {
            var parsed = ItemNodeParser.Parse(node);
            itemTypes[parsed.ServerId] = parsed;
        }

        return itemTypes;
    }
}
