using FlexRt.Export;
using FlexRt.Export.ScreenObjects;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using FlexRt.Parsing.Panel.Screens.Objects;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// General символического поля (<see cref="FwxDocument.SymbolicFields"/>): образец <c>samples/a603/pdata.fwc</c>,
/// шаговые копии <c>data/real/steps-symbolic-general/results/</c> (вне git) и испорченные копии с частичным чтением.
/// </summary>
public sealed class SymbolicFieldRunTests
{
    /// <summary>Код языка English (United States) в образцах.</summary>
    private const int English = 0x0409;

    /// <summary>Смещение длины блока оформления от начала тела элемента VIEW_STATEBUTTO.</summary>
    private const int StyleSizeOffset = 0x14;

    /// <summary>Начало блока оформления от начала тела элемента VIEW_STATEBUTTO.</summary>
    private const int StyleOffset = 0x18;

    /// <summary>От метки после оформления до дескрипторов и индексов Text off / Text on.</summary>
    private const int StateTextOffset = 0x08;

    /// <summary>A603A0097: 19 полей (Output, InputOutput, TwoState) без предупреждений, включая шаблон TEXTCOMPOSER.</summary>
    [Fact]
    public void A603_ReadsAllModesAndDynamicTemplateWithoutWarnings()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/a603/pdata.fwc"));
        var strings = LanguageStrings.Of(doc);

        Assert.Empty(doc.Warnings);
        Assert.Equal(19, doc.SymbolicFields.Count);

        var output = ByName(doc, "Template_Symbolic I/O field_1");
        Assert.Equal(SymbolicFieldMode.Output, output.Mode);
        Assert.Equal("DB_ST7_BasicLogic_Work_Mode_Machine_mode_no", output.Tag);
        Assert.Null(output.VisibleEntries);
        Assert.True(output.HasTextList);
        Assert.Equal(5, output.Entries!.Count);
        Assert.Equal("AUTO", SymbolicFieldTexts.EntryText(strings, English, output.Entries[1]));

        var dynamicField = ByName(doc, "Symbolic IO Field_6");
        Assert.Equal(SymbolicFieldMode.Output, dynamicField.Mode);
        Assert.Equal(56, dynamicField.Entries!.Count);
        Assert.True(dynamicField.Entries[0].Dynamic);
        Assert.Equal("[динамический текст]", SymbolicFieldTexts.EntryText(strings, English, dynamicField.Entries[0]));

        var combo = ByName(doc, "Symbolic I/O field_1", "DB_ST7_HMI_MANU_AxisProcessMove_ProgramNumber");
        Assert.Equal(SymbolicFieldMode.InputOutput, combo.Mode);
        Assert.Equal(4, combo.VisibleEntries);
        Assert.Equal(5, combo.Entries!.Count);

