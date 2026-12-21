using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;

namespace NeoServer.Domain.Items.Items.Containers.Container;

public class ContainerWeight
{
    /// <summary>
    ///     The part of the weight that comes from the type of the container, as opposed to what is inside it.
    /// </summary>
    private float _ownWeight;

    public ContainerWeight(IContainer container)
    {
        _ownWeight = container.Metadata.Weight;
        Weight = _ownWeight;
        SubscribeToEvents(container);
    }

    public float Weight { get; private set; }

    private void ChangeWeight(float weight)
    {
        var oldWeight = Weight;
        Weight = weight;
        OnWeightChanged?.Invoke(weight - oldWeight);
    }

    internal void UpdateWeight(IContainer onContainer, float weightChange)
    {
        ChangeWeight(Weight + weightChange);
        UpdateParent(onContainer, weightChange);
    }

    /// <summary>
    ///     Makes the weight follow the type of the container when the type changes. Only the part that comes from the
    ///     type changes, and whatever carries the container (another container or the inventory) is told about the
    ///     difference.
    /// </summary>
    internal void UpdateOwnWeight(IContainer onContainer, float ownWeight)
    {
        var weightChange = ownWeight - _ownWeight;
        if (weightChange == 0) return;

        _ownWeight = ownWeight;
        UpdateWeight(onContainer, weightChange);
    }

    private void UpdateWeight(IContainer onContainer, byte slot, IItem item, sbyte differenceAmount)
    {
        var weight = differenceAmount * item.Metadata.Weight;
        ChangeWeight(Weight + weight);
        UpdateParent(onContainer, weight);
    }

    private void IncreaseWeight(IItem item, IContainer container)
    {
        var weight = item.Weight;

        ChangeWeight(Weight + weight);
        UpdateParent(container, weight);
    }

    private void UpdateParent(IContainer initialContainer, float weight)
    {
        var parent = initialContainer.Parent;
        if (parent is not Container container) return;

        container.OnChildWeightUpdated(weight);
    }

    private void DecreaseWeight(IContainer fromContainer, byte slot, IItem item, byte amountRemoved)
    {
        var weight = item.Weight > 0
            ? item.Weight
            : item.Metadata.Weight * amountRemoved;

        ChangeWeight(Weight - weight);
        UpdateParent(fromContainer, -weight);
    }

    private void SubscribeToEvents(IContainer container)
    {
        container.OnItemAdded += IncreaseWeight;
        container.OnItemRemovedEvent += DecreaseWeight;
        container.OnItemUpdated += UpdateWeight;
    }

    internal void SubscribeToWeightChangeEvent(WeightChange weightChange)
    {
        OnWeightChanged += weightChange;
    }

    internal void UnsubscribeFromWeightChangeEvent(WeightChange weightChange)
    {
        OnWeightChanged -= weightChange;
    }

    internal event WeightChange OnWeightChanged;
}