using FlexRt.Model.Panel.Screens;

namespace FlexRt.Export.ScreenObjects;

/// <summary>Тексты General символического поля для панели свойств: режим, подписи состояний и записей списка.</summary>
public static class SymbolicFieldTexts
{
    /// <summary>Подстановка текста из вложенного списка в шаблоне TEXTCOMPOSER A603A0097.</summary>
    private const string ListPlaceholder = "\eT\u0001\u00ff";

    /// <summary>Обозначение динамической подстановки списка в тексте записи.</summary>
    private const string DynamicText = "[динамический текст]";

    /// <summary>Имя пользовательского текстового списка в pdata.fwc не сохраняется.</summary>
    public const string ListNameAbsent = "Нет в файле";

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
}