        var twoState = ByName(doc, "Symbolic IO Field_5");
        Assert.Equal(SymbolicFieldMode.TwoState, twoState.Mode);
        Assert.Equal("DB_ST7_SEQ_INIT_DONE", twoState.Tag);
        Assert.False(twoState.HasTextList);
        Assert.NotNull(twoState.OnValue);
    }

    /// <summary>Сводная копия Project1: режимы, Visible entries, SingleBit, Default, номера битов и знаковые диапазоны.</summary>
    [Fact]
    public void Steps_ReadComboOutputBitDefaultBinaryAndSignedLists()
    {
        var doc = ReadStepBundle(out var strings);

        Assert.Equal(15, doc.SymbolicFields.Count);

        var baseline = ByName(doc, "Symbolic_00_baseline");
        Assert.Equal(SymbolicFieldMode.InputOutput, baseline.Mode);
        Assert.Null(baseline.Tag);
        Assert.Equal(3, baseline.VisibleEntries);
        Assert.False(baseline.HasTextList);
        Assert.Null(baseline.Entries);

        var entriesStep = ByName(doc, "Symbolic_04_entries");
        Assert.Equal(SymbolicFieldMode.InputOutput, entriesStep.Mode);
        Assert.Equal("Tag_ScreenNumber", entriesStep.Tag);
        Assert.Equal(6, entriesStep.VisibleEntries);
        Assert.Equal(["LIST_RELEASED_10", "LIST_PRESSED_20"],
            entriesStep.Entries!.Select(e => SymbolicFieldTexts.EntryText(strings, English, e)));

        var input = ByName(doc, "Symbolic_05_input");
        Assert.Equal(SymbolicFieldMode.Input, input.Mode);

        var output = ByName(doc, "Symbolic_06_output");
        Assert.Equal(SymbolicFieldMode.Output, output.Mode);
        Assert.Null(output.VisibleEntries);
        Assert.Equal(2, output.Entries!.Count);

        AssertBitAndRangeLists(doc, strings);
    }

    /// <summary>Проверить списки по номеру бита, с запасным текстом и со знаковыми диапазонами.</summary>
    private static void AssertBitAndRangeLists(FwxDocument doc, LanguageStrings strings)
    {
        var bitCombo = ByName(doc, "Symbolic_12_bit_list_five");
        Assert.Equal(SymbolicFieldMode.InputOutput, bitCombo.Mode);
        Assert.Equal(5, bitCombo.BitNumber);
        Assert.Equal(2, bitCombo.Entries!.Count);

        var bitOutput = ByName(doc, "Symbolic_16_bit_list_output");
        Assert.Equal(SymbolicFieldMode.Output, bitOutput.Mode);
        Assert.Equal(5, bitOutput.BitNumber);

        var withDefault = ByName(doc, "Symbolic_17_list_default");
        Assert.Equal(3, withDefault.Entries!.Count);
        Assert.Null(withDefault.Entries[2].From);
        Assert.Null(withDefault.Entries[2].To);
        Assert.Equal("LIST_DEFAULT_MARK", SymbolicFieldTexts.EntryText(strings, English, withDefault.Entries[2]));

        var bitNumbers = ByName(doc, "Symbolic_19_binary_list");
        Assert.True(bitNumbers.ListUsesBitNumbers);
        Assert.Equal([(0, null), (5, null)], bitNumbers.Entries!.Select(e => (e.From!.Value, e.To)));

        var signed = ByName(doc, "Symbolic_20_signed_list");
        Assert.False(signed.ListUsesBitNumbers);
        Assert.Equal([(-4, -2), (1, 1)], signed.Entries!.Select(e => (e.From!.Value, e.To!.Value)));
    }

    /// <summary>Сводная копия Project1: TwoState (OnValue, Text off и Text on).</summary>
    [Fact]
    public void Steps_ReadTwoStateOnValueAndTexts()
    {
        var doc = ReadStepBundle(out var strings);

        var off = ByName(doc, "Symbolic_13_state_text_off");
        Assert.Equal(SymbolicFieldMode.TwoState, off.Mode);
        Assert.Equal("Tag_ScreenNumber", off.Tag);
        Assert.Equal(1, off.OnValue);
        Assert.True(off.StateTextsRead);
        Assert.Equal("TextOff_MARK", SymbolicFieldTexts.StateText(strings, English, off.OffTextIndex, off.StateTextsRead));
        Assert.Equal("1", SymbolicFieldTexts.StateText(strings, English, off.OnTextIndex, off.StateTextsRead));

        var on = ByName(doc, "Symbolic_14_state_text_on");
        Assert.Equal("0", SymbolicFieldTexts.StateText(strings, English, on.OffTextIndex, on.StateTextsRead));
        Assert.Equal("TextOn_MARK", SymbolicFieldTexts.StateText(strings, English, on.OnTextIndex, on.StateTextsRead));

        var onValue = ByName(doc, "Symbolic_15_state_on_value");
        Assert.Equal(21, onValue.OnValue);
    }

    /// <summary>Испорченный индекс строки в SYMB SingleBit: предупреждение, Entries пусты, но тег и BitNumber сохраняются.</summary>
    [Fact]
    public void DamagedSingleBitStringIndex_PreservesTagAndBitNumberAndWarns()
    {
        using var dir = new TestDirectory();
        var step = StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc");
        var clean = FwxReader.Read(step);
        var target = ByName(clean, "Symbolic_12_bit_list_five");
        var (symbIndex, valuesOffset) = SingleBitValueOffset(clean, target.Element);
        var (corrupted, _) = CorruptedCopy.U32(dir, Relative(step), "SYMB", symbIndex, valuesOffset, uint.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var field = ByName(doc, "Symbolic_12_bit_list_five");

        Assert.Contains(doc.Warnings, w => w.Contains("SYMB", StringComparison.Ordinal) && w.Contains("STRINGSTORE", StringComparison.Ordinal));
        Assert.Equal("Tag_ScreenNumber", field.Tag);
        Assert.False(field.TagUnread);
        Assert.Equal(5, field.BitNumber);
        Assert.Null(field.Entries);
        Assert.Equal(2, ByName(doc, "Symbolic_03_tag_and_list").Entries!.Count);
    }

    /// <summary>Неразрешимая ссылка на тег в SYMB: TagUnread установлен, но BitNumber и записи списка читаются.</summary>
    [Fact]
    public void UnresolvedSymbolTagLink_MarksTagUnreadAndKeepsBitAndEntries()
    {
        using var dir = new TestDirectory();
        var step = StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc");
        var clean = FwxReader.Read(step);
        var target = ByName(clean, "Symbolic_12_bit_list_five");
        var (symbIndex, _) = SingleBitValueOffset(clean, target.Element);
        // Первая ссылка заголовка SYMB (смещение +0x08 от начала записи): u16 id таблицы, u16 индекс элемента.
        var (corrupted, _) = CorruptedCopy.U16(dir, Relative(step), "SYMB", symbIndex, 0x0a, ushort.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var field = ByName(doc, "Symbolic_12_bit_list_five");

        Assert.Null(field.Tag);
        Assert.True(field.TagUnread);
        Assert.Equal(5, field.BitNumber);
        Assert.Equal(2, field.Entries!.Count);
    }

    /// <summary>Повреждённый блок оформления TwoState: предупреждение, но поле остаётся в SymbolicFields как TwoState.</summary>
    [Fact]
    public void DamagedTwoStateStyleSize_KeepsFieldAndWarns()
    {
        using var dir = new TestDirectory();
        const string sample = "samples/a603/pdata.fwc";
        var clean = FwxReader.Read(RepositoryPaths.InRepo(sample));
        var twoState = ByName(clean, "Symbolic IO Field_5");
        var table = clean.FindTable("VIEW_STATEBUTTO")!;
        var item = ElementLink.Item(clean, table, twoState.Element.Index);
        var body = NamedElement.TryBodyOffset(clean.Binary, item)!.Value;
        var (corrupted, _) = CorruptedCopy.U32(dir, sample, "VIEW_STATEBUTTO", twoState.Element.Index, (int)body + StyleSizeOffset, 0x10000);

        var doc = FwxReader.Read(corrupted);
        var field = doc.SymbolicFields.Single(f => f.Element == twoState.Element);

        Assert.Contains(doc.Warnings, w => w.Contains("VIEW_STATEBUTTO", StringComparison.Ordinal) && w.Contains("блок оформления", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.TwoState, field.Mode);
        Assert.Equal("DB_ST7_SEQ_INIT_DONE", field.Tag);
        Assert.Equal(twoState.OnValue, field.OnValue);
        Assert.False(field.StateTextsRead);
    }

    /// <summary>Повреждённый индекс Text off в TwoState: предупреждение, OnValue и тег сохраняются, StateTextsRead снят.</summary>
    [Fact]
    public void DamagedTwoStateTextIndex_KeepsOnValueAndWarns()
    {
        using var dir = new TestDirectory();
        var step = StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc");
        var clean = FwxReader.Read(step);
        var twoState = ByName(clean, "Symbolic_15_state_on_value");
        var table = clean.FindTable("VIEW_STATEBUTTO")!;
        var item = ElementLink.Item(clean, table, twoState.Element.Index);
        var body = NamedElement.TryBodyOffset(clean.Binary, item)!.Value;
        var styleEnd = body + StyleOffset + clean.Binary.D4(item.Offset + body + StyleSizeOffset);
        var mark = (styleEnd + 3) / 4 * 4;
        var offIndexOffset = (int)(mark + StateTextOffset + 0x04);
        var (corrupted, _) = CorruptedCopy.U32(dir, Relative(step), "VIEW_STATEBUTTO", twoState.Element.Index, offIndexOffset, uint.MaxValue);

        var doc = FwxReader.Read(corrupted);
        var field = ByName(doc, "Symbolic_15_state_on_value");

        Assert.Contains(doc.Warnings, w => w.Contains("VIEW_STATEBUTTO", StringComparison.Ordinal) && w.Contains("STRINGSTORE", StringComparison.Ordinal));
        Assert.Equal(SymbolicFieldMode.TwoState, field.Mode);
        Assert.Equal("Tag_ScreenNumber", field.Tag);
        Assert.Equal(21, field.OnValue);
        Assert.False(field.StateTextsRead);
    }

    /// <summary>Прочитать сводную контрольную копию <c>90_ui_general.fwc</c> без предупреждений.</summary>
    /// <returns>Разобранный документ и строки панели.</returns>
    private static FwxDocument ReadStepBundle(out LanguageStrings strings)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.SymbolicGeneral, "90_ui_general.fwc"));
        Assert.Empty(doc.Warnings);
        strings = LanguageStrings.Of(doc);
        return doc;
    }

    /// <summary>Найти символическое поле документа по имени объекта (и при повторах — по тегу).</summary>
    /// <returns>Первое совпавшее поле.</returns>
    private static SymbolicFieldGeneral ByName(FwxDocument doc, string name, string? tag = null) =>
        doc.SymbolicFields.First(f =>
            doc.ScreenObjects.Any(o => o.Element == f.Element && o.Name == name)
            && (tag is null || f.Tag == tag));

    /// <summary>Найти индекс SYMB и смещение первого индекса строки у SingleBit-поля.</summary>
    /// <returns>Номер записи SYMB с нуля и смещение значения внутри неё.</returns>
    private static (int SymbIndex, int ValuesOffset) SingleBitValueOffset(FwxDocument doc, VarReference element)
    {
        var owner = doc.FindTable(element.Table)!;
        var source = ElementLink.Item(doc, owner, element.Index);
        var links = NamedElement.TryReferences(doc.Binary, source)!;
        var symbTable = doc.FindTable("SYMB")!;
        var symbLink = links.First(l => l.Table == symbTable.Id);
        var symbItem = ElementLink.Item(doc, symbTable, symbLink.Index);
        var (end, _) = ReferenceHeader.Read(doc.Binary, symbItem, symbTable.Name);
        var bit = SymbolListLayout.ReadSingleBit(doc.Binary, symbItem, end)!.Value;
        return (symbLink.Index, (int)bit.Values);
    }

    /// <summary>Путь файла относительно корня репозитория для <see cref="CorruptedCopy"/>.</summary>
    /// <returns>Относительный путь.</returns>
    private static string Relative(string absolutePath) =>
        Path.GetRelativePath(RepositoryPaths.Root, absolutePath);
}
