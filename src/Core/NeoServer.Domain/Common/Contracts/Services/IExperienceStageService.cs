namespace NeoServer.Domain.Common.Contracts.Services;

public interface IExperienceStageService
{
    /// <summary>
    ///     The multiplier applied to the experience a player earns from killing a monster.
    ///     It comes from the experience stage that contains the level or, when stages are disabled or none covers the
    ///     level, from the flat experience rate.
    /// </summary>
    /// <param name="level">The level of the player when the monster dies.</param>
    decimal GetMultiplier(ushort level);
}
