namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>
/// Общие имена таблиц, смещения и коды типов элементов <c>VIEW_IN</c> и <c>VIEW_OUT</c>,
/// разделяемые парсерами I/O field и Date/time field.
/// </summary>
internal static class ViewFieldLayout
{
    /// <summary>Таблица полей с вводом (Input, Input/output).</summary>
    public const string InTable = "VIEW_IN";

    /// <summary>Таблица полей только вывода (Output; также Text field и Symbolic I/O field с другими кодами типа).</summary>
    public const string OutTable = "VIEW_OUT";

    /// <summary>u32 код типа объекта от конца ссылок.</summary>
    public const int KindOffset = 0x10;

    /// <summary>Код I/O field и Date/time field в VIEW_IN.</summary>
    public const long InKind = 0x5DC000;

    /// <summary>Код I/O field и Date/time field в VIEW_OUT.</summary>
    public const long OutKind = 0x5CC000;

    /// <summary>u32 код формата (Display format) от конца ссылок: 0 String … 6 Date/time.</summary>
    public const int FormatOffset = 0x20;

    /// <summary>u16 слово режима в VIEW_IN от конца ссылок (I/O field: 0 или 0xFFFF; Date/time field: 1).</summary>
    public const int InModeOffset = 0x2c;
}
