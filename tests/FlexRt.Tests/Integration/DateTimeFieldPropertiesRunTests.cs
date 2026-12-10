using System.Collections.Concurrent;
using System.Globalization;
using System.Xml.Linq;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Text format, Flashing, Styles/Designs, Miscellaneous (Tooltip) и Security поля даты и времени: 34 одноязычных
/// шага <c>data/real/steps-datetime-props/results/</c>, 4 трёхъязычных шага <c>data/real/steps-datetime-multilang/results/</c>,
/// образец <c>samples/screens/05_popup.fwc</c> и повреждённые <c>ADAPTCYCLICCHAN</c> и <c>SECURITY_MONITO</c>.
/// </summary>
public sealed class DateTimeFieldPropertiesRunTests
{
    /// <summary>Число ссылок в заголовке элемента для имитации выхода за границы записи.</summary>
    private const uint CorruptReferenceCount = 0x99;

    /// <summary>Культуры и LCID трёхъязычных шагов ScopeProject.</summary>
    private static readonly (string Culture, int Lcid)[] MultilangCultures =
    [
        ("en-US", 0x0409),
        ("de-DE", 0x0407),
        ("ru-RU", 0x0419)
    ];

    /// <summary>Все 34 шага Text format, Flashing, Styles/Designs, Miscellaneous и Security (Output и Input/output).</summary>
    private static readonly string[] PropertySteps =
    [
        "00_out_base", "01_out_align_center_top", "02_out_align_right_bottom", "03_out_font_arial",
        "04_out_orient_270", "05_out_orient_90",
        "10_inout_base", "11_inout_align_center_top", "12_inout_align_right_bottom",
        "13_inout_orient_270", "14_inout_orient_90",
        "20_out_sys_flash_std", "21_out_sys_flash_adv", "22_out_nosys_long_flash_std", "23_out_nosys_long_base",
        "24_inout_sys_flash_std", "25_inout_sys_flash_adv", "26_inout_nosys_flash_std", "27_inout_nosys_base",
        "30_out_style_link", "31_out_design_schema", "32_inout_style_link", "33_inout_design_schema",
        "40_out_layer3", "41_out_tooltip", "42_inout_layer3", "43_inout_tooltip",
        "50_out_enabled_false", "51_out_auth_monitor", "52_inout_enabled_false", "53_inout_auth_monitor",
        "54_inout_auth_operate", "55_inout_auth_useradmin", "56_inout_nosys_auth_disabled"
    ];

    /// <summary>Все 4 трёхъязычных шага (Output и Input/output, с System time, Long format и тегом).</summary>
    private static readonly string[] MultilangSteps =
    [
        "00_out_multilang_sys", "01_out_multilang_long", "02_inout_multilang_sys", "03_inout_multilang_tag"
    ];

    /// <summary>
    /// Все 34 одноязычных шага (Output и Input/output) совпадают с обратным XML TIA по шрифту (Arial → Tahoma),
    /// выравниванию, ориентации (в Input/output в FWC всегда 0), Flashing (Standard через ADAPTCYCLICCHAN, Advanced = Disabled),
    /// Tooltip (INFO_HANDLER), AllowOperatorControl и Authorization (только в Input/output) без предупреждений.
    /// </summary>
    [Fact]
    public void Steps_MatchReadbackXmlForAllFivePropertySections()
    {
        var folder = StepCopies.Folder(StepCopies.DateTimeProperties);
        var failures = new ConcurrentQueue<string>();
        Parallel.ForEach(PropertySteps, step =>
        {
            try
            {
                VerifySingleLanguageStep(folder, step);
            }
            catch (Exception error)
            {
                failures.Enqueue($"{step}: {error.Message}");
            }
        });
        Assert.Empty(failures);
    }

    /// <summary>
    /// Все 4 трёхъязычных шага (en-US, de-DE, ru-RU) в Output и Input/output читают шрифты всех языков Runtime
    /// (Arial → Tahoma) и многоязычные подсказки Tooltip (включая кириллицу, перевод строки и строку вкладки Texts).
    /// </summary>
    [Fact]
    public void MultilangSteps_ReadFontsAndTooltipsAcrossThreeLanguages()
    {
        var folder = StepCopies.Folder(StepCopies.DateTimeMultilang);
        foreach (var step in MultilangSteps)
        {
            var doc = FwxReader.Read(Path.Combine(folder, $"{step}.fwc"));
            Assert.Empty(doc.Warnings);
            var xml = ReadDateTimeXml(folder, step);
            var name = xml.Element("AttributeList")!.Element("ObjectName")!.Value;
            var field = DateTimeFieldRunTests.Field(doc, "Experiment", name);
            var tooltips = new ScreenObjectTooltips(doc);

            Assert.NotNull(field.Appearance);
            Assert.Equal(3, field.Appearance.Fonts.Count);
            foreach (var (culture, lcid) in MultilangCultures)
            {
                AssertFont(xml, culture, field.Appearance.Fonts.Single(font => font.Language == lcid).Font);
                Assert.Equal(ExpectedTooltip(xml, culture), tooltips.Text(field.Element, lcid));
            }
            var row = tooltips.TooltipRow(field.Element, name);
            Assert.NotNull(row);
            Assert.Equal($"{name}\\Tooltip", row.Reference);
            Assert.Equal(
                tooltips.Texts(field.Element).Select(entry => ExpectedTooltip(xml, CultureFor(entry.Language))).ToArray(),
                row.Values);
        }
    }

    /// <summary>
    /// В образце <c>samples/screens/05_popup.fwc</c> оба поля системного времени Permanent area читают Text format,
    /// выключенный Flashing, пустой Tooltip и Security по умолчанию без предупреждений.
    /// </summary>
    [Fact]
    public void PopupSample_OverviewDateTimeFieldsReadFlashingSecurityAndTextFormat()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/screens/05_popup.fwc"));
        Assert.Empty(doc.Warnings);
        var tooltips = new ScreenObjectTooltips(doc);

        foreach (var name in new[] { "HmiScreenItemData", "HmiScreenItemData_1" })
        {
            var field = DateTimeFieldRunTests.Field(doc, "Overview", name);
            Assert.Equal(DateTimeFieldMode.Output, field.Mode);
            Assert.False(field.Flashing);
            Assert.True(field.AllowOperatorControl);
            Assert.True(field.AuthorizationRead);
            Assert.Null(field.Authorization);
            Assert.Equal("", tooltips.Text(field.Element, null));
            Assert.Null(tooltips.TooltipRow(field.Element, name));
            Assert.NotNull(field.Appearance?.Text);
            Assert.Equal(0, field.Appearance.Text.Orientation);
            Assert.NotEmpty(field.Appearance.Fonts);
        }
    }

    /// <summary>
    /// Повреждённый адаптер <c>ADAPTCYCLICCHAN</c> в Output и Input/output даёт предупреждение и оставляет
    /// <see cref="DateTimeFieldGeneral.Flashing"/> равным <c>null</c>, сохраняя System time, Security и Appearance.
    /// </summary>
    [Theory]
    [InlineData("20_out_sys_flash_std.fwc", DateTimeFieldMode.Output)]
    [InlineData("24_inout_sys_flash_std.fwc", DateTimeFieldMode.InputOutput)]
    public void DamagedFlashingAdapter_WarnsAndLeavesFlashingNull(string stepFile, DateTimeFieldMode mode)
    {
        var (doc, field) = ReadDamaged(stepFile, "ADAPTCYCLICCHAN");

        Assert.Contains(doc.Warnings, warning => warning.Contains("ADAPTCYCLICCHAN", StringComparison.Ordinal));
        Assert.Equal(mode, field.Mode);
        Assert.Null(field.Flashing);
        Assert.True(field.SystemTime);
        Assert.True(field.AllowOperatorControl);
        Assert.True(field.AuthorizationRead);
        Assert.NotNull(field.Appearance);
    }

    /// <summary>
    /// Повреждённая запись <c>SECURITY_MONITO</c> даёт предупреждение и помечает Authorization непрочитанным,
    /// сохраняя остальные свойства Date/time field.
    /// </summary>
    [Fact]
    public void DamagedSecurityMonitor_WarnsAndLeavesAuthorizationUnread()
    {
        var (doc, field) = ReadDamaged("53_inout_auth_monitor.fwc", "SECURITY_MONITO");

        Assert.Contains(doc.Warnings, warning => warning.Contains("SECURITY_MONITO", StringComparison.Ordinal));
        Assert.Equal(DateTimeFieldMode.InputOutput, field.Mode);
        Assert.False(field.AuthorizationRead);
        Assert.Null(field.Authorization);
        Assert.True(field.AllowOperatorControl);
        Assert.False(field.Flashing);
        Assert.True(field.SystemTime);
        Assert.NotNull(field.Appearance);
    }

    /// <summary>Сверить один одноязычный шаг Date/time field против обратного XML TIA.</summary>
    private static void VerifySingleLanguageStep(string folder, string step)
    {
        var doc = FwxReader.Read(Path.Combine(folder, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);
        var xml = ReadDateTimeXml(folder, step);
        var attrs = xml.Element("AttributeList")!;
        var name = attrs.Element("ObjectName")!.Value;
        var mode = attrs.Element("Mode")!.Value;
        var field = DateTimeFieldRunTests.Field(doc, "Screen_2", name);
        var tooltips = new ScreenObjectTooltips(doc);

        Assert.NotNull(field.Appearance?.Text);
        AssertFont(xml, "en-US", field.Appearance.Fonts.Single(font => font.Language == 0x0409).Font);
        Assert.Equal(attrs.Element("HorizontalAlignment")!.Value, IoFieldTexts.Horizontal(field.Appearance.Text.HorizontalAlignment));
        Assert.Equal(attrs.Element("VerticalAlignment")!.Value, IoFieldTexts.Vertical(field.Appearance.Text.VerticalAlignment));
        Assert.Equal(ExpectedOrientation(attrs.Element("TextOrientation")!.Value, mode), field.Appearance.Text.Orientation);
        Assert.Equal(attrs.Element("Flashing")!.Value == "Standard", field.Flashing);
        Assert.Equal(bool.Parse(attrs.Element("Enabled")!.Value), field.AllowOperatorControl);
        Assert.True(field.AuthorizationRead);
        Assert.Equal(ExpectedAuthorization(xml, mode), IoFieldTexts.Authorization(field.Authorization));

        var expectedTooltip = ExpectedTooltip(xml, "en-US");
        Assert.Equal(expectedTooltip, tooltips.Text(field.Element, null));
        var row = tooltips.TooltipRow(field.Element, name);
        Assert.Equal(expectedTooltip.Length > 0, row is not null);
    }

    /// <summary>Испортить число ссылок первой записи <paramref name="table"/> в шаге и прочитать <c>DateTimeTest_1</c>.</summary>
    /// <returns>Документ с предупреждениями и прочитанное поле.</returns>
    private static (FwxDocument Doc, DateTimeFieldGeneral Field) ReadDamaged(string stepFile, string table)
    {
        using var dir = new TestDirectory();
        var relative = StepCopies.RelativePath(StepCopies.DateTimeProperties, stepFile);
        var (corrupted, _) = CorruptedCopy.U32(dir, relative, table, 0, 4, CorruptReferenceCount);
        var doc = FwxReader.Read(corrupted);
        return (doc, DateTimeFieldRunTests.Field(doc, "Screen_2", "DateTimeTest_1"));
    }

    /// <summary>Проверить шрифт языка против <c>FontItem</c> обратного XML (Arial компилируется TP700 в Tahoma).</summary>
    private static void AssertFont(XElement xml, string culture, PanelFont actual)
    {
        var fontAttrs = xml.Descendants("Hmi.Globalization.FontItem")
            .Select(item => item.Element("AttributeList")!)
            .Single(item => item.Element("Culture")!.Value == culture);
        var family = fontAttrs.Element("FontFamily")!.Value;
        var expectedName = family == "Arial" ? "Tahoma" : family;
        var style = fontAttrs.Element("FontStyle")?.Value ?? "";

        Assert.Equal(expectedName, actual.Name);
        Assert.Equal(double.Parse(fontAttrs.Element("FontSize")!.Value, CultureInfo.InvariantCulture), actual.Size);
        Assert.Equal(style.Contains("Bold", StringComparison.Ordinal), actual.Bold);
        Assert.Equal(style.Contains("Italic", StringComparison.Ordinal), actual.Italic);
        Assert.Equal(style.Contains("Underline", StringComparison.Ordinal), actual.Underline);
        Assert.Equal(style.Contains("Strikeout", StringComparison.Ordinal), actual.Strikeout);
    }

    /// <summary>Прочитать элемент <c>Hmi.Screen.DateTimeField</c> из обратного XML шага.</summary>
    /// <returns>Элемент поля даты и времени.</returns>
    private static XElement ReadDateTimeXml(string folder, string step) =>
        XDocument.Load(Path.Combine(folder, $"{step}_readback.xml"))
            .Descendants("Hmi.Screen.DateTimeField")
            .Single();

    /// <summary>Ожидаемый угол ориентации в FWC: в Input/output TIA всегда компилирует 0.</summary>
    /// <returns>Угол 0, 90 или 270.</returns>
    private static int ExpectedOrientation(string xmlOrientation, string mode) =>
        mode != "Output"
            ? 0
            : xmlOrientation switch
            {
                "Rotated270Degree" => 270,
                "Rotated90Degree" => 90,
                _ => 0
            };

    /// <summary>Ожидаемое право Authorization: в Output TIA не записывает SECURITY_MONITO.</summary>
    /// <returns>Имя права или пустая строка.</returns>
    private static string ExpectedAuthorization(XElement xml, string mode) =>
        mode == "InOutput"
            ? xml.Element("LinkList")?.Element("Authorization")?.Element("Name")?.Value ?? ""
            : "";

    /// <summary>Ожидаемый текст Tooltip для культуры <paramref name="culture"/> из <c>HelpText</c>.</summary>
    /// <returns>Текст подсказки с переносом строк CRLF (как в STRINGSTORE) или пустая строка.</returns>
    private static string ExpectedTooltip(XElement xml, string culture) =>
        (xml.Descendants("MultilingualText")
            .FirstOrDefault(element => element.Attribute("CompositionName")?.Value == "HelpText")?
            .Descendants("MultilingualTextItem")
            .Select(item => item.Element("AttributeList")!)
            .FirstOrDefault(item => item.Element("Culture")?.Value == culture)?
            .Element("Text")?.Value ?? "")
        .Replace("\n", "\r\n", StringComparison.Ordinal);

    /// <summary>Имя культуры по LCID трёхъязычных шагов.</summary>
    /// <returns>Строка культуры (<c>en-US</c>, <c>de-DE</c>, <c>ru-RU</c>).</returns>
    private static string CultureFor(int lcid) =>
        MultilangCultures.Single(entry => entry.Lcid == lcid).Culture;
}
