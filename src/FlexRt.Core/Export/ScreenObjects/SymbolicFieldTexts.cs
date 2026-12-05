using FlexRt.Model.Panel.Screens;

namespace FlexRt.Export.ScreenObjects;

/// <summary>Тексты General, Appearance, Events, вкладки Texts и образца холста символического поля.</summary>
public static class SymbolicFieldTexts
{
    /// <summary>Подстановка текста из вложенного списка в шаблоне TEXTCOMPOSER A603A0097.</summary>
    private const string ListPlaceholder = "\eT\u0001\u00ff";

    /// <summary>Обозначение динамической подстановки списка в тексте записи.</summary>
    private const string DynamicText = "[динамический текст]";

    /// <summary>Обозначение непрочитанного свойства оформления.</summary>
    public const string NotRead = "не прочитано";

    /// <summary>Имя пользовательского текстового списка в pdata.fwc не сохраняется.</summary>
    public const string ListNameAbsent = "Нет в файле";

    /// <summary>Вкладка Events символического поля Output: TIA его события в файл не пишет.</summary>
    public const string OutputEventsAbsent = "У поля Output события в файл не попадают";

    /// <summary>Вкладка Events символического поля Two states: TIA его события в файл не пишет.</summary>
    public const string TwoStateEventsAbsent = "У поля Two states события в файл не попадают";

    /// <summary>Название режима в TIA.</summary>
    /// <returns>Имя режима или «?» для неподтверждённого кода.</returns>
    public static string Mode(SymbolicFieldMode? mode) => mode switch
    {
        SymbolicFieldMode.Input => "Input",
        SymbolicFieldMode.InputOutput => "Input/output",
        SymbolicFieldMode.Output => "Output",
        SymbolicFieldMode.TwoState => "Two states",
        _ => "?"
    };

    /// <summary>Стиль рамки; пунктирные варианты в проверенных FWC имеют общий код 3.</summary>
    /// <returns>Название стиля рамки или «не прочитано».</returns>
    public static string EdgeStyle(int? code) => code switch
    {
        1 => "Solid",
        2 => "Double line",
        3 => "Dash / Dot / DashDot / DashDotDot",
        _ => NotRead
    };

    /// <summary>Заливка символического поля: Solid или Transparent (у Input/Input-output в FWC всегда Solid).</summary>
    /// <returns>Название заливки или «не прочитано».</returns>
    public static string FillPattern(ButtonFill? fill) => fill switch
    {
        null => NotRead,
        { Transparent: true } => "Transparent",
        _ => "Solid"
    };

    /// <summary>Текст состояния TwoState на выбранном языке.</summary>
    /// <returns>Строка состояния, пустая подпись или «?» при непрочитанной ссылке.</returns>
    public static string StateText(LanguageStrings strings, int language, int? index, bool read) =>
        !read ? "?" : index is { } value ? strings.Text(language, value) : "";

    /// <summary>Подпись записи на выбранном языке; подстановка Runtime заменяется обозначением.</summary>
    /// <returns>Статическая подпись, шаблон с обозначением подстановки или пустая строка.</returns>
    public static string EntryText(LanguageStrings strings, int language, SymbolTextEntry entry)
    {
        var text = entry.TextIndex is { } index ? strings.Text(language, index) : "";
        return entry.Dynamic
            ? text.Length == 0 ? DynamicText : text.Replace(ListPlaceholder, DynamicText, StringComparison.Ordinal)
            : text;
    }

    /// <summary>Образец текста для холста на выбранном языке: Text off у TwoState или запись для 0 / по умолчанию / первая.</summary>
    /// <returns>Текст для отображения на холсте; записей или языков нет — пустая строка.</returns>
    public static string Sample(SymbolicFieldGeneral field, LanguageStrings strings, int? language)
    {
        if ((LanguageChoice.Kept(strings.Languages, language) ?? LanguageChoice.First(strings.Languages)) is not { } lcid)
        {
            return "";
        }
        if (field.Mode == SymbolicFieldMode.TwoState)
        {
            return field is { StateTextsRead: true, OffTextIndex: { } offIndex } ? strings.Text(lcid, offIndex) : "";
        }
        if (field.Entries is not { Count: > 0 } entries)
        {
            return "";
        }
        var chosen = (!field.ListUsesBitNumbers ? entries.FirstOrDefault(e => e is { From: <= 0, To: >= 0 }) : null)
            ?? entries.FirstOrDefault(e => e.From is null)
            ?? entries[0];
        return EntryText(strings, lcid, chosen);
    }

    /// <summary>
    /// Строки вкладки Texts символического поля: у TwoState — непустые <c>Text OFF</c> и <c>Text ON</c> на всех
    /// языках Runtime, затем у всех режимов — непустой <c>Tooltip</c> (имена Reference как в TIA V21).
    /// </summary>
    /// <returns>Строки таблицы Texts с Reference и значениями в порядке <see cref="LanguageStrings.Languages"/>.</returns>
    public static IReadOnlyList<ObjectTextRow> TextRows(
        SymbolicFieldGeneral field,
        string objectName,
        LanguageStrings strings,
        ScreenObjectTooltips tooltips)
    {
        var rows = new List<ObjectTextRow>();
        if (field is { Mode: SymbolicFieldMode.TwoState, StateTextsRead: true })
        {
            AddStateRow(rows, $"{objectName}\\Text OFF", strings, field.OffTextIndex);
            AddStateRow(rows, $"{objectName}\\Text ON", strings, field.OnTextIndex);
        }
        if (tooltips.TooltipRow(field.Element, objectName) is { } tooltipRow)
        {
            rows.Add(tooltipRow);
        }
        return rows;
    }

    /// <summary>Добавить строку состояния TwoState в таблицу Texts, если текст задан хотя бы на одном языке.</summary>
    private static void AddStateRow(List<ObjectTextRow> rows, string reference, LanguageStrings strings, int? index)
    {
        if (index is { } value && ObjectTextRow.FromStringIndex(reference, strings, value) is { } row)
        {
            rows.Add(row);
        }
    }
}
