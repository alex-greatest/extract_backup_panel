using System.Xml.Linq;
using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using FlexRt.Parsing.Panel.Screens;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// Appearance символического поля (<see cref="SymbolicFieldGeneral.Appearance"/>): <c>samples/a603/pdata.fwc</c>,
/// 32 шаговые компиляции <c>data/real/steps-symbolic-appearance/results/</c> и повреждённые записи стилей.
/// </summary>
public sealed class SymbolicFieldAppearanceRunTests
{
    /// <summary>Образец A603A0097 с тремя подтверждёнными режимами символических полей.</summary>
    private const string A603Sample = "samples/a603/pdata.fwc";

    /// <summary>Однократно прочитанный неизменяемый документ образца A603A0097 для всех тестов класса.</summary>
    private static readonly Lazy<FwxDocument> A603 = new(() => FwxReader.Read(RepositoryPaths.InRepo(A603Sample)));

    /// <summary>Имя объекта шаблона в шаговых компиляциях Appearance.</summary>
    private const string StepObjectName = "Template_Symbolic I/O field_1";

    /// <summary>A603A0097: все 19 символических полей (Output, InputOutput, TwoState) читают полное оформление без предупреждений.</summary>
    [Fact]
    public void A603_ReadsFullAppearanceForAllModesWithoutWarnings()
    {
        var doc = A603.Value;

        Assert.Empty(doc.Warnings);
        Assert.Equal(19, doc.SymbolicFields.Count);
        foreach (var field in doc.SymbolicFields)
        {
            Assert.NotNull(field.Appearance);
            Assert.NotNull(field.Appearance.Border);
            Assert.NotNull(field.Appearance.Text);
            Assert.NotNull(field.Appearance.Fill);
            Assert.Equal(3, field.Appearance.Fonts.Count);
        }

        var combo = ByName(doc, "Symbolic I/O field_1", SymbolicFieldMode.InputOutput);
        Assert.Equal(2, combo.Appearance!.Border!.EdgeStyle);
        Assert.Equal(4, combo.Appearance.Border.Width);
        Assert.Equal(0xffffff, combo.Appearance.Fill!.ColorRgb);
        Assert.False(combo.Appearance.Fill.Transparent);

        var output = ByName(doc, "Symbolic IO Field_6", SymbolicFieldMode.Output);
        Assert.Equal(1, output.Appearance!.Border!.EdgeStyle);
        Assert.Equal(2, output.Appearance.Border.Width);
        Assert.Equal(0x000000, output.Appearance.Text!.ColorRgb);

        var twoState = ByName(doc, "Symbolic IO Field_5", SymbolicFieldMode.TwoState);
        Assert.Equal(1, twoState.Appearance!.Border!.EdgeStyle);
        Assert.Equal(2, twoState.Appearance.Border.Width);
        Assert.Equal(0xffffff, twoState.Appearance.Fill!.ColorRgb);
    }

    /// <summary>Все 32 шаговые компиляции (InOutput, Input, Output, TwoState) точно совпадают с readback XML TIA.</summary>
    [Fact]
    public void Steps_MatchReadbackXmlForComboOutputAndTwoState()
    {
        var folder = StepCopies.Folder(StepCopies.SymbolicAppearance);
        var files = Directory.GetFiles(folder, "*.fwc").OrderBy(path => path, StringComparer.Ordinal).ToArray();
        Assert.Equal(32, files.Length);

        Parallel.ForEach(files, file =>
        {
            var label = Path.GetFileNameWithoutExtension(file);
            var attrs = ReadXmlAttributes(Path.Combine(folder, $"{label}_readback.xml"));
            var mode = attrs["Mode"];
            var tableName = mode switch
            {
                "Output" => "VIEW_OUT",
                "TwoState" => "VIEW_STATEBUTTO",
                _ => "VIEW_COMBOBOX"
            };

            var doc = FwxReader.Read(file);
            var element = FindNamedElement(doc, tableName, StepObjectName);
            doc.ScreenObjects.Add(new ScreenObject(0, element, tableName, StepObjectName, new ScreenRect(0, 0, 170, 32)));
            doc.SymbolicFields.Clear();
            SymbolicFieldGeneralParser.Parse(doc);

            Assert.Empty(doc.Warnings);
            var appearance = doc.SymbolicFields.Single(field => field.Element == element).Appearance;
            Assert.NotNull(appearance);
            Assert.NotNull(appearance.Border);
            Assert.NotNull(appearance.Text);
            Assert.NotNull(appearance.Fill);
            Assert.NotEmpty(appearance.Fonts);

            var expectedFill = mode is "InOutput" or "Input" ? "Solid" : attrs["BackFillStyle"];
            Assert.Equal(attrs["BackColor"], RgbText.Cell(appearance.Fill.ColorRgb).Display);
            Assert.Equal(expectedFill, SymbolicFieldTexts.FillPattern(appearance.Fill));
            Assert.Equal(attrs["ForeColor"], RgbText.Cell(appearance.Text.ColorRgb).Display);
            Assert.Equal(int.Parse(attrs["BorderWidth"]), appearance.Border.Width);
            Assert.Equal(ExpectedEdgeStyle(attrs["EdgeStyle"]), SymbolicFieldTexts.EdgeStyle(appearance.Border.EdgeStyle));
            Assert.Equal(attrs["BorderColor"], RgbText.Cell(appearance.Border.ColorRgb).Display);
            Assert.Equal(attrs["BorderBackColor"], RgbText.Cell(appearance.Border.BackColorRgb).Display);
        });
    }

