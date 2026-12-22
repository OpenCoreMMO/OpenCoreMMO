using NeoServer.Domain.Common.Helpers;

namespace NeoServer.Domain.Common.Combat.Structs;

/// <summary>
///     A change to a creature's speed in thousandths of its base speed. Negative values slow the creature down.
///     Each use rolls a value between <see cref="Min" /> and <see cref="Max" />.
/// </summary>
public readonly record struct SpeedChange(int Min, int Max)
{
    /// <summary>
    ///     Rolls the speed to add (positive) or remove (negative) for a creature with the given base speed
    /// </summary>
    public int Roll(ushort baseSpeed)
    {
        var first = baseSpeed * Min / 1000;
        var second = baseSpeed * Max / 1000;

        return GameRandom.Random.Next(Math.Min(first, second), maxValue: Math.Max(first, second) + 1);
    }
}
