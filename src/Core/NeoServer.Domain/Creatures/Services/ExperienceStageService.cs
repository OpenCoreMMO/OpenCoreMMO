using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Services;

namespace NeoServer.Domain.Creatures.Services;

/// <summary>
///     Resolves the experience multiplier of a player's level: the multiplier of the configured stage that contains
///     the level, or the flat experience rate when stages are disabled or no stage covers the level.
/// </summary>
/// <remarks>
///     The configuration is validated when the service is created, so a mistake in the stages stops the server at
///     startup instead of surfacing on the first kill.
/// </remarks>
public class ExperienceStageService(GameConfiguration configuration) : IExperienceStageService
{
    private readonly decimal _flatRate = GetValidatedFlatRate(configuration.ExperienceRate);
    private readonly Stage[] _stages = BuildStages(configuration.ExperienceStages);

    public decimal GetMultiplier(ushort level)
    {
        // Stages are sorted by level and never overlap, so the first stage that reaches the level is the only candidate.
        foreach (var stage in _stages)
        {
            if (level < stage.MinLevel)
            {
                break;
            }

            if (level <= stage.MaxLevel)
            {
                return stage.Multiplier;
            }
        }

        return _flatRate;
    }

    private static decimal GetValidatedFlatRate(decimal flatRate)
    {
        if (flatRate < 0)
        {
            throw new InvalidOperationException(
                $"Invalid game configuration: experienceRate cannot be negative, but it is {flatRate}.");
        }

        return flatRate;
    }

    private static Stage[] BuildStages(ExperienceStagesConfiguration stagesConfiguration)
    {
        if (stagesConfiguration is not { Enabled: true, Stages.Count: > 0 })
        {
            return [];
        }

        var stages = new Stage[stagesConfiguration.Stages.Count];

        for (var index = 0; index < stages.Length; index++)
        {
            stages[index] = ToStage(stagesConfiguration.Stages[index]);
        }

        Array.Sort(stages, static (first, second) => first.MinLevel.CompareTo(second.MinLevel));

        for (var index = 1; index < stages.Length; index++)
        {
            if (stages[index - 1].MaxLevel >= stages[index].MinLevel)
            {
                throw InvalidStages($"the stages for levels {stages[index - 1]} and {stages[index]} overlap.");
            }
        }

        return stages;
    }

    private static Stage ToStage(ExperienceStageConfiguration stageConfiguration)
    {
        var maxLevel = stageConfiguration.MaxLevel ?? int.MaxValue;

        if (stageConfiguration.MinLevel < 1)
        {
            throw InvalidStages($"minLevel must be at least 1, but a stage starts at {stageConfiguration.MinLevel}.");
        }

        if (maxLevel < stageConfiguration.MinLevel)
        {
            throw InvalidStages(
                $"maxLevel {maxLevel} is below minLevel {stageConfiguration.MinLevel} in one of the stages.");
        }

        if (stageConfiguration.Multiplier < 0)
        {
            throw InvalidStages(
                $"the stage from level {stageConfiguration.MinLevel} has a negative multiplier " +
                $"({stageConfiguration.Multiplier}).");
        }

        return new Stage(stageConfiguration.MinLevel, maxLevel, stageConfiguration.Multiplier);
    }

    private static InvalidOperationException InvalidStages(string reason)
    {
        return new InvalidOperationException($"Invalid game.experienceStages configuration: {reason}");
    }

    private readonly record struct Stage(int MinLevel, int MaxLevel, decimal Multiplier)
    {
        public override string ToString()
        {
            return MaxLevel == int.MaxValue ? $"{MinLevel}+" : $"{MinLevel}-{MaxLevel}";
        }
    }
}
