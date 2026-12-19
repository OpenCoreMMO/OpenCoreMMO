using NeoServer.Domain.Common.Contracts.Creatures;

namespace NeoServer.Domain.Creatures.Experience;

public interface IBaseExperienceModifier
{
    string Name { get; }

    /// <summary>
    ///     Modifies the base experience to be a new value. The amount is not limited to what a single reward can hold,
    ///     because a later modifier can still bring it back down (a small share of a huge reward is a modest amount).
    ///     The limit is applied once, when the experience is granted.
    /// </summary>
    /// <param name="player">The player gaining the experience.</param>
    /// <param name="monster">The monster being killed.</param>
    /// <param name="baseExperience">The input base experience.</param>
    /// <returns>The output base experience, as a whole number.</returns>
    double GetModifiedBaseExperience(IPlayer player, IMonster monster, double baseExperience);

    /// <summary>
    ///     Does the experience bonus apply to this situation?
    /// </summary>
    /// <param name="player">Player gaining experience.</param>
    /// <param name="monster">Monster that was killed.</param>
    bool IsEnabled(IPlayer player, IMonster monster);
}