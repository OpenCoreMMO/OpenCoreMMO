using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Services;

namespace NeoServer.Domain.Creatures.Experience;

/// <summary>
///     Multiplies the base experience of the monster by the multiplier of the player's experience stage.
/// </summary>
public class StageExperienceModifier(IExperienceStageService experienceStageService) : IBaseExperienceModifier
{
    public string Name => "Experience Stage";

    public uint GetModifiedBaseExperience(IPlayer player, IMonster monster, uint baseExperience)
    {
        // Decimal keeps fractional multipliers exact: 100 experience at 4.35x is 435, where a double product
        // would truncate it to 434.
        var experience = baseExperience * experienceStageService.GetMultiplier(player.Level);

        return (uint)Math.Min(experience, uint.MaxValue);
    }

    public bool IsEnabled(IPlayer player, IMonster monster)
    {
        return true;
    }
}
