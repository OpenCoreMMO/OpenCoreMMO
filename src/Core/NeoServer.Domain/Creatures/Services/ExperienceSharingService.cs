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
            // The amount is a double so that a reward beyond what fits in a uint can still be split by damage;
            // it is only limited when it is granted.
            double baseExperience = monster.Experience;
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
                experience = Math.Truncate(experience * (1 + bonus.Value));
            }

            // Now that it's been calculated. Grant the player experience.
            player?.GainExperience(ToGrantedExperience(experience));
        }
    }

    /// <summary>
    ///     A single reward cannot hold more than <see cref="uint.MaxValue" />, so a larger amount is granted as that
    ///     cap. The limit is applied here, after the damage share and the bonuses, so that it caps what the player
    ///     actually earned instead of the full reward of the monster. It limits one reward, not what the player has
    ///     in total, and the player's own bonuses, such as stamina, are added on top when the experience is granted.
    ///     It is applied before narrowing because the language does not define out-of-range double to uint
    ///     conversions, and they throw when overflow checking is on. A share of no damage at all is not a number
    ///     and earns nothing.
    /// </summary>
    private static uint ToGrantedExperience(double experience)
    {
        if (double.IsNaN(experience) || experience <= 0) return 0;
        if (experience >= uint.MaxValue) return uint.MaxValue;
        return (uint)experience;
    }

    private static double CalculateTotalExperienceBonus(IEnumerable<IExperienceBonus> bonuses, IPlayer player,
        IMonster monster)
    {
        var amount = 0.0;
        foreach (var bonus in bonuses) amount += bonus.GetBonusFactorAmount(player, monster);
        return amount;
    }
}