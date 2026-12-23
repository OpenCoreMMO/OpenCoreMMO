using System.Globalization;
using System.Text;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Helpers;

namespace NeoServer.Domain.Items.Inspection;

public class InspectionTextBuilder
{
    public static string Build(IThing thing, bool isClose = false, bool showInternalDetails = false)
    {
        if (thing is not IItem item) return string.Empty;

        var inspectionText = new StringBuilder();

        AddItemName(item, showInternalDetails, inspectionText);
        AddEquipmentAttributes(item, inspectionText);
        AddContainerVolume(item, inspectionText);
        inspectionText.AppendNewLine(".");
        AddRequirement(item, inspectionText);

        AddWeight(item, isClose, inspectionText);
        AddDescription(item, isClose, inspectionText);

        var finalText = inspectionText.ToString().TrimNewLine().AddEndOfSentencePeriod();

        return $"{finalText}";
    }

    private static void AddContainerVolume(IItem item, StringBuilder inspectionText)
    {
        if (item is not IContainer container) return;
        inspectionText.Append($" (Vol: {container.Capacity})");
    }

    public static bool IsApplicable(IThing thing)
    {
        return thing is IItem;
    }

    private static void AddRequirement(IItem item, StringBuilder inspectionText)
    {
        var result = RequirementInspectionTextBuilder.Build(item);
        if (string.IsNullOrWhiteSpace(result)) return;
        inspectionText.AppendNewLine(result);
    }

    private static void AddDescription(IItem item, bool isClose, StringBuilder inspectionText)
    {
        var worthyLine = GateOfExpertiseInspectionTextBuilder.BuildWorthyLine(item, isClose);
        if (!string.IsNullOrWhiteSpace(worthyLine))
        {
            inspectionText.AppendNewLine(worthyLine);
        }

        if (string.IsNullOrWhiteSpace(item.Metadata.Description))
        {
            return;
        }

        inspectionText.AppendNewLine(item.Metadata.Description);
    }

    private static void AddWeight(IItem item, bool isClose, StringBuilder inspectionText)
    {
        if (item.IsPickupable && isClose)
            inspectionText.AppendNewLine(
                $"{(IsCountedStack(item) ? "They weigh" : "It weighs")} {item.Weight.ToString("F", CultureInfo.InvariantCulture)} oz.");
    }

    private static bool IsCountedStack(IItem item) => item is ICumulative { Amount: > 1 } && item.Metadata.ShowCount;

    private static void AddItemName(IItem item, bool showInternalDetails, StringBuilder inspectionText)
    {
        if (showInternalDetails)
            inspectionText.AppendNewLine(
                $"ServerId: [{item.ServerId}]\nClientId: [{item.ClientId}]\nPos: {item.Location}");

        inspectionText.Append("You see ");
        inspectionText.Append(item is ICumulative { Amount: > 1 } stack
            ? GetStackName(stack)
            : GetNameWithArticle(item));
        inspectionText.Append(GateOfExpertiseInspectionTextBuilder.BuildLevelSuffix(item));
    }

    private static string GetStackName(ICumulative stack)
    {
        return IsCountedStack(stack) ? $"{stack.Amount} {stack.Plural}" : stack.Plural;
    }

    private static string GetNameWithArticle(IItem item)
    {
        var article = item.Article;

        return string.IsNullOrWhiteSpace(article) ? item.Name : $"{article} {item.Name}";
    }

    private static void AddEquipmentAttributes(IItem item, StringBuilder inspectionText)
    {
        if (item is IEquipment && !string.IsNullOrWhiteSpace(item.InspectionText))
            inspectionText.Append($" {item.InspectionText}");
    }
}