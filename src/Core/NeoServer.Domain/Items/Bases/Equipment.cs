using System.Text;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Helpers;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Events.Player;
using NeoServer.Domain.Items.Factories.AttributeFactory;
using NeoServer.Domain.Items.Items.Attributes;
using NeoServer.Domain.Items.Events;

namespace NeoServer.Domain.Items.Bases;

public abstract class Equipment : BaseItem, IEquipment
{
    protected Equipment(IItemType type, Location location) : base(type, location)
    {
        SkillBonus = new SkillBonus(this);
        Protection = ProtectionFactory.Create(this);
    }

    public IProtection Protection { get; private set; }
    public ISkillBonus SkillBonus { get; private set; }

    protected abstract string PartialInspectionText { get; }
    public Func<ushort, IItemType> ItemTypeFinder { get; init; }
    public IPlayer PlayerDressing { get; set; }
    
    public string InspectionText
    {
        get
        {
            var stringBuilder = new StringBuilder();
            var attributeStringBuilder = new StringBuilder();

            void AppendAttributes(string attributes)
            {
                if (!string.IsNullOrWhiteSpace(attributes)) attributeStringBuilder.Append($", {attributes}");
            }

            AppendAttributes(PartialInspectionText);
            AppendAttributes($"{SkillBonus}");
            AppendAttributes($"{Protection}");

            if (attributeStringBuilder.Length > 0) stringBuilder.Append($"({attributeStringBuilder.Remove(0, 2)})");

            if (Decay is not null) stringBuilder.Append($" that {Decay}");
            if (Charges is not null && Charges.ShowAmount) stringBuilder.Append($" that {Charges}");
            return stringBuilder.ToString();
        }
    }

    public string CloseInspectionText => InspectionText;

    #region Protection

    public bool Protect(CombatDamage damage)
    {
        if (Charges?.IsEmpty ?? false) return false;
        var @protected = Protection?.Protect(damage) ?? false;
        if (@protected)
        {
            Charges?.DecreaseAmount();
        }
        return true;
    }

    #endregion

    public abstract bool CanBeDressed(IPlayer player);
    public byte[] Vocations => Metadata.Attributes.GetRequiredVocations();
    public ushort MinLevel => Metadata.Attributes.GetAttribute<ushort>(ItemTypeAttribute.MinimumLevel);

    #region Skill Bonus

    public void AddSkillBonus(IPlayer player)
    {
        if (Expired) return;
        SkillBonus?.AddSkillBonus(player);
    }

    public void RemoveSkillBonus(IPlayer player)
    {
        SkillBonus?.RemoveSkillBonus(player);
    }

    #endregion

    #region Dressable

    public void DressedIn(IPlayer player)
    {
        if (Guard.AnyNull(player)) return;
        TransformOnEquip();

        // the item may have changed into a type with protection, for example by decaying
        Protection ??= ProtectionFactory.Create(this);

        PlayerDressing = player;
        AddSkillBonus(player);
        StartDecay();
        EventAggregator.Invoke(new EquipmentEquippedEvent(player, this, Location.Slot));
        player.OnEquippedItem(this);
        EventAggregator.Invoke(new PlayerInventoryUpdateEvent(player, this, Location.Slot, true));
    }

    public void UndressFrom(IPlayer player)
    {
        if (Guard.AnyNull(player)) return;

        RemoveSkillBonus(player);
        
        player.OnUnequippedItem(this);

        TransformOnDequip();

        PlayerDressing = null;
        PauseDecay();
        
        EventAggregator.Invoke(new EquipmentUnequippedEvent(player, this, Location.Slot));
        EventAggregator.Invoke(new PlayerInventoryUpdateEvent(player, this, Location.Slot, false));
    }

    #endregion

    #region Decay

    // an item that decayed into a type without a duration keeps its tracker, but has nothing left to run out
    public bool Expired => Decay is { Duration: > 0, Expired: true };

    public void StartDecay()
    {
        if (Guard.AnyNull(Metadata)) return;
        if (Metadata.Attributes.TryGetAttribute<ushort>(ItemTypeAttribute.StopDecaying, out var stopDecaying) &&
            stopDecaying == 1) return;
        Decay?.StartDecay();
    }

    public void PauseDecay()
    {
        if (Metadata is null) return;

        var hasStopDecaying =
            Metadata.Attributes.TryGetAttribute<ushort>(ItemTypeAttribute.StopDecaying, out var stopDecaying);
        if (!hasStopDecaying || stopDecaying == 0) return;

        Decay?.PauseDecay();
    }

    #endregion

    #region Transformable

    public void TransformOnEquip()
    {
        if (!Metadata.Attributes.HasAttribute(ItemTypeAttribute.TransformEquipTo)) return;

        // the item data can name a transform target that does not exist
        if (TransformEquipItem is not { } equippedType) return;

        var before = Metadata;
        UpdateMetadata(equippedType);

        SkillBonus ??= new SkillBonus(this);
        Decay ??= DecayTrackerFactory.CreateIfItemIsDecayable(this);
        Protection ??= ProtectionFactory.Create(this);

        OnTransformed?.Invoke(before, Metadata);
    }

    public void TransformOnDequip()
    {
        if (!Metadata.Attributes.TryGetAttribute<ushort>(ItemTypeAttribute.TransformDequipTo, out _)) return;
        if (TransformDequipItem is not { } dequippedType) return;

        var before = Metadata;
        UpdateMetadata(dequippedType);

        OnTransformed?.Invoke(before, Metadata);
    }

    public IItemType TransformEquipItem =>
        ItemTypeFinder?.Invoke(Metadata.Attributes.GetAttribute<ushort>(ItemTypeAttribute.TransformEquipTo));

    public IItemType TransformDequipItem =>
        ItemTypeFinder?.Invoke(Metadata.Attributes.GetAttribute<ushort>(ItemTypeAttribute.TransformDequipTo));

    public event TransformEquipment OnTransformed;

    #endregion
}