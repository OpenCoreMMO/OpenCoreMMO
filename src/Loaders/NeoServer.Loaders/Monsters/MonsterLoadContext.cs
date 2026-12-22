using System;
using System.Collections.Generic;
using System.Linq;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Item;
using Serilog;

namespace NeoServer.Loaders.Monsters;

/// <summary>
///     What the monster files being loaded share: the monsters they can refer to, the items they can drop and the
///     problems found while reading them.
/// </summary>
public class MonsterLoadContext(IEnumerable<string> monsterNames, IItemTypeStore itemTypeStore)
{
    private const int LoggedMonstersPerFeature = 5;

    private readonly HashSet<string> _monsterNames = new(monsterNames, StringComparer.InvariantCultureIgnoreCase);
    private readonly List<(string Monster, string Problem)> _problems = [];
    private readonly SortedDictionary<string, SortedSet<string>> _unsupportedFeatures = new(StringComparer.Ordinal);
    private Dictionary<string, List<IItemType>> _itemsByName;

    /// <summary>
    ///     Name, as listed in the monster index, of the monster being read
    /// </summary>
    public string CurrentMonster { get; set; }

    public IReadOnlyList<(string Monster, string Problem)> Problems => _problems;
    public IReadOnlyDictionary<string, SortedSet<string>> UnsupportedFeatures => _unsupportedFeatures;

    public bool MonsterExists(string name)
    {
        return _monsterNames.Contains(name);
    }

    public IItemType FindItem(int serverId)
    {
        return serverId is > 0 and <= ushort.MaxValue ? itemTypeStore.Get((ushort)serverId) : null;
    }

    public IReadOnlyList<IItemType> FindItems(string name)
    {
        _itemsByName ??= GroupItemsByName();
        return _itemsByName.TryGetValue(name, out var items) ? items : [];
    }

    /// <summary>
    ///     Records something wrong in the current monster's file
    /// </summary>
    public void Warn(string problem)
    {
        _problems.Add((CurrentMonster, problem));
    }

    /// <summary>
    ///     Records that the current monster uses something the server cannot do yet
    /// </summary>
    public void Unsupported(string feature)
    {
        if (!_unsupportedFeatures.TryGetValue(feature, out var monsters))
        {
            monsters = new SortedSet<string>(StringComparer.InvariantCultureIgnoreCase);
            _unsupportedFeatures.Add(feature, monsters);
        }

        monsters.Add(CurrentMonster);
    }

    public void Log(ILogger logger)
    {
        foreach (var (monster, problem) in _problems)
        {
            logger.Warning("Monster {Monster}: {Problem}", monster, problem);
        }

        foreach (var (feature, monsters) in _unsupportedFeatures)
        {
            logger.Warning("Monster feature not supported: {Feature}. Used by {Count} monsters, such as {Monsters}",
                feature, monsters.Count, string.Join(", ", monsters.Take(LoggedMonstersPerFeature)));
        }
    }

    private Dictionary<string, List<IItemType>> GroupItemsByName()
    {
        var itemsByName = new Dictionary<string, List<IItemType>>(StringComparer.InvariantCultureIgnoreCase);

        foreach (var itemType in itemTypeStore.All)
        {
            if (string.IsNullOrEmpty(itemType.Name))
            {
                continue;
            }

            if (!itemsByName.TryGetValue(itemType.Name, out var items))
            {
                items = [];
                itemsByName.Add(itemType.Name, items);
            }

            items.Add(itemType);
        }

        // Some rings have a second item, with the same name, for while they are worn. That one is never loot.
        foreach (var items in itemsByName.Values)
        {
            if (items.Count > 1 && !items.TrueForAll(IsWornForm))
            {
                items.RemoveAll(IsWornForm);
            }
        }

        return itemsByName;
    }

    private static bool IsWornForm(IItemType itemType)
    {
        return itemType.Attributes.HasAttribute(ItemTypeAttribute.TransformDequipTo);
    }
}
