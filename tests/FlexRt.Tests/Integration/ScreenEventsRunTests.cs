using System.Text.Json;
using FlexRt.Export.ScreenEvents;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel;
using Xunit;

namespace FlexRt.Tests.Integration;

/// <summary>
/// События экранов Loaded и Cleared (вкладка Events окна, тексты <see cref="ScreenEventTexts"/>): шаговые копии
/// Project1 <c>data/real/steps-events/</c> (вне git) против карты функций из TIA (<c>*.json</c> рядом с копиями),
/// A603A0097 и <c>samples/pdata.fwc</c>.
/// </summary>
public sealed class ScreenEventsRunTests
{
    /// <summary>
    /// Значения, которые окно сознательно показывает не как TIA (решения пользователя 2026-10-29): объекты проекта —
    /// видом и номером (их таблицы не разобраны), окно Global screen — таблицей и номером (имени в файле нет), имя
    /// программы — в кавычках, как его пишет TIA.
    /// </summary>
    private static readonly Dictionary<string, string> Shown = new()
    {
        ["DataLog_1"] = "журнал #2",
        ["AlarmLog_1"] = "журнал #5",
        ["Data_log_1"] = "журнал #0",
        ["Alarm_log_1"] = "журнал #3",
        ["Report_1"] = "отчёт #0",
        ["Text_list_1"] = "текстовый список #31",
        ["AW1"] = "SCREEN_SYS 7",
        [@"\Storage Card SD\p.exe"] = """
            "\Storage Card SD\p.exe"
            """
    };

