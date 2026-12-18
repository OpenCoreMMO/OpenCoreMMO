using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Services;

namespace NeoServer.Domain.Tests.Helpers;

/// <summary>
///     Records the invalid operations, such as "Target lost.", sent to one player until it is disposed.
/// </summary>
public sealed class InvalidOperationRecorder : IDisposable
{
    private readonly uint _playerId;

    public InvalidOperationRecorder(IPlayer player)
    {
        _playerId = player.CreatureId;
        OperationFailService.OnInvalidOperation += Record;
    }

    public List<InvalidOperation> Operations { get; } = [];

    public void Dispose()
    {
        OperationFailService.OnInvalidOperation -= Record;
    }

    private void Record(uint playerId, InvalidOperation operation, EffectT effect)
    {
        if (playerId != _playerId) return;

        Operations.Add(operation);
    }
}
