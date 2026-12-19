namespace NeoServer.Server.Commands.WaitingInLine;

internal record Wait
{
    public int PlayerId;

    /// <summary>
    ///     The moment the slot expires, in Unix milliseconds.
    /// </summary>
    public long Timeout;

    public Wait(long timeout, int playerId)
    {
        Timeout = timeout;
        PlayerId = playerId;
    }
}