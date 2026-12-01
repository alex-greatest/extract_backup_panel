using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Text format символического поля (шрифты FONT, ориентация и выравнивание PS_Text): 18 шаговых компиляций
/// <c>data/real/steps-symbolic-text-format/results/</c>, <c>samples/a603/pdata.fwc</c> и повреждённая ссылка PS_Text.
/// </summary>
public sealed class SymbolicFieldTextFormatRunTests
{
    /// <summary>
    /// Все 18 шаговых компиляций (InOutput, Input, Output, TwoState) совпадают с readback XML по шрифту и выравниванию;
    /// TextOrientation компилируется в PS_Text только у Output, а у InOutput, Input и TwoState остаётся Horizontal (0).
    /// </summary>
    [Fact]
    public void Steps_MatchReadbackXmlForFontAlignmentAndOrientation()
    {
        var folder = StepCopies.Folder(StepCopies.SymbolicTextFormat);
        var files = SymbolicFieldSteps.StepFiles(folder, 18);

        Parallel.ForEach(files, file =>
        {
            var label = Path.GetFileNameWithoutExtension(file);
            var (symbolic, attrs) = SymbolicFieldSteps.ReadSymbolicXml(Path.Combine(folder, $"{label}_readback.xml"));
            var fontAttrs = SymbolicFieldSteps.AttributesOf(symbolic.Descendants("Hmi.Globalization.FontItem").First());
            var mode = attrs["Mode"];

            var appearance = SymbolicFieldSteps.ReadTemplateAppearance(file, mode);
            Assert.NotNull(appearance.Text);
            Assert.Single(appearance.Fonts);

            Assert.Equal(ExpectedFontText(fontAttrs), IoFieldTexts.Font(appearance.Fonts[0].Font));
            Assert.Equal(attrs["HorizontalAlignment"], IoFieldTexts.Horizontal(appearance.Text.HorizontalAlignment));
            Assert.Equal(attrs["VerticalAlignment"], IoFieldTexts.Vertical(appearance.Text.VerticalAlignment));
            Assert.Equal(ExpectedOrientation(mode, attrs["TextOrientation"]), appearance.Text.Orientation);
        });
    }

    /// <summary>A603A0097: все 19 символических полей читают шрифты трёх языков и выравнивание PS_Text без предупреждений.</summary>
    [Fact]
    public void A603_ReadsThreeLanguageFontsAndAlignmentsForAllModes()
    {
        var doc = SymbolicFieldSteps.A603.Value;

        Assert.Empty(doc.Warnings);
        Assert.Equal(19, doc.SymbolicFields.Count);
        foreach (var field in doc.SymbolicFields)
        {
            Assert.NotNull(field.Appearance);
            Assert.NotNull(field.Appearance.Text);
            Assert.Equal(0, field.Appearance.Text.Orientation);
            Assert.Equal([0x0409, 0x0419, 0x0415], field.Appearance.Fonts.Select(font => font.Language).ToArray());
        }

        var combo = SymbolicFieldSteps.ByName(doc, "Symbolic I/O field_1", SymbolicFieldMode.InputOutput);
        Assert.Equal("Tahoma, 19px, style=Bold", IoFieldTexts.Font(combo.Appearance!.Fonts[0].Font));
        Assert.Equal("Left", IoFieldTexts.Horizontal(combo.Appearance.Text!.HorizontalAlignment));
        Assert.Equal("Middle", IoFieldTexts.Vertical(combo.Appearance.Text.VerticalAlignment));

        var output = SymbolicFieldSteps.ByName(doc, "Symbolic IO Field_6", SymbolicFieldMode.Output);
        Assert.Equal("Tahoma, 20px", IoFieldTexts.Font(output.Appearance!.Fonts[0].Font));
        Assert.Equal("Left", IoFieldTexts.Horizontal(output.Appearance.Text!.HorizontalAlignment));
        Assert.Equal("Middle", IoFieldTexts.Vertical(output.Appearance.Text.VerticalAlignment));

        var twoState = SymbolicFieldSteps.ByName(doc, "Symbolic IO Field_5", SymbolicFieldMode.TwoState);
        Assert.Equal("Tahoma, 20px", IoFieldTexts.Font(twoState.Appearance!.Fonts[0].Font));
        Assert.Equal("Center", IoFieldTexts.Horizontal(twoState.Appearance.Text!.HorizontalAlignment));
        Assert.Equal("Middle", IoFieldTexts.Vertical(twoState.Appearance.Text.VerticalAlignment));
    }

    /// <summary>Повреждённая ссылка PS_Text у Output обнуляет только Text и сохраняет шрифты FONT, рамку и заливку.</summary>
    [Fact]
    public void DamagedOutputTextLink_LeavesTextNullAndPreservesFonts()
    {
        using var dir = new TestDirectory();
        var clean = SymbolicFieldSteps.A603.Value;
        var target = SymbolicFieldSteps.ByName(clean, "Symbolic IO Field_6", SymbolicFieldMode.Output);
        // Ссылка на PS_Text (u16 Id таблицы, u16 индекс) на +0x38 от конца ссылок VIEW_OUT.
        var (corrupted, _) = CorruptedCopy.U16(dir, SymbolicFieldSteps.A603Sample, "VIEW_OUT", target.Element.Index,
            SymbolicFieldSteps.BodyOffset(clean, target.Element) + 0x3a, ushort.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var field = doc.SymbolicFields.Single(f => f.Element == target.Element);

        Assert.Contains(doc.Warnings, warning => warning.Contains("PS_Text", StringComparison.Ordinal));
        Assert.NotNull(field.Appearance);
        Assert.Null(field.Appearance.Text);
        Assert.Equal(3, field.Appearance.Fonts.Count);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Fill);
    }

    /// <summary>Собрать ожидаемую строку <see cref="IoFieldTexts.Font"/> по атрибутам <c>FontItem</c> XML TIA.</summary>
    /// <returns>Текст шрифта в формате TIA.</returns>
    private static string ExpectedFontText(Dictionary<string, string> font)
    {
        var baseText = $"{font["FontFamily"]}, {font["FontSize"]}px";
        var style = font["FontStyle"];
        return style == "Regular" ? baseText : $"{baseText}, style={style}";
    }

    /// <summary>Ожидаемый угол PS_Text по режиму и <c>TextOrientation</c> XML: поворот компилируется только у Output.</summary>
    /// <returns>Угол в градусах (0, 90 или 270).</returns>
    /// <exception cref="InvalidOperationException">Неожиданное значение <c>TextOrientation</c> в XML шага.</exception>
    private static int ExpectedOrientation(string mode, string xmlOrientation)
    {
        var parsed = xmlOrientation switch
        {
            "Horizontal" => 0,
            "Rotated270Degree" => 270,
            "Rotated90Degree" => 90,
            _ => throw new InvalidOperationException($"Неизвестное значение TextOrientation: {xmlOrientation}")
        };
        return mode == "Output" ? parsed : 0;
    }
}
