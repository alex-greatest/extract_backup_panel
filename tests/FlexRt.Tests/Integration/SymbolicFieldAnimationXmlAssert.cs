using System.Globalization;
using System.Xml.Linq;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>Сверка прочитанных анимаций (Appearance, Visibility, Control enable, Movements) с readback XML TIA.</summary>
internal static class SymbolicFieldAnimationXmlAssert
{
    /// <summary>Имя первого тега в дочернем узле <c>Tag/Name</c> XML-элемента Openness.</summary>
    /// <returns>Имя тега либо <c>null</c>.</returns>
    public static string? TagName(XElement element) =>
        element.Descendants("Tag").Elements("Name").FirstOrDefault()?.Value;

    /// <summary>Сверить прочитанную Appearance (Range или Single bit) с XML-элементами анимаций.</summary>
    public static void AssertAppearance(IReadOnlyList<XElement> animations, AppearanceAnimation? actual)
    {
        var range = animations.FirstOrDefault(a => a.Name.LocalName == "Hmi.Dynamic.RangeAppearanceAnimation");
        var bit = animations.FirstOrDefault(a => a.Name.LocalName == "Hmi.Dynamic.SingleBitAppearanceAnimation");
        if (range is null && bit is null)
        {
            Assert.Null(actual);
            return;
        }
        Assert.NotNull(actual);
        Assert.NotNull(actual.Ranges);
        if (range is not null)
        {
            AssertRangeAppearance(range, actual, actual.Ranges);
        }
        else if (bit is not null)
        {
            AssertSingleBitAppearance(bit, actual, actual.Ranges);
        }
    }

    /// <summary>Сверить Appearance режима Range: тег, отсутствие номера бита, границы и цвета каждой строки.</summary>
    private static void AssertRangeAppearance(XElement range, AppearanceAnimation actual, IReadOnlyList<AppearanceRange> ranges)
    {
        Assert.Equal(TagName(range), actual.Tag);
        Assert.Null(actual.Bit);
        var rows = range.Element("ObjectList")!.Elements("Hmi.Dynamic.Range").ToList();
        Assert.Equal(rows.Count, ranges.Count);
        for (var i = 0; i < rows.Count; i++)
        {
            var ra = SymbolicFieldSteps.AttributesOf(rows[i]);
            var item = ranges[i];
            Assert.Equal(long.Parse(ra["LowerLimit"], CultureInfo.InvariantCulture), item.From);
            Assert.Equal(long.Parse(ra["UpperLimit"], CultureInfo.InvariantCulture), item.To);
            AssertAppearanceColors(ra, item);
        }
    }

