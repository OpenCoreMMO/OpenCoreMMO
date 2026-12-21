using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Spells.Entities;

namespace NeoServer.Domain.Combat.Defenses;

public class HasteCombatDefense(uint duration, SpeedChange speedChange, EffectT effect) : BaseCombatDefense
{
    public uint Duration { get; } = duration;
    public SpeedChange SpeedChange { get; } = speedChange;

    public override void Defend(ICombatActor actor)
    {
        var speedBoost = (ushort)Math.Clamp(SpeedChange.Roll(actor.RawSpeed), 0, ushort.MaxValue);

        // A new spell per cast keeps the rolled boost, so the same amount is removed when the haste ends.
        new HasteSpell(Duration, speedBoost, effect).Invoke(actor, null, false);
    }
}
