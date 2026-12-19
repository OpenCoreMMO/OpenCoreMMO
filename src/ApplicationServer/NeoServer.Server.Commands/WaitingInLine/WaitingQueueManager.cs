using System;
using System.Collections.Generic;
using NeoServer.Data.Entities;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.DataStores;
using NeoServer.Domain.Creatures.Player;

namespace NeoServer.Server.Commands.WaitingInLine;

public class WaitingQueueManager : IWaitingQueueManager
{
    /// <summary>
    ///     How long a queue slot outlives the retry time announced to the client, so a client that retries when told
    ///     to (plus network and login latency) still finds its place in line.
    /// </summary>
    private const long SlotGracePeriodSeconds = 15;

    private readonly ICreatureGameInstance _gameCreatureManager;
    private readonly IGroupStore _groupStore;
    private readonly TimeProvider _timeProvider;
    private readonly WaitListInfo info;

    public WaitingQueueManager(ICreatureGameInstance gameCreatureManager, IGroupStore groupStore,
        TimeProvider timeProvider = null)
    {
        _gameCreatureManager = gameCreatureManager;
        _groupStore = groupStore;
        _timeProvider = timeProvider ?? TimeProvider.System;
        info = new WaitListInfo();
    }

    public bool CanLogin(PlayerEntity player, out uint currentSlot)
    {
        currentSlot = 0;
        var group = _groupStore.Get(player.Group);

        //todo: implement check if accountype is game master if true should be return true.
        if (group?.FlagIsEnabled(PlayerFlag.CanAlwaysLogin) ?? false) return true;

        CleanupList(info.PriorityWaitList);
        CleanupList(info.WaitList);

        var maxPlayers = player.World.MaxCapacity;
        var playersOnlines = _gameCreatureManager.CountOnlinePlayers();
        if (maxPlayers == 0 ||
            (info.PriorityWaitList.Count == 0 && info.WaitList.Count == 0 && playersOnlines < maxPlayers)) return true;

        var result = info.FindClient(player);
        if (result.Item2 is not null)
        {
            currentSlot = result.Item3;
            if (playersOnlines + currentSlot <= maxPlayers)
            {
                result.Item1.Remove(result.Item2);
                return true;
            }

            result.Item2.Value.Timeout = GetSlotTimeout(currentSlot);
            return false;
        }

        currentSlot = (uint)info.PriorityWaitList.Count;
        if (player.Account.PremiumTimeEndAt.HasValue)
        {
            info.PriorityWaitList.AddLast(new Wait(GetSlotTimeout(++currentSlot), player.Id));
        }
        else
        {
            currentSlot += (uint)info.WaitList.Count;
            info.WaitList.AddLast(new Wait(GetSlotTimeout(++currentSlot), player.Id));
        }

        return false;
    }

    public long GetTime(uint slot)
    {
        if (slot < 5) return 5;
        if (slot < 10) return 10;
        if (slot < 20) return 20;
        if (slot < 50) return 60;
        return 120;
    }

    /// <summary>
    ///     The moment a slot expires, in Unix milliseconds: the retry time announced to the client, which
    ///     <see cref="GetTime" /> gives in seconds, plus <see cref="SlotGracePeriodSeconds" />.
    /// </summary>
    private long GetSlotTimeout(uint slot)
    {
        var timeoutSeconds = GetTime(slot) + SlotGracePeriodSeconds;
        return _timeProvider.GetUtcNow().AddSeconds(timeoutSeconds).ToUnixTimeMilliseconds();
    }

    private void CleanupList(LinkedList<Wait> list)
    {
        var time = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        var node = list.First;
        while (node != null)
            if (node.Value.Timeout - time <= 0)
            {
                var temp = node;
                node = node.Next;
                list.Remove(temp);
            }
            else
            {
                node = node.Next;
            }
    }
}