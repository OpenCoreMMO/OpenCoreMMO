using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Creatures.Experience;
using NeoServer.Domain.Party;

namespace NeoServer.Domain.Creatures.Services;

public class ExperienceSharingService(IExperienceStageService experienceStageService) : IExperienceSharingService
{
    // TODO: Find a better way to declare these, like dependency injection or something.
    // I'm not super familiar with how EventHandlers are created yet.

    // Each base experience modifier and experience bonus contains its own logic for when to apply and how much.

    // The stage multiplier comes first so that each player's share of the damage is taken from the experience
    // that player would earn alone at their level.
    private readonly IEnumerable<IBaseExperienceModifier> _baseExperienceModifiers = new List<IBaseExperienceModifier>
    {
        new StageExperienceModifier(experienceStageService),
        new ProportionalExperienceModifier()
    };

    private readonly IEnumerable<IExperienceBonus> _experienceBonuses = new List<IExperienceBonus>
    {
        new SharedExperienceBonus(new SharedExperienceConfiguration())
    };

    public void Share(ICreature creature)
    {
        //TODO: implement player experience sharing for pvp enforced
        if (creature is not IMonster monster || monster.IsSummon) return;

        //do not create blood or corpse for monsters that are killed by another monster
        //if(creature is IMonster && by is IMonster and not Summon { Master: IPlayer }) return;

        foreach (var damageRecord in monster.ReceivedDamages)
        {
            if (damageRecord.Aggressor is not IPlayer player) continue;

            // Apply all base experience modifiers (e.g. monster experience based on portion of damage dealt).
            var baseExperience = monster.Experience;
            foreach (var modifier in _baseExperienceModifiers)
                baseExperience = modifier.GetModifiedBaseExperience(player, monster, baseExperience);

            // Determine each grouping of bonuses. All bonuses of the same type are added together.
            var bonusesByGroup = _experienceBonuses
                .Where(x => x.IsEnabled(player, monster))
                .GroupBy(x => x.BonusType)
                .ToDictionary(
                    x => x.Key,
                    x => CalculateTotalExperienceBonus(x, player, monster)
                );

            // Multiply the base experience by each bonus group value.
            // Ex. Monster Experience * Standard Bonuses * Stamina Bonuses * World Multiplier.
            var experience = baseExperience;
            foreach (var bonus in bonusesByGroup)
            {
                experience = ApplyBonus(experience, bonus.Value);
            }

            // Now that it's been calculated. Grant the player experience.
            player?.GainExperience(experience);
        }
    }

    /// <summary>
    ///     Multiplies the experience by the bonus. A single kill cannot grant more than <see cref="uint.MaxValue" />,
    ///     so a bonus on top of experience that is already close to it stays at that cap. The result is clamped before
    ///     it is narrowed because the language does not define out-of-range double to uint conversions, and they throw
    ///     when overflow checking is on.
    /// </summary>
    private static uint ApplyBonus(uint experience, double bonus)
    {
        return (uint)Math.Clamp(experience * (1 + bonus), 0.0, uint.MaxValue);
    }

    private static double CalculateTotalExperienceBonus(IEnumerable<IExperienceBonus> bonuses, IPlayer player,
        IMonster monster)
    {
        var amount = 0.0;
        foreach (var bonus in bonuses) amount += bonus.GetBonusFactorAmount(player, monster);
        return amount;
    }
}