    /// <summary>
    /// Каждая функция карты TIA (экран, функция, параметры) — на вкладке Events своего экрана: то же имя (у пар — одно
    /// из имён через « / », у RecipeView — одно), те же имена параметров и значения (кроме <see cref="Shown"/>);
    /// GetDataRecordName — отдельно (<see cref="Expected"/>).
    /// </summary>
    [Theory]
    [InlineData("20_all_functions")]
    [InlineData("21_project_objects")]
    [InlineData("22_screen_objects")]
    public void Steps_FunctionsAsInTia(string step)
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.Events, $"{step}.fwc"));
        Assert.Empty(doc.Warnings);
        var texts = new ScreenEventTexts(doc);
        var records = JsonDocument.Parse(File.ReadAllText(StepCopies.Path(StepCopies.Events, $"{step}.json"))).RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(records);

        foreach (var record in records)
        {
            var table = record.GetProperty("table").GetString()!;
            var element = $"{table} {ElementIndex(doc, record, table) + 1}";
            var screen = doc.Screens.Single(s => s.Name == record.GetProperty("screen").GetString());
            var (eventName, function) = texts.Of(screen)
                .SelectMany(e => e.Functions.Select(f => (e.Name, f)))
                .Single(x => x.f.Element == element);
            if (record.TryGetProperty("event", out var expectedEvent))
            {
                Assert.Equal(expectedEvent.GetString(), eventName);
            }
            var name = record.GetProperty("func").GetString()!;
            Assert.True(function.IsRead, element);
            Assert.Contains(name, function.Name.Split(" / "));
            if (name.StartsWith("RecipeView", StringComparison.Ordinal))
            {
                // объект RV1 ссылается на RECIPE_FACTORY — имя одно, без пары SystemDiagnosticView
                Assert.Equal(name, function.Name);
            }
            Assert.Equal(Expected(name, record), function.Parameters.Select(p => $"{p.Name}={p.Value}"));
        }
    }

    /// <summary>
    /// A603A0097 (TP1900 Comfort, V21): 12 экранов с Loaded — Logoff или SetTag, у <c>300_Service</c> — Cleared
    /// Logoff; тег SetTag <c>410…416</c> — через элемент LIMIT <c>Diag_SelectIn~20</c>. Все 13 событий сверены с TIA
    /// (выгрузка экранов через Openness, 2026-10-29).
    /// </summary>
    [Fact]
    public void A603_LoadedAndCleared()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/a603/pdata.fwc"));
        var lines = Lines(doc);

        Assert.Equal(
        [
            "001_AUTO_SCREEN Loaded: 1 Logoff",
            "002_NEXT_STEP Loaded: 1 Logoff",
            "300_Service Cleared: 1 Logoff",
            "410_I_S01 Loaded: 1 SetTag Tag=Diag_SelectIn Value=0",
            "411_I_S02 Loaded: 1 SetTag Tag=Diag_SelectIn Value=1",
            "412_I_S03 Loaded: 1 SetTag Tag=Diag_SelectIn Value=11",
            "413_I_S04 Loaded: 1 SetTag Tag=Diag_SelectIn Value=12",
            "414_I_S05 Loaded: 1 SetTag Tag=Diag_SelectIn Value=13",
            "415_I_S06 Loaded: 1 SetTag Tag=Diag_SelectIn Value=14",
            "416_I_S07 Loaded: 1 SetTag Tag=Diag_SelectIn Value=15",
            "430_O_S01 Loaded: 1 SetTag Tag=Diag_SelectOut Value=0",
            "431_O_S02 Loaded: 1 SetTag Tag=Diag_SelectOut Value=1",
            "432_O_S03 Loaded: 1 SetTag Tag=Diag_SelectOut Value=10"
        ], lines);
        Assert.DoesNotContain(doc.Warnings, w => w.Contains("FUNC_") || w.Contains("ADAPTDEMULTIPLE"));
    }

    /// <summary><c>samples/pdata.fwc</c>: у Root screen Loaded — SetTag Tag_ScreenNumber 1 (как в TIA), Cleared пуст.</summary>
    [Fact]
    public void Sample_RootScreenSetTag()
    {
        var doc = FwxReader.Read(RepositoryPaths.InRepo("samples/pdata.fwc"));

        Assert.Equal(["Root screen Loaded: 1 SetTag Tag=Tag_ScreenNumber Value=1"], Lines(doc));
        Assert.Empty(doc.Warnings);
    }

    /// <summary>
    /// Шаг 24: у <c>Obj_P</c> Loaded — SetTag на член DB (<c>xxxx_2.Element_1</c>, в ПЛК
    /// <c>Data_block_1.ddd.Element_1</c>) со значением 7, как в TIA; без предупреждений.
    /// </summary>
    [Fact]
    public void Step24_DbMemberTag()
    {
        var doc = FwxReader.Read(StepCopies.Path(StepCopies.Events, "24_settag_db_member.fwc"));

        Assert.Empty(doc.Warnings);
        Assert.Contains("Obj_P Loaded: 1 SetTag Tag=xxxx_2.Element_1 Value=7", Lines(doc));
    }

    /// <summary>Номер элемента функции записи карты: <c>el</c>, у копии 22 его нет — элемент с теми же байтами (<c>hex</c>).</summary>
    /// <returns>Номер элемента с нуля.</returns>
    private static int ElementIndex(FwxDocument doc, JsonElement record, string table)
    {
        if (record.TryGetProperty("el", out var el))
        {
            return el.GetInt32();
        }
        var hex = record.GetProperty("hex").GetString()!.Replace(" ", "");
        return FwxReader.Items(doc.Binary, doc.FindTable(table)!)
            .First(i => Convert.ToHexStringLower(doc.Binary.Span(i.Offset, i.Length)) == hex).Index;
    }

    /// <summary>
    /// Параметры функции, как их показывает окно: <c>имя=значение</c> из карты TIA с заменами <see cref="Shown"/>;
    /// у GetDataRecordName второй тег — ссылка на таблицу 0 (нет в TOC, <c>?</c>).
    /// </summary>
    /// <returns>Строки параметров.</returns>
    private static string[] Expected(string function, JsonElement record)
    {
        var parameters = record.GetProperty("params").EnumerateArray()
            .Select(p => (Name: p[0].GetString()!, Value: p[1].GetString()!))
            .Select(p => $"{p.Name}={Shown.GetValueOrDefault(p.Value, p.Value)}")
            .ToArray();
        if (function == "GetDataRecordName")
        {
            parameters[3] = "Data record name=?";
        }
        return parameters;
    }

    /// <summary>События всех экранов с функциями: <c>экран событие: номер имя параметр=значение …</c>, по имени экрана.</summary>
    /// <returns>Строки по событию с функциями.</returns>
    internal static List<string> Lines(FwxDocument doc)
    {
        var texts = new ScreenEventTexts(doc);
        return
        [
            .. doc.Screens.Where(s => !s.IsService)
                .SelectMany(s => texts.Of(s).Where(e => e.Functions.Count > 0)
                    .Select(e => $"{s.Name} {e.Name}: {string.Join("; ", e.Functions.Select(Line))}"))
                .Order(StringComparer.Ordinal)
        ];
    }

    /// <summary>Функция одной строкой: номер, имя, параметры <c>имя=значение</c>.</summary>
    /// <returns>Строка.</returns>
    internal static string Line(FunctionView function) =>
        string.Join(" ", [$"{function.Number} {function.Name}", .. function.Parameters.Select(p => $"{p.Name}={p.Value}")]);


}
