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

    public DecayableItemManager(IDecayService decayService)
    {
        _decayService = decayService;
        _items = new PriorityQueue<IItem, DateTime>();
    }

    public void Add(IItem item)
    {
        if (item.Decay is null) return;

        var expiresAt = DateTime.UtcNow.AddSeconds(item.Decay.Remaining);
        _items.Enqueue(item, expiresAt);
    }

    public void DecayExpiredItems()
    {
        while (_items.Count > 0)
        {
            var item = _items.Peek();

            if (!item.IsDeleted && !item.Decay.IsPaused && !item.Decay.Expired) break;

            // an item can be queued more than once (for example when it is taken off and put
            // back on); after the first entry decays it the tracker is reset, so a stale
            // duplicate entry must not decay it again and remove a permanent item
            if (item.Decay.StartedToDecay && item.Decay.Expired) _decayService.Decay(item);

            _items.Dequeue();
        }
    }
}