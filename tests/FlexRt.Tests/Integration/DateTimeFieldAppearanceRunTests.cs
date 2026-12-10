using System.Collections.Concurrent;
using System.Xml.Linq;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Appearance поля даты и времени (<see cref="DateTimeFieldGeneral.Appearance"/>): 30 шаговых компиляций
/// <c>data/real/steps-datetime-appearance/results/</c>, образец <c>samples/screens/05_popup.fwc</c> и повреждённые стили.
/// </summary>
public sealed class DateTimeFieldAppearanceRunTests
{
    /// <summary>Шаговые компиляции Date/time field Appearance (Output 00–17 и Input/output 20–31).</summary>
    private static readonly string[] AppearanceSteps =
    [
        "00_out_base", "01_out_fore_color", "02_out_back_color", "03_out_fill_transparent",
        "04_out_corner_0", "05_out_corner_10", "06_out_border_width_0", "07_out_border_width_1",
        "08_out_border_width_8", "09_out_edge_solid", "10_out_edge_dash", "11_out_edge_dot",
        "12_out_edge_dashdot", "13_out_edge_dashdotdot", "14_out_border_color", "15_out_border_back_color",
        "16_out_edge_solid_border_back", "17_out_transparent_back_color",
        "20_inout_base", "21_inout_fore_color", "22_inout_back_color", "23_inout_fill_transparent",
        "24_inout_corner_10", "25_inout_border_width_0", "26_inout_border_width_8", "27_inout_edge_solid",
        "28_inout_edge_dash", "29_inout_edge_dot", "30_inout_border_color", "31_inout_border_back_color"
    ];

    /// <summary>
    /// Все 30 шаговых компиляций (Output и Input/output) совпадают с обратным XML TIA: цвета, прозрачность в Output
    /// (в Input/output в FWC всегда Solid), CornerRadius, BorderWidth и EdgeStyle (пунктирные варианты дают Solid line).
    /// </summary>
    [Fact]
    public void Steps_MatchReadbackXmlForOutputAndInputOutput()
    {
        var folder = StepCopies.Folder(StepCopies.DateTimeAppearance);
        var failures = new ConcurrentQueue<string>();
        Parallel.ForEach(AppearanceSteps, step =>
        {
            try
            {
                VerifyStep(folder, step);
            }
            catch (Exception error)
            {
                failures.Enqueue($"{step}: {error.Message}");
            }
        });
        Assert.Empty(failures);
    }

    /// <summary>
    /// В образце <c>samples/screens/05_popup.fwc</c> оба поля системного времени Permanent area читают прозрачную
    /// заливку, цвета, рамку нулевой ширины с радиусом 3 и шрифты без предупреждений.
    /// </summary>
    [Fact]
    public void PopupSample_OverviewDateTimeFieldsReadTransparentFillAndBorder()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/screens/05_popup.fwc"));
        Assert.Empty(doc.Warnings);

        foreach (var name in new[] { "HmiScreenItemData", "HmiScreenItemData_1" })
        {
            var appearance = DateTimeFieldRunTests.Field(doc, "Overview", name).Appearance;
            Assert.NotNull(appearance);
            Assert.NotNull(appearance.Border);
            Assert.NotNull(appearance.Text);
            Assert.NotNull(appearance.Fill);
            Assert.NotEmpty(appearance.Fonts);

            Assert.Equal(0x000000, appearance.Text.ColorRgb);
            Assert.Equal(0xffffff, appearance.Fill.ColorRgb);
            Assert.True(appearance.Fill.Transparent);
            Assert.Equal(0, appearance.Border.Width);
            Assert.Equal(2, appearance.Border.EdgeStyle);
            Assert.Equal(3, appearance.Border.CornerRadius);
            Assert.Equal(0x9c9aa5, appearance.Border.ColorRgb);
            Assert.Equal(0xe2e1e1, appearance.Border.BackColorRgb);
        }
    }

    /// <summary>Повреждённый байт прозрачности PS_Fill_Color обнуляет только Fill, сохраняя Border, Text, Fonts и General.</summary>
    [Fact]
    public void DamagedFillTransparencyByte_PreservesBorderTextFontsAndGeneral()
    {
        using var dir = new TestDirectory();
        var (corrupted, _) = CorruptedCopy.U32(dir, "samples/screens/05_popup.fwc", "PS_Fill_Color", 1, 0x14, 0x7fffffff);

        var doc = FwxReader.Read(corrupted);
        var field = DateTimeFieldRunTests.Field(doc, "Overview", "HmiScreenItemData");

        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("PS_Fill_Color", warning, StringComparison.Ordinal);
        Assert.Equal(DateTimeFieldMode.Output, field.Mode);
        Assert.True(field.SystemTime);
        Assert.True(field.ShowTime);
        Assert.NotNull(field.Appearance);
        Assert.Null(field.Appearance.Fill);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Text);
        Assert.NotEmpty(field.Appearance.Fonts);
    }

    /// <summary>Повреждённый размер блока оформления (+0x48 в VIEW_OUT[0] образца 05_popup) оставляет Appearance null и сохраняет General.</summary>
    [Fact]
    public void DamagedStyleBlockSize_LeavesAppearanceNullAndPreservesGeneral()
    {
        using var dir = new TestDirectory();
        var (corrupted, _) = CorruptedCopy.U32(dir, "samples/screens/05_popup.fwc", "VIEW_OUT", 0, 0x48, 0x10000);

        var doc = FwxReader.Read(corrupted);
        var field = DateTimeFieldRunTests.Field(doc, "Overview", "HmiScreenItemData");

        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("VIEW_OUT", warning, StringComparison.Ordinal);
        Assert.Contains("блок оформления", warning, StringComparison.Ordinal);
        Assert.Null(field.Appearance);
        Assert.Equal(DateTimeFieldMode.Output, field.Mode);
        Assert.True(field.SystemTime);
        Assert.True(field.ShowTime);
    }

    /// <summary>Повреждённая метка стилей (+0x7c в VIEW_OUT[0] образца 05_popup) оставляет Fonts пустым, сохраняя Border, Text и Fill.</summary>
    [Fact]
    public void DamagedStyleMark_LeavesFontsEmptyAndPreservesStyles()
    {
        using var dir = new TestDirectory();
        var (corrupted, _) = CorruptedCopy.U32(dir, "samples/screens/05_popup.fwc", "VIEW_OUT", 0, 0x7c, 0x12345678);

        var doc = FwxReader.Read(corrupted);
        var field = DateTimeFieldRunTests.Field(doc, "Overview", "HmiScreenItemData");

        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("VIEW_OUT", warning, StringComparison.Ordinal);
        Assert.Contains("метка стилей", warning, StringComparison.Ordinal);
        Assert.NotNull(field.Appearance);
        Assert.Empty(field.Appearance.Fonts);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Text);
        Assert.NotNull(field.Appearance.Fill);
    }

    /// <summary>Размер блока оформления меньше 12 байт (+0x40 в VIEW_IN[2] шага 20) обнуляет Appearance и сохраняет General.</summary>
    [Fact]
    public void DamagedInOutputShortStyleBlock_LeavesAppearanceNullAndPreservesGeneral()
    {
        using var dir = new TestDirectory();
        var relative = StepCopies.RelativePath(StepCopies.DateTimeAppearance, "20_inout_base.fwc");
        var (corrupted, _) = CorruptedCopy.U32(dir, relative, "VIEW_IN", 2, 0x40, 4);

        var doc = FwxReader.Read(corrupted);
        var field = DateTimeFieldRunTests.Field(doc, "Screen_2", "DateTimeTest_1");

        var warning = Assert.Single(doc.Warnings);
        Assert.Contains("VIEW_IN", warning, StringComparison.Ordinal);
        Assert.Contains("короче минимального размера", warning, StringComparison.Ordinal);
        Assert.Null(field.Appearance);
        Assert.Equal(DateTimeFieldMode.InputOutput, field.Mode);
        Assert.True(field.SystemTime);
    }

    /// <summary>
    /// Граничный случай Output без System time и Long format с Transparent (шаг 40) побайтно совпадает с I/O field
    /// Output (шаг 41) и остаётся в <see cref="FlexRt.Model.Panel.FwxDocument.IoFields"/> без предупреждений.
    /// </summary>
    [Theory]
    [InlineData("40_dt_out_nosys_transparent")]
    [InlineData("41_io_out_dt_transparent")]
    public void IndistinguishableTransparentOutput_RemainsIoField(string step)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.DateTimeAppearance, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);

        var element = DateTimeFieldRunTests.ScreenObject(doc, "Screen_2", "DateTimeTest_1").Element;
        Assert.DoesNotContain(doc.DateTimeFields, field => field.Element == element);
        var io = Assert.Single(doc.IoFields, field => field.Element == element);
        Assert.Equal(IoFieldMode.Output, io.Mode);
        Assert.Equal(6, io.DisplayFormat);
    }

    /// <summary>Сверить один шаг Date/time field Appearance против обратного XML TIA.</summary>
    private static void VerifyStep(string folder, string step)
    {
        var doc = FwxReader.Read(Path.Combine(folder, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);

        var attrs = XDocument.Load(Path.Combine(folder, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.DateTimeField").Single()
            .Element("AttributeList")!;
        var field = DateTimeFieldRunTests.Field(doc, "Screen_2", attrs.Element("ObjectName")!.Value);
        var appearance = field.Appearance;
        Assert.NotNull(appearance);
        Assert.NotNull(appearance.Border);
        Assert.NotNull(appearance.Text);
        Assert.NotNull(appearance.Fill);
        Assert.NotEmpty(appearance.Fonts);

        var expectedFill = attrs.Element("Mode")!.Value == "InOutput" ? "Solid" : attrs.Element("BackFillStyle")!.Value;
        var xmlEdge = attrs.Element("EdgeStyle")!.Value;
        var expectedEdge = xmlEdge switch
        {
            "Double" => "Double line",
            "Solid" or "Dash" or "Dot" or "DashDot" or "DashDotDot" => "Solid line",
            _ => xmlEdge
        };

        Assert.Equal(attrs.Element("ForeColor")!.Value, RgbText.Cell(appearance.Text.ColorRgb).Display);
        Assert.Equal(attrs.Element("BackColor")!.Value, RgbText.Cell(appearance.Fill.ColorRgb).Display);
        Assert.Equal(expectedFill, SymbolicFieldTexts.FillPattern(appearance.Fill));
        Assert.Equal((int)attrs.Element("CornerRadius")!, appearance.Border.CornerRadius);
        Assert.Equal((int)attrs.Element("BorderWidth")!, appearance.Border.Width);
        Assert.Equal(expectedEdge, IoFieldTexts.EdgeStyle(appearance.Border.EdgeStyle));
        Assert.Equal(attrs.Element("BorderColor")!.Value, RgbText.Cell(appearance.Border.ColorRgb).Display);
        Assert.Equal(attrs.Element("BorderBackColor")!.Value, RgbText.Cell(appearance.Border.BackColorRgb).Display);
    }
}
