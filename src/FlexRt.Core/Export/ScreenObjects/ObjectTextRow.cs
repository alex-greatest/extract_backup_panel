namespace FlexRt.Export.ScreenObjects;

/// <summary>Строка вкладки Texts объекта экрана: ссылка Reference и значения на всех языках Runtime.</summary>
/// <param name="Reference">Ссылка вида <c>ObjectName\Tooltip</c>, <c>ObjectName\Text OFF</c> или <c>ObjectName\Text ON</c>.</param>
/// <param name="Values">Значения на всех языках Runtime в порядке STRINGSTORE.</param>
public sealed record ObjectTextRow(string Reference, IReadOnlyList<string> Values)
{
    /// <summary>Собрать значения строки STRINGSTORE по языкам панели.</summary>
    /// <returns>Строка для вкладки Texts, если на каком-либо языке есть текст.</returns>
    internal static ObjectTextRow? FromStringIndex(string reference, LanguageStrings strings, int index)
    {
        var values = strings.Languages.Select(language => strings.Text(language, index)).ToArray();
        return values.Any(text => text.Length > 0) ? new ObjectTextRow(reference, values) : null;
    }

    /// <summary>Добавить непустые подписи состояний в порядке Text OFF, Text ON.</summary>
    internal static void AddStateCaptions(
        List<ObjectTextRow> rows, string objectName, LanguageStrings strings, int? offIndex, int? onIndex)
    {
        AddStateCaption(rows, $"{objectName}\\Text OFF", strings, offIndex);
        AddStateCaption(rows, $"{objectName}\\Text ON", strings, onIndex);
    }

    /// <summary>Добавить подпись, если она задана хотя бы на одном языке Runtime.</summary>
    private static void AddStateCaption(List<ObjectTextRow> rows, string reference, LanguageStrings strings, int? index)
    {
        if (index is { } value && FromStringIndex(reference, strings, value) is { } row)
        {
            rows.Add(row);
        }
    }
}
