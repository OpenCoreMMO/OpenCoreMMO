using System;
using System.Collections.Generic;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Server.Common.Contracts;

namespace NeoServer.Server.Managers;

public class DecayableItemManager : IDecayableItemManager
{
    private readonly IDecayService _decayService;
    private readonly PriorityQueue<IItem, DateTime> _items;
    private readonly HashSet<IItem> _queuedItems = [];

    public DecayableItemManager(IDecayService decayService)
    {
        _decayService = decayService;
        _items = new PriorityQueue<IItem, DateTime>();
    }

    public void Add(IItem item)
    {
        if (item.Decay is null) return;

        // One entry per item: starting again, for example when a ring is put back on, replaces the old expiry time.
        // The set spares new items, such as corpses, the linear search for an entry they don't have.
        if (!_queuedItems.Add(item))
        {
            _items.Remove(item, out _, out _);
        }

        var expiresAt = DateTime.UtcNow.AddSeconds(item.Decay.Remaining);
        _items.Enqueue(item, expiresAt);
    }

    public void DecayExpiredItems()
    {
        while (_items.Count > 0)
        {
            var item = _items.Peek();

            if (!item.IsDeleted && !item.Decay.IsPaused && !item.Decay.Expired) break;

            // Dequeue before decaying, because the next stage of the item queues it again.
            _items.Dequeue();
            _queuedItems.Remove(item);

            if (item.Decay.Expired) _decayService.Decay(item);
        }
    }
}