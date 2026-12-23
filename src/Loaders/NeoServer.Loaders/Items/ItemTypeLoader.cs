using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using NeoServer.Loaders.Helpers;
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
    ///     Raised after items.json is applied and before item groups are decided, so that values items.json does not
    ///     carry can still be added.
    /// </summary>
    public event Action<IReadOnlyDictionary<ushort, IItemType>> OnItemTypesRead;

    /// <summary>
    ///     Loads the OTB and items.json files into a collection of ItemType objects
    /// </summary>
    public void Load()
    {
        logger.Step("Loading items", "{n} item types loaded", () =>
        {
            var basePath = $"{serverConfiguration.Data}/items/";

            //Preload items json
            var itemTypeMetadataList = GetItemTypeMetadataListAsync(basePath);

            var itemTypes = LoadOtb(basePath);

            LoadItemsJson(itemTypes, logger, itemTypeMetadataList.GetAwaiter().GetResult());

            OnItemTypesRead?.Invoke(itemTypes);

            SetGroups(itemTypes);

            foreach (var item in itemTypes)
            {
                itemTypeStore.AddOrUpdate(item.Key, item.Value);
                itemClientServerIdMapStore.AddOrUpdate(item.Value.ClientId, item.Key);

                if (item.Value.Attributes.GetAttribute(ItemTypeAttribute.Type)
                        ?.Equals("coin", StringComparison.InvariantCultureIgnoreCase) ?? false)
                    coinTypeStore.AddOrUpdate(item.Key, item.Value);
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

    private static void LoadItemsJson(Dictionary<ushort, IItemType> itemTypes, ILogger logger,
        ItemTypeMetadata[] itemTypeMetadataList)
    {
        var itemTypeMetadataParser = new ItemTypeMetadataParser(itemTypes);

        foreach (var metadata in itemTypeMetadataList) /**/
        {
            if (metadata.Id.HasValue)
            {
                itemTypeMetadataParser.AddMetadata(metadata, metadata.Id.Value);
                continue;
            }

            if (metadata.Fromid == null)
            {
                logger.Warning("No item found");
                continue;
            }

            if (metadata.Toid == null)
            {
                logger.Warning("fromId ({MetadataFromId}) without toId", metadata.Fromid);
                continue;
            }

            var id = metadata.Fromid.Value;
            while (id <= metadata.Toid) itemTypeMetadataParser.AddMetadata(metadata, id++);
        }
    }

    private static void SetGroups(Dictionary<ushort, IItemType> itemTypes)
    {
        foreach (var itemType in itemTypes.Values)
        {
            // item types with no name entry, so not in items.json, keep the group the OTB gave them
            if (itemType.Attributes.HasAttribute(ItemTypeAttribute.Name))
            {
                itemType.SetGroupIfNone();
            }
        }
    }

    private static Task<ItemTypeMetadata[]> GetItemTypeMetadataListAsync(string basePath)
    {
        return Task.Run(() =>
        {
            using var stream = File.OpenRead(Path.Combine(basePath, "items.json"));
            return JsonSerializer.Deserialize<ItemTypeMetadata[]>(stream, JsonSettings.Options) ?? [];
        });
    }
}