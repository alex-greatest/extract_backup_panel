using FlexRt.Export.ScreenEvents;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>События экранов в шаговых копиях с повреждёнными списками, функциями и ссылками.</summary>
public sealed class DamagedScreenEventsRunTests
{
    /// <summary>
    /// Шаг 13 (Screen_2: Loaded SetBit, Cleared SetBit и ResetBit), число ссылок элемента FUNC_LIST Loaded — 0x40:
    /// предупреждение с таблицей и смещением, Loaded «не прочитано», Cleared цел.
    /// </summary>
    [Fact]
    public void BrokenFunctionList_EventNotRead()
    {
        using var dir = new TestDirectory();
        var loaded = LoadedListIndex();
        // +0x04 — u32 число ссылок, см. ReferenceHeader
        var (input, item) = CorruptedCopy.U32(dir, StepThirteen(), "FUNC_LIST", loaded, 0x04, 0x40);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"FUNC_LIST @ 0x{item.Offset:X}: запись {loaded + 1}: 64 ссылок не помещаются в {item.Length} байт"], doc.Warnings);
        var events = new ScreenEventTexts(doc).Of(doc.Screens.Single(s => s.Name == "Screen_2"));
        Assert.False(events[0].IsRead);
        Assert.Equal(["1 SetBit Tag=Bool_I1_5", "2 ResetBit Tag=Bool_I0_0"], events[1].Functions.Select(ScreenEventsRunTests.Line));
    }

    /// <summary>
    /// Шаг 13, первое слово функции SetBit события Cleared (FUNC_BIT 1) — 7: предупреждение с таблицей и смещением, эта
    /// функция «не прочитано», ResetBit того же события и Loaded целы.
    /// </summary>
    [Fact]
    public void BrokenFunction_OnlyItNotRead()
    {
        using var dir = new TestDirectory();
        var (input, item) = CorruptedCopy.U32(dir, StepThirteen(), "FUNC_BIT", 0, 0x00, 7);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"FUNC_BIT @ 0x{item.Offset:X}: запись 1: первое слово 7, ожидалось 1"], doc.Warnings);
        var events = new ScreenEventTexts(doc).Of(doc.Screens.Single(s => s.Name == "Screen_2"));
        Assert.Equal(["1 SetBit Tag=Bool_I0_0"], events[0].Functions.Select(ScreenEventsRunTests.Line));
        Assert.Equal([$"1 {ScreenEventTexts.NotRead}", "2 ResetBit Tag=Bool_I0_0"], events[1].Functions.Select(ScreenEventsRunTests.Line));
        Assert.Equal("FUNC_BIT 1", events[1].Functions[0].Element);
    }

    /// <summary>
    /// Шаг 20, тип VARIANT параметра ClearAlarmBuffer (<c>Fn_03_04</c>, FUNC_CLEARMSG 1) — 0x11: предупреждение с таблицей,
    /// номером записи и смещением, значение <c>?</c>, функция и остальные экраны читаются.
    /// </summary>
    [Fact]
    public void UnknownVariantType_ParameterUnknown()
    {
        using var dir = new TestDirectory();
        // +0x10 — u16 тип первого блока VARIANT: за u32 1, u32 R = 0, u32 подкодом и u32 видами параметров
        var (input, item) = CorruptedCopy.U16(dir, StepTwenty(), "FUNC_CLEARMSG", 0, 0x10, 0x11);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"FUNC_CLEARMSG: запись 1 @ 0x{item.Offset:X}: тип параметра 1 0x11 (слово 0x0) не известен, параметр не прочитан"], doc.Warnings);
        var lines = ScreenEventsRunTests.Lines(doc);
        Assert.Contains("Fn_03_04 Loaded: 1 ClearAlarmBuffer Alarm class number=?", lines);
        Assert.Contains("Fn_03_05 Loaded: 1 ShowSystemAlarm Text/value=S102_0", lines);
    }

    /// <summary>
    /// Шаг 20, смещение строки параметра ShowSystemAlarm (<c>Fn_03_05</c>, FUNC_SYSMSG 1) — 0xffff: предупреждение с
    /// таблицей и смещением, функция «не прочитано», остальные экраны читаются.
    /// </summary>
    [Fact]
    public void StringOutsideElement_FunctionNotRead()
    {
        using var dir = new TestDirectory();
        // +0x18 — u32 смещение строки в первом блоке VARIANT (блок с +0x10, значение на +8)
        var (input, item) = CorruptedCopy.U32(dir, StepTwenty(), "FUNC_SYSMSG", 0, 0x18, 0xffff);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"FUNC_SYSMSG @ 0x{item.Offset:X}: запись 1: смещение строки 0xffff вне элемента"], doc.Warnings);
        var lines = ScreenEventsRunTests.Lines(doc);
        Assert.Contains($"Fn_03_05 Loaded: 1 {ScreenEventTexts.NotRead}", lines);
        Assert.Contains("Fn_03_04 Loaded: 1 ClearAlarmBuffer Alarm class number=1", lines);
    }

    /// <summary>
    /// Шаг 13, ссылка элемента ADAPTDEMULTIPLE события Cleared <c>Screen_2</c> ведёт на VARSYS: предупреждение с
    /// таблицей и смещением, Cleared «не прочитано», Loaded цел.
    /// </summary>
    [Fact]
    public void ClearedTargetNotFunction_EventNotRead()
    {
        using var dir = new TestDirectory();
        var source = FwxReader.Read(StepCopies.Path(StepCopies.Events, "13_both_events.fwc"));
        var cleared = ListIndex(source, "ADAPTDEMULTIPLE");
        // +0x08 — u16 Id таблицы первой ссылки: за u32 0 и u32 R = 1
        var (input, item) = CorruptedCopy.U16(dir, StepThirteen(), "ADAPTDEMULTIPLE", cleared, 0x08, (ushort)source.FindTable("VARSYS")!.Id);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"ADAPTDEMULTIPLE @ 0x{item.Offset:X}: запись {cleared + 1}: ссылка на VARSYS, ожидалась FUNC_LIST или функция FUNC_*"], doc.Warnings);
        var events = new ScreenEventTexts(doc).Of(doc.Screens.Single(s => s.Name == "Screen_2"));
        Assert.Equal(["1 SetBit Tag=Bool_I0_0"], events[0].Functions.Select(ScreenEventsRunTests.Line));
        Assert.False(events[1].IsRead);
    }

    /// <summary>
    /// Шаг 13, номер элемента в ссылке записи <c>Screen_2</c> на FUNC_LIST — 0x7f (за последним элементом): в
    /// предупреждении — имя экрана, Loaded «не прочитано», Cleared цел.
    /// </summary>
    [Fact]
    public void ListLinkBeyondLast_WarningNamesScreen()
    {
        using var dir = new TestDirectory();
        var source = FwxReader.Read(StepCopies.Path(StepCopies.Events, "13_both_events.fwc"));
        var list = source.FindTable("FUNC_LIST")!;
        var screen = source.Screens.Single(s => s.Name == "Screen_2");
        var (input, _) = CorruptedCopy.U16(dir, StepThirteen(), "SCREEN", screen.Index, ReferenceIndexOffset(screen, list.Id), 0x7f);
        var doc = FwxReader.Read(input);

        Assert.Equal([$"FUNC_LIST @ 0x{list.Offset:X}: экран Screen_2 ссылается на элемент 128, а элементов {list.Entries}"], doc.Warnings);
        var events = new ScreenEventTexts(doc).Of(doc.Screens.Single(s => s.Name == "Screen_2"));
        Assert.False(events[0].IsRead);
        Assert.Equal(["1 SetBit Tag=Bool_I1_5", "2 ResetBit Tag=Bool_I0_0"], events[1].Functions.Select(ScreenEventsRunTests.Line));
    }

    /// <summary>
    /// Смещение u16 номера элемента в ссылке записи SCREEN на таблицу: u16 вид, u16 длина имени, имя с нулями до
    /// кратности 4, u32 R, ссылки по 8 байт (u16 Id таблицы, u16 номер элемента, …).
    /// </summary>
    /// <returns>Смещение от начала записи.</returns>
    private static int ReferenceIndexOffset(Screen screen, int table)
    {
        var references = 4 + (screen.Name.Length * 2 + 3) / 4 * 4 + 4;
        var k = screen.References.Select((r, i) => (r, i)).First(x => x.r.Table == table).i;
        return references + k * 8 + 2;
    }

    /// <summary>Номер элемента с нуля в ссылке записи <c>Screen_2</c> на таблицу события.</summary>
    /// <returns>Номер элемента.</returns>
    private static int ListIndex(FwxDocument doc, string table)
    {
        var id = doc.FindTable(table)!.Id;
        return doc.Screens.Single(s => s.Name == "Screen_2").References.First(r => r.Table == id).Index;
    }

    /// <summary>Шаг 20 — путь относительно корня репозитория; копии нет — тест падает.</summary>
    /// <returns>Путь к копии относительно корня репозитория.</returns>
    private static string StepTwenty()
    {
        const string step = "20_all_functions.fwc";
        StepCopies.Path(StepCopies.Events, step);
        return $"{StepCopies.Events}/{step}";
    }

    /// <summary>Номер элемента FUNC_LIST события Loaded экрана Screen_2 шага 13.</summary>
    /// <returns>Номер с нуля.</returns>
    private static int LoadedListIndex()
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.Events, "13_both_events.fwc"));
        var list = doc.FindTable("FUNC_LIST")!.Id;
        return doc.Screens.Single(s => s.Name == "Screen_2").References.First(r => r.Table == list).Index;
    }

    /// <summary>Шаг 13 — путь относительно корня репозитория; копии нет — тест падает.</summary>
    /// <returns>Путь к копии относительно корня репозитория.</returns>
    private static string StepThirteen()
    {
        const string step = "13_both_events.fwc";
        StepCopies.Path(StepCopies.Events, step);
        return $"{StepCopies.Events}/{step}";
    }
}
