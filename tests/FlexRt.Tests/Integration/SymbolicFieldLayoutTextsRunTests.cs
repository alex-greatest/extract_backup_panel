using System.Globalization;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Раздел Layout (Margins и ShowDropDownButton) и вкладка Texts (<see cref="SymbolicFieldTexts.TextRows"/>)
/// символического поля на шаговых компиляциях <c>data/real/steps-symbolic-layout-texts/results/</c>
/// (Project1, V21, TP700 Comfort) и трёхъязычном образце <c>samples/a603/pdata.fwc</c>.
/// </summary>
public sealed class SymbolicFieldLayoutTextsRunTests
{
    /// <summary>Смещение u16 флага Button for selection list (ShowDropDownButton) в теле VIEW_COMBOBOX.</summary>
    private const int ComboDropDownButtonOffset = 0x28;

    /// <summary>Неподтверждённое значение флага Button for selection list для проверки возврата <c>null</c>.</summary>
    private const ushort UnknownDropDownButtonCode = 2;

    /// <summary>Margins и ShowDropDownButton во всех четырёх режимах совпадают с readback XML TIA.</summary>
    [Theory]
    [InlineData("00_combo_base", "InOutput")]
    [InlineData("01_combo_margins", "InOutput")]
    [InlineData("02_combo_no_button", "InOutput")]
    [InlineData("04_combo_fit", "InOutput")]
    [InlineData("05_input_margins", "Input")]
    [InlineData("06_output_margins", "Output")]
    [InlineData("07_state_base", "TwoState")]
    [InlineData("08_state_margins", "TwoState")]
    public void LayoutSteps_MarginsAndDropDownButtonMatchReadbackXml(string step, string mode)
    {
        var (_, attrs) = SymbolicFieldSteps.ReadSymbolicXml(StepCopies.Path(StepCopies.SymbolicLayoutTexts, $"{step}_readback.xml"));
        var (_, field) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(StepCopies.SymbolicLayoutTexts, $"{step}.fwc"), mode);

        var margins = field.Appearance?.Text?.Margins;
        Assert.NotNull(margins);
        Assert.Equal(int.Parse(attrs["LeftMargin"], CultureInfo.InvariantCulture), margins.Left);
        Assert.Equal(int.Parse(attrs["RightMargin"], CultureInfo.InvariantCulture), margins.Right);
        Assert.Equal(int.Parse(attrs["TopMargin"], CultureInfo.InvariantCulture), margins.Top);
        Assert.Equal(int.Parse(attrs["BottomMargin"], CultureInfo.InvariantCulture), margins.Bottom);

        bool? expectedDropDown = mode is "InOutput" or "Input" ? bool.Parse(attrs["ShowDropDownButton"]) : null;
        Assert.Equal(expectedDropDown, field.ShowDropDownButton);
    }

    /// <summary>
    /// Вкладка Texts: у TwoState выводятся непустые Text OFF, Text ON и Tooltip, у InOutput — только непустой Tooltip,
    /// а пустые строки не добавляются.
    /// </summary>
    [Fact]
    public void TextRows_ReturnsTwoStateLabelsAndTooltipMatchingTiaReferences()
    {
        var stateRows = ReadTextRows(StepCopies.SymbolicLayoutTexts, "09_state_texts.fwc", "TwoState");
        Assert.Equal(3, stateRows.Count);
        Assert.Equal($"{SymbolicFieldSteps.StepObjectName}\\Text OFF", stateRows[0].Reference);
        Assert.Equal(["Off label"], stateRows[0].Values);
        Assert.Equal($"{SymbolicFieldSteps.StepObjectName}\\Text ON", stateRows[1].Reference);
        Assert.Equal(["On label"], stateRows[1].Values);
        Assert.Equal($"{SymbolicFieldSteps.StepObjectName}\\Tooltip", stateRows[2].Reference);
        Assert.Equal(["TwoState tip"], stateRows[2].Values);

        var tipRow = Assert.Single(ReadTextRows(StepCopies.SymbolicProperties, "06_combo_tooltip.fwc", "InOutput"));
        Assert.Equal($"{SymbolicFieldSteps.StepObjectName}\\Tooltip", tipRow.Reference);
        Assert.Equal(["Symbolic hint"], tipRow.Values);

        Assert.Empty(ReadTextRows(StepCopies.SymbolicLayoutTexts, "00_combo_base.fwc", "InOutput"));
    }

    /// <summary>A603A0097 (три языка Runtime): Margins и ShowDropDownButton читаются у всех 19 полей, у TwoState — 3 языка в Texts.</summary>
    [Fact]
    public void A603_ReadsMarginsDropDownButtonAndMultilingualTwoStateTexts()
    {
        var doc = SymbolicFieldSteps.A603.Value;
        Assert.Empty(doc.Warnings);
        Assert.All(doc.SymbolicFields, field =>
        {
            Assert.NotNull(field.Appearance?.Text?.Margins);
            if (field.Mode is SymbolicFieldMode.Input or SymbolicFieldMode.InputOutput)
            {
                Assert.True(field.ShowDropDownButton);
            }
            else
            {
                Assert.Null(field.ShowDropDownButton);
            }
        });

        var strings = LanguageStrings.Of(doc);
        var tooltips = new ScreenObjectTooltips(doc);
        var twoState = SymbolicFieldSteps.ByName(doc, "Symbolic IO Field_5", SymbolicFieldMode.TwoState);
        var rows = SymbolicFieldTexts.TextRows(twoState, "Symbolic IO Field_5", strings, tooltips);

        Assert.Equal(["Symbolic IO Field_5\\Text OFF", "Symbolic IO Field_5\\Text ON"], rows.Select(row => row.Reference));
        Assert.All(rows, row => Assert.Equal(3, row.Values.Count));
    }

    /// <summary>Неподтверждённое значение u16 в слоте Button for selection list оставляет ShowDropDownButton null без потери поля.</summary>
    [Fact]
    public void UnknownDropDownButtonCode_LeavesPropertyNullAndPreservesField()
    {
        const string step = "00_combo_base.fwc";
        var (cleanDoc, cleanField) = SymbolicFieldSteps.ReadTemplateField(
            StepCopies.Path(StepCopies.SymbolicLayoutTexts, step), "InOutput");
        var offset = SymbolicFieldSteps.BodyOffset(cleanDoc, cleanField.Element) + ComboDropDownButtonOffset;
        using var dir = new TestDirectory();
        var (patched, _) = CorruptedCopy.U16(
            dir, StepCopies.RelativePath(StepCopies.SymbolicLayoutTexts, step), "VIEW_COMBOBOX", cleanField.Element.Index, offset, UnknownDropDownButtonCode);

        var (_, field) = SymbolicFieldSteps.ReadTemplateField(patched, "InOutput");

        Assert.Equal(SymbolicFieldMode.InputOutput, field.Mode);
        Assert.Null(field.ShowDropDownButton);
        Assert.NotNull(field.Appearance?.Text?.Margins);
    }

    /// <summary>Прочитать строки вкладки Texts шагового поля по папке, файлу и режиму.</summary>
    /// <returns>Непустые строки таблицы Texts.</returns>
    private static IReadOnlyList<ObjectTextRow> ReadTextRows(string folder, string stepFile, string mode)
    {
        var (doc, field) = SymbolicFieldSteps.ReadTemplateField(StepCopies.Path(folder, stepFile), mode);
        return SymbolicFieldTexts.TextRows(field, SymbolicFieldSteps.StepObjectName, LanguageStrings.Of(doc), new ScreenObjectTooltips(doc));
    }
}