    /// <summary>Повреждённый TLV в PS_Combo даёт предупреждение, обнуляет только рамку и сохраняет заливку, текст и соседние поля.</summary>
    [Fact]
    public void DamagedComboBorderTlv_PreservesFillTextAndOtherFields()
    {
        using var dir = new TestDirectory();
        var step = StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc");
        // Размер первого TLV-подблока PS_Combo на +0x12 выходит за границы записи.
        var (corrupted, _) = CorruptedCopy.U16(dir, Path.GetRelativePath(RepositoryPaths.Root, step), "PS_Combo", 0, 0x12, ushort.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var damaged = ByName(doc, "Symbolic_IO_Field_Screen", SymbolicFieldMode.InputOutput);

        Assert.Contains(doc.Warnings, warning => warning.Contains("PS_Combo", StringComparison.Ordinal));
        Assert.NotNull(damaged.Appearance);
        Assert.Null(damaged.Appearance.Border);
        Assert.NotNull(damaged.Appearance.Fill);
        Assert.NotNull(damaged.Appearance.Text);
        Assert.NotEmpty(damaged.Appearance.Fonts);
        Assert.Equal(14, doc.SymbolicFields.Count(field => field.Appearance?.Border is not null));
    }

    /// <summary>Повреждённая ссылка PS_Fill_Color у Output обнуляет только заливку и сохраняет рамку, текст и General.</summary>
    [Fact]
    public void DamagedOutputFillLink_PreservesBorderTextAndGeneral()
    {
        using var dir = new TestDirectory();
        var clean = A603.Value;
        var target = ByName(clean, "Symbolic IO Field_6", SymbolicFieldMode.Output);
        // Ссылка на PS_Fill_Color (u16 Id таблицы, u16 индекс) на +0x3c от конца ссылок VIEW_OUT.
        var (corrupted, _) = CorruptedCopy.U16(dir, A603Sample, "VIEW_OUT", target.Element.Index,
            BodyOffset(clean, target.Element) + 0x3e, ushort.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var field = doc.SymbolicFields.Single(f => f.Element == target.Element);

        Assert.Contains(doc.Warnings, warning => warning.Contains("PS_Fill_Color", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.Output, field.Mode);
        Assert.NotNull(field.Appearance);
        Assert.Null(field.Appearance.Fill);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Text);
    }

    /// <summary>Повреждённый размер блока оформления TwoState оставляет Appearance null, сохраняя Mode, Tag и OnValue.</summary>
    [Fact]
    public void DamagedTwoStateStyleBlock_LeavesAppearanceNullAndKeepsGeneral()
    {
        using var dir = new TestDirectory();
        var clean = A603.Value;
        var twoState = ByName(clean, "Symbolic IO Field_5", SymbolicFieldMode.TwoState);
        var (corrupted, _) = CorruptedCopy.U32(dir, A603Sample, "VIEW_STATEBUTTO", twoState.Element.Index,
            BodyOffset(clean, twoState.Element) + 0x14, 0x10000);

        var doc = FwxReader.Read(corrupted);
        var field = doc.SymbolicFields.Single(f => f.Element == twoState.Element);

        Assert.Contains(doc.Warnings, warning => warning.Contains("VIEW_STATEBUTTO", StringComparison.Ordinal)
            && warning.Contains("блок оформления", StringComparison.Ordinal));
        Assert.Null(field.Appearance);
        Assert.Equal(SymbolicFieldMode.TwoState, field.Mode);
        Assert.Equal("DB_ST7_SEQ_INIT_DONE", field.Tag);
        Assert.Equal(twoState.OnValue, field.OnValue);
    }

    /// <summary>Повреждённый байт прозрачности PS_Fill_Color обнуляет только Fill, сохраняя Border, Text и Fonts.</summary>
    [Fact]
    public void DamagedFillTransparencyByte_PreservesBorderTextAndFonts()
    {
        using var dir = new TestDirectory();
        var step = StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc");
        // Цвет и байт прозрачности PS_Fill_Color[0] на +0x14..+0x17: подтверждены только 0x00 и 0xff.
        var (corrupted, _) = CorruptedCopy.U32(dir, Path.GetRelativePath(RepositoryPaths.Root, step), "PS_Fill_Color", 0, 0x14, 0x7fffffff);

        var doc = FwxReader.Read(corrupted);
        var field = ByName(doc, "Symbolic_IO_Field_Screen", SymbolicFieldMode.InputOutput);

        Assert.Contains(doc.Warnings, warning => warning.Contains("PS_Fill_Color", StringComparison.Ordinal));
        Assert.NotNull(field.Appearance);
        Assert.Null(field.Appearance.Fill);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Text);
        Assert.NotEmpty(field.Appearance.Fonts);
    }

    /// <summary>Повреждённая метка стилей у VIEW_OUT оставляет Fonts пустым, сохраняя Border, Text и Fill.</summary>
    [Fact]
    public void DamagedOutputStyleMark_LeavesFontsEmptyAndPreservesStyles()
    {
        using var dir = new TestDirectory();
        var clean = A603.Value;
        var target = ByName(clean, "Symbolic IO Field_6", SymbolicFieldMode.Output);
        // Метка 0x9ffffe00 на +0x40 от конца ссылок VIEW_OUT.
        var (corrupted, _) = CorruptedCopy.U32(dir, A603Sample, "VIEW_OUT", target.Element.Index,
            BodyOffset(clean, target.Element) + 0x40, 0x12345678);

        var doc = FwxReader.Read(corrupted);
        var field = doc.SymbolicFields.Single(f => f.Element == target.Element);

        Assert.Contains(doc.Warnings, warning => warning.Contains("VIEW_OUT", StringComparison.Ordinal)
            && warning.Contains("метка стилей", StringComparison.Ordinal));
        Assert.NotNull(field.Appearance);
        Assert.Empty(field.Appearance.Fonts);
        Assert.NotNull(field.Appearance.Border);
        Assert.NotNull(field.Appearance.Text);
        Assert.NotNull(field.Appearance.Fill);
    }

    /// <summary>Найти символическое поле по имени объекта и режиму.</summary>
    /// <returns>Первое совпавшее поле.</returns>
    private static SymbolicFieldGeneral ByName(FwxDocument doc, string name, SymbolicFieldMode mode) =>
        doc.SymbolicFields.First(field =>
            field.Mode == mode
            && doc.ScreenObjects.Any(obj => obj.Element == field.Element && obj.Name == name));

    /// <summary>Смещение тела именованной записи элемента от начала записи.</summary>
    /// <returns>Смещение конца ссылок заголовка в байтах.</returns>
    private static int BodyOffset(FwxDocument doc, VarReference element)
    {
        var item = ElementLink.Item(doc, doc.FindTable(element.Table)!, element.Index);
        return (int)NamedElement.TryBodyOffset(doc.Binary, item)!.Value;
    }

    /// <summary>Найти именованный элемент в таблице FWC по точному имени (включая элементы шаблона вне SCREEN).</summary>
    /// <returns>Ссылка на найденный элемент.</returns>
    private static VarReference FindNamedElement(FwxDocument doc, string tableName, string name)
    {
        var table = doc.FindTable(tableName)!;
        for (var i = 0; i < table.Entries; i++)
        {
            var item = ElementLink.Item(doc, table, i);
            if (NamedElement.TryName(doc.Binary, item) == name)
            {
                return new VarReference(table.Id, i);
            }
        }
        throw new InvalidOperationException($"Элемент {name} не найден в {tableName}");
    }

    /// <summary>Прочитать атрибуты <c>Hmi.Screen.SymbolicIOField</c> из readback XML TIA.</summary>
    /// <returns>Словарь имя атрибута → значение.</returns>
    private static Dictionary<string, string> ReadXmlAttributes(string xmlPath) =>
        XDocument.Load(xmlPath)
            .Descendants("Hmi.Screen.SymbolicIOField")
            .First()
            .Element("AttributeList")!
            .Elements()
            .ToDictionary(element => element.Name.LocalName, element => element.Value);

    /// <summary>Ожидаемая подпись стиля рамки в программе по значению EdgeStyle из XML TIA.</summary>
    /// <returns>Текст стиля рамки.</returns>
    private static string ExpectedEdgeStyle(string xmlEdgeStyle) => xmlEdgeStyle switch
    {
        "Solid" => "Solid",
        "Double" => "Double line",
        "Dash" or "Dot" or "DashDot" or "DashDotDot" => "Dash / Dot / DashDot / DashDotDot",
        _ => xmlEdgeStyle
    };
}
