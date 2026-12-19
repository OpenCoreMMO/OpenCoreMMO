using NeoServer.Data.Entities;

namespace NeoServer.Server.Commands.WaitingInLine;

public interface IWaitingQueueManager
{
    bool CanLogin(PlayerEntity player, out uint currentSlot);

    /// <summary>
    ///     Seconds the client is told to wait before it tries to log in again from the given queue slot.
    /// </summary>
    long GetTime(uint slot);
}