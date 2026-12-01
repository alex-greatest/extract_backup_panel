using System.Xml.Linq;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Flashing, Limits, Miscellaneous (Tooltip) и Security символического поля: 30 шаговых компиляций
/// <c>data/real/steps-symbolic-props/results/</c>, <c>samples/a603/pdata.fwc</c> и повреждённые записи
/// ADAPTPROPERTY, ADAPTCYCLICCHAN и SECURITY_MONITO.
/// </summary>
public sealed class SymbolicFieldPropertiesRunTests
{
    /// <summary>Число ссылок в заголовке элемента для имитации выхода за границы записи.</summary>
    private const uint CorruptReferenceCount = 0x99;

    /// <summary>
    /// Все 30 шаговых компиляций (InOutput, Input, Output, TwoState) совпадают с readback XML по Flashing,
    /// Flash on limit violation, цветам Limits (включая ADAPTPROPERTY и прямой ADAPTVALUECHANG), Tooltip и Security.
    /// </summary>
    [Fact]
    public void Steps_MatchReadbackXmlForFlashingLimitsTooltipAndSecurity()
    {
        var folder = StepCopies.Folder(StepCopies.SymbolicProperties);
        var files = SymbolicFieldSteps.StepFiles(folder, 30);

        Parallel.ForEach(files, file =>
        {
            var label = Path.GetFileNameWithoutExtension(file);
            var (symbolic, attrs) = SymbolicFieldSteps.ReadSymbolicXml(Path.Combine(folder, $"{label}_readback.xml"));
            var mode = attrs["Mode"];
            var (doc, field) = SymbolicFieldSteps.ReadTemplateField(file, mode);

            Assert.Equal(attrs["Flashing"] == "Standard", field.Flashing);
            Assert.Equal(bool.Parse(attrs["Enabled"]), field.AllowOperatorControl);
            Assert.True(field.AuthorizationRead);
            Assert.Equal(ExpectedAuthorization(symbolic, mode), IoFieldTexts.Authorization(field.Authorization));
            Assert.Equal(ExpectedTooltip(symbolic), new ScreenObjectTooltips(doc).Text(field.Element, null));
            AssertLimits(symbolic, attrs, field);
        });
    }

    /// <summary>
    /// A603A0097: 19 символических полей читаются без предупреждений; 13 анимаций Appearance (ADAPTDYNATTRIBU → SYMB → VAR)
    /// не принимаются за Limits или Flash on limit violation.
    /// </summary>
    [Fact]
    public void A603_IgnoresAppearanceAnimationsAndReadsSecurityDefaults()
    {
        var doc = SymbolicFieldSteps.A603.Value;

        Assert.Empty(doc.Warnings);
        Assert.Equal(19, doc.SymbolicFields.Count);
        foreach (var field in doc.SymbolicFields)
        {
            Assert.False(field.Flashing);
            Assert.Equal(LimitFlashing.NotInFile, field.FlashOnLimit);
            Assert.Null(field.Limits);
            Assert.True(field.AllowOperatorControl);
            Assert.True(field.AuthorizationRead);
            Assert.Null(field.Authorization);
        }
    }

    /// <summary>Повреждённый адаптер ADAPTPROPERTY даёт предупреждение и оставляет цвета Limits непрочитанными без потери поля.</summary>
    [Fact]
    public void DamagedPropertyAdapter_WarnsAndLeavesLimitsUnread()
    {
        var (doc, field) = ReadDamagedAdapter("09_combo_limits_off.fwc", "ADAPTPROPERTY");

        Assert.Contains(doc.Warnings, warning =>
            warning.Contains("ADAPTPROPERTY", StringComparison.Ordinal)
            && warning.Contains("цвета Limits не прочитаны", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.InputOutput, field.Mode);
        Assert.Equal("DInt", field.Tag);
        Assert.Equal(new LimitColors(null, null), field.Limits);
        Assert.Equal(LimitFlashing.Off, field.FlashOnLimit);
        Assert.True(field.AllowOperatorControl);
        Assert.True(field.AuthorizationRead);
    }

    /// <summary>Повреждённый адаптер ADAPTCYCLICCHAN даёт предупреждение и оставляет Flashing null без потери остальных свойств.</summary>
    [Fact]
    public void DamagedFlashingAdapter_WarnsAndLeavesFlashingNull()
    {
        var (doc, field) = ReadDamagedAdapter("01_combo_flash_std.fwc", "ADAPTCYCLICCHAN");

        Assert.Contains(doc.Warnings, warning => warning.Contains("ADAPTCYCLICCHAN", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.InputOutput, field.Mode);
        Assert.Null(field.Flashing);
        Assert.True(field.AllowOperatorControl);
        Assert.True(field.AuthorizationRead);
    }

    /// <summary>Повреждённая запись SECURITY_MONITO даёт предупреждение и помечает Authorization непрочитанным без потери поля.</summary>
    [Fact]
    public void DamagedSecurityMonitor_WarnsAndLeavesAuthorizationUnread()
    {
        var (doc, field) = ReadDamagedAdapter("04_combo_auth_monitor.fwc", "SECURITY_MONITO");

        Assert.Contains(doc.Warnings, warning => warning.Contains("SECURITY_MONITO", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.InputOutput, field.Mode);
        Assert.False(field.AuthorizationRead);
        Assert.Null(field.Authorization);
        Assert.True(field.AllowOperatorControl);
        Assert.False(field.Flashing);
    }

    /// <summary>Испортить число ссылок первой записи <paramref name="table"/> в шаговой копии и прочитать объект шаблона.</summary>
    /// <returns>Документ с предупреждениями и прочитанное поле.</returns>
    private static (FwxDocument Doc, SymbolicFieldGeneral Field) ReadDamagedAdapter(string stepFile, string table)
    {
        StepCopies.Path(StepCopies.SymbolicProperties, stepFile);
        using var dir = new TestDirectory();
        var (corrupted, _) = CorruptedCopy.U32(dir, $"{StepCopies.SymbolicProperties}/{stepFile}",
            table, 0, 4, CorruptReferenceCount);
        return SymbolicFieldSteps.ReadTemplateField(corrupted, "InOutput", allowWarnings: true);
    }

    /// <summary>Сверить Limits и Flash on limit violation: цвета и флажок есть только у тега DInt с заданным Range.</summary>
    private static void AssertLimits(XElement symbolic, Dictionary<string, string> attrs, SymbolicFieldGeneral field)
    {
        var tagName = symbolic.Descendants("Tag").Elements("Name").FirstOrDefault()?.Value;
        if (tagName != "DInt")
        {
            Assert.Equal(LimitFlashing.NotInFile, field.FlashOnLimit);
            Assert.Null(field.Limits);
            return;
        }
        var expectedFlash = attrs["FlashingOnLimitViolation"] == "true" ? LimitFlashing.On : LimitFlashing.Off;
        Assert.Equal(expectedFlash, field.FlashOnLimit);
        Assert.NotNull(field.Limits);
        Assert.Equal(attrs["AboveUpperLimitColor"], IoFieldTexts.LimitColor(field.Limits.AboveUpperRgb).Display);
        Assert.Equal(attrs["BelowLowerLimitColor"], IoFieldTexts.LimitColor(field.Limits.BelowLowerRgb).Display);
    }

    /// <summary>Ожидаемое право Authorization: TIA компилирует SECURITY_MONITO только для InOutput и Input.</summary>
    /// <returns>Имя права или пустая строка.</returns>
    private static string ExpectedAuthorization(XElement symbolic, string mode) =>
        mode is "InOutput" or "Input"
            ? symbolic.Element("LinkList")?.Element("Authorization")?.Element("Name")?.Value ?? ""
            : "";

    /// <summary>Ожидаемый текст Tooltip из <c>HelpText</c> XML TIA.</summary>
    /// <returns>Строка подсказки или пустая строка.</returns>
    private static string ExpectedTooltip(XElement symbolic) =>
        symbolic.Descendants("MultilingualText")
            .FirstOrDefault(element => element.Attribute("CompositionName")?.Value == "HelpText")?
            .Descendants("Text")
            .FirstOrDefault()?.Value ?? "";
}
