using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Services;

namespace NeoServer.Domain.Creatures.Experience;

/// <summary>
///     Multiplies the base experience of the monster by the multiplier of the player's experience stage. The result is
///     not limited to what a single reward can hold, so the damage share that follows is taken from the full amount.
/// </summary>
public class StageExperienceModifier(IExperienceStageService experienceStageService) : IBaseExperienceModifier
{
    public string Name => "Experience Stage";

    public double GetModifiedBaseExperience(IPlayer player, IMonster monster, double baseExperience)
    {
        // Decimal keeps fractional multipliers exact: 100 experience at 4.35x is 435, where a double product
        // would truncate it to 434.
        var experience = (decimal)baseExperience * experienceStageService.GetMultiplier(player.Level);

        return (double)decimal.Truncate(experience);
    }

    public bool IsEnabled(IPlayer player, IMonster monster)
    {
        return true;
    }
}
