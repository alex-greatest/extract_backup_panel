using System.Xml.Linq;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>Анимации Graphic I/O field по шаговым компиляциям TIA V21 для TP700 Comfort.</summary>
public sealed class GraphicFieldAnimationsRunTests
{
    /// <summary>Сверить Process value, Appearance, условия, движения и мигание при выходе за пределы с обратным XML TIA.</summary>
    [Theory]
    [InlineData("00_base", 0)]
    [InlineData("01_no_tag", 0)]
    [InlineData("02_appearance_range", 1)]
    [InlineData("03_appearance_bit", 1)]
    [InlineData("06_visibility_range_visible", 1)]
    [InlineData("07_visibility_range_invisible", 1)]
    [InlineData("08_visibility_bit", 1)]
    [InlineData("09_enable_range", 1)]
    [InlineData("10_enable_bit", 1)]
    [InlineData("12_direct_both", 1)]
    [InlineData("13_direct_x", 1)]
    [InlineData("14_direct_y", 1)]
    [InlineData("15_horizontal", 1)]
    [InlineData("16_vertical", 1)]
    [InlineData("17_diagonal", 1)]
    [InlineData("18_combined", 4)]
    [InlineData("19_plc_process", 0)]
    [InlineData("20_width_probe", 0)]
    [InlineData("21_tag_without_list", 0)]
    [InlineData("22_limit_flash_inout", 1)]
    [InlineData("23_limit_flash_bit_inout", 1)]
    public void Animations_MatchReadbackXml(string step, int animationsPerField)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.GraphicAnimations, $"{step}.fwc"));
        var xml = XDocument.Load(StepCopies.Path(StepCopies.GraphicAnimations, $"{step}_readback.xml"));
        var fields = xml.Descendants("Hmi.Screen.GraphicIOField").ToList();

        Assert.Empty(doc.Warnings);
        Assert.Equal(5, fields.Count);
        Assert.Equal(fields.Count, doc.GraphicFields.Count);
        foreach (var element in fields)
        {
            var attrs = SymbolicFieldSteps.AttributesOf(element);
            var obj = Assert.Single(doc.ScreenObjects, obj => obj.Name == attrs["ObjectName"]);
            var field = Assert.Single(doc.GraphicFields, field => field.Element == obj.Element);
            var mode = attrs["Mode"] == "InOutput" ? GraphicFieldMode.InputOutput : Enum.Parse<GraphicFieldMode>(attrs["Mode"]);
            Assert.Equal(mode, field.Mode);
            var objects = element.Element("ObjectList")!;
            AssertProcessTag(step, objects, field);

            var animations = objects.Elements().Where(item => item.Attribute("CompositionName")?.Value == "Animations").ToList();
            Assert.Equal(animationsPerField, animations.Count);
            var actual = doc.ObjectAnimations[field.Element];
            SymbolicFieldAnimationXmlAssert.AssertAppearance(animations, actual.Appearance);
            SymbolicFieldAnimationXmlAssert.AssertConditions(animations, actual.Conditions);
            SymbolicFieldAnimationXmlAssert.AssertMovements(attrs, animations, actual.Movements);
            Assert.Equal(attrs["FlashingOnLimitViolation"] == "true", field.FlashOnLimit == LimitFlashing.On);
        }
    }

    /// <summary>Сверить связь Process value с учётом исключения тега из FWC у списочных полей без Graphic list.</summary>
    private static void AssertProcessTag(string step, XElement objects, GraphicFieldGeneral field)
    {
        var properties = objects.Elements("Hmi.Screen.Property");
        if (step == "01_no_tag")
        {
            Assert.Empty(properties);
            Assert.Null(field.Tag);
            Assert.Null(field.TagVia);
            return;
        }
        var property = Assert.Single(properties);
        Assert.Equal("ProcessValue", property.Element("AttributeList")?.Element("Name")?.Value);
        var xmlTag = SymbolicFieldAnimationXmlAssert.TagName(property);
        Assert.NotNull(xmlTag);
        if (step == "21_tag_without_list" && field.Mode != GraphicFieldMode.TwoState)
        {
            Assert.False(field.HasList);
            Assert.Null(field.Tag);
        }
        else
        {
            Assert.Equal(xmlTag, field.Tag);
        }
        Assert.Null(field.TagVia);
    }
}