    /// <summary>Сверить Appearance режима Single bit: тег, номер бита и цвета двух состояний.</summary>
    private static void AssertSingleBitAppearance(XElement bit, AppearanceAnimation actual, IReadOnlyList<AppearanceRange> ranges)
    {
        Assert.Equal(TagName(bit), actual.Tag);
        Assert.Equal(int.Parse(SymbolicFieldSteps.AttributesOf(bit)["BitPosition"], CultureInfo.InvariantCulture), actual.Bit);
        var states = bit.Element("ObjectList")!.Elements("Hmi.Dynamic.SingleBitPropertyValue")
            .OrderBy(item => int.Parse(SymbolicFieldSteps.AttributesOf(item)["BitPosition"], CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(2, ranges.Count);
        for (var i = 0; i < 2; i++)
        {
            AssertAppearanceColors(SymbolicFieldSteps.AttributesOf(states[i]), ranges[i]);
        }
    }

    /// <summary>Сверить прочитанные условия Visibility и Control enable с XML-элементами анимаций.</summary>
    public static void AssertConditions(IReadOnlyList<XElement> animations, IReadOnlyList<FieldCondition> actual)
    {
        var expected = animations.Where(a => a.Name.LocalName is "Hmi.Dynamic.VisibilityAnimation"
            or "Hmi.Dynamic.SingleBitVisibilityAnimation" or "Hmi.Dynamic.ObjectEnablingAnimation"
            or "Hmi.Dynamic.SingleBitObjectEnablingAnimation").ToList();
        Assert.Equal(expected.Count, actual.Count);
        foreach (var item in expected)
        {
            var kind = item.Name.LocalName.Contains("Enabling", StringComparison.Ordinal)
                ? FieldConditionKind.ControlEnable
                : FieldConditionKind.Visibility;
            var condition = actual.Single(c => c.Kind == kind);
            var attrs = SymbolicFieldSteps.AttributesOf(item);
            Assert.Equal(TagName(item), condition.Tag);
            Assert.Equal((attrs.GetValueOrDefault("Visible") ?? attrs["ObjectEnabled"]) == "true", condition.Active);
            if (item.Name.LocalName.Contains("SingleBit", StringComparison.Ordinal))
            {
                Assert.Equal(int.Parse(attrs["BitPosition"], CultureInfo.InvariantCulture), condition.Bit);
            }
            else
            {
                Assert.Equal(double.Parse(attrs["RangeStart"], CultureInfo.InvariantCulture), condition.From);
                Assert.Equal(double.Parse(attrs["RangeEnd"], CultureInfo.InvariantCulture), condition.To);
            }
        }
    }

    /// <summary>Сверить прочитанные движения с XML-элементами анимаций и начальной позицией поля.</summary>
    public static void AssertMovements(
        Dictionary<string, string> fieldAttrs,
        IReadOnlyList<XElement> animations,
        IReadOnlyList<FieldMovement> actual)
    {
        var expected = animations.Where(a => a.Name.LocalName.Contains("MovementAnimation", StringComparison.Ordinal)).ToList();
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            AssertMovement(fieldAttrs, expected[i], actual[i]);
        }
    }

    /// <summary>Сверить одно движение (Direct или по диапазону) с XML-элементом анимации.</summary>
    private static void AssertMovement(Dictionary<string, string> fieldAttrs, XElement item, FieldMovement move)
    {
        Assert.True(move.IsRead);
        if (item.Name.LocalName == "Hmi.Dynamic.DirectMovementAnimation")
        {
            var triggers = item.Element("ObjectList")!.Elements("Hmi.Dynamic.TagElementTrigger").ToList();
            var tagX = TagName(triggers.First(t => t.Attribute("CompositionName")?.Value == "XPosTag"));
            var tagY = TagName(triggers.First(t => t.Attribute("CompositionName")?.Value == "YPosTag"));
            Assert.True(move.Direct);
            Assert.Equal(tagX, move.TagX);
            Assert.Equal(tagY, move.TagY);
            return;
        }
        var attrs = SymbolicFieldSteps.AttributesOf(item);
        var left = int.Parse(fieldAttrs["Left"], CultureInfo.InvariantCulture);
        var top = int.Parse(fieldAttrs["Top"], CultureInfo.InvariantCulture);
        Assert.False(move.Direct);
        Assert.Equal(TagName(item), move.TagX);
        Assert.Equal(double.Parse(attrs["RangeStart"], CultureInfo.InvariantCulture), move.From);
        Assert.Equal(double.Parse(attrs["RangeEnd"], CultureInfo.InvariantCulture), move.To);
        Assert.Equal((left, top), (move.StartX, move.StartY));
        Assert.Equal((left + int.Parse(attrs.GetValueOrDefault("XDelta", "0"), CultureInfo.InvariantCulture),
            top + int.Parse(attrs.GetValueOrDefault("YDelta", "0"), CultureInfo.InvariantCulture)), (move.EndX, move.EndY));
    }

    /// <summary>Сверить цвета фона, текста и тип мигания одной строки Appearance.</summary>
    private static void AssertAppearanceColors(Dictionary<string, string> attrs, AppearanceRange actual)
    {
        Assert.Equal(attrs["BackColor"], RgbText.Cell(actual.BackgroundRgb).Display);
        Assert.Equal(attrs["ForeColor"], RgbText.Cell(actual.ForegroundRgb).Display);
        Assert.Equal(attrs["FlashingType"], AppearanceAnimationTexts.Flashing(actual.Flashing));
    }
}
