using FlexRt.Model.Panel;

namespace FlexRt.Export.ScreenObjects;

/// <summary>
/// Подсказки полей и кнопок: пары INFO_HANDLER с элементом объекта.
/// Для вкладки Texts подтверждены также кнопки VIEW_STATEBUTTO (Project1, V21).
/// </summary>
public sealed class ScreenObjectTooltips
{
    /// <summary>Номер строки подсказки и доступность в Properties по элементу объекта.</summary>
    private readonly Dictionary<VarReference, (int TextIndex, bool InProperties)> _tooltips;

    /// <summary>Строки языков панели.</summary>
    private readonly LanguageStrings _strings;

    /// <summary>Собрать подсказки полей и кнопок; у объекта с несколькими парами берётся первая.</summary>
    public ScreenObjectTooltips(FwxDocument doc)
    {
        var propertyOwners = doc.IoFields.Select(f => f.Element)
            .Concat(doc.SymbolicFields.Select(f => f.Element))
            .Concat(doc.GraphicFields.Select(f => f.Element))
            .Concat(doc.DateTimeFields.Select(f => f.Element))
            .Concat(doc.ScreenObjects.Where(o => o.Table == "VIEW_BUTTONS").Select(o => o.Element))
            .ToHashSet();
        var buttonOwners = doc.Buttons.Select(button => button.Element).ToHashSet();
        _tooltips = [];
        foreach (var text in doc.InfoTexts)
        {
            var inProperties = propertyOwners.Contains(text.Owner);
            if (inProperties || buttonOwners.Contains(text.Owner))
            {
                _tooltips.TryAdd(text.Owner, (text.TextIndex, inProperties));
            }
        }
        _strings = LanguageStrings.Of(doc);
    }

    /// <summary>Подсказка объекта на всех языках Runtime в порядке STRINGSTORE, без изменения текста.</summary>
    /// <returns>Язык и текст; пары INFO_HANDLER нет или строки на языке нет — текст пустой.</returns>
    public IReadOnlyList<(int Language, string Text)> Texts(VarReference owner) =>
        [.. _strings.Languages.Select(language => (language, Text(owner, language)))];

    /// <summary>Строка Tooltip объекта для вкладки Texts на всех языках Runtime; пустая подсказка возвращает <c>null</c>.</summary>
    /// <returns>Строка <c>ObjectName\Tooltip</c> или <c>null</c>, если подсказка пуста на всех языках.</returns>
    public ObjectTextRow? TooltipRow(VarReference owner, string objectName) =>
        _tooltips.TryGetValue(owner, out var tooltip)
            ? ObjectTextRow.FromStringIndex($"{objectName}\\Tooltip", _strings, tooltip.TextIndex)
            : null;

    /// <summary>
    /// Текст подсказки объекта как есть. Язык не выбран («Все языки») или такого языка в панели нет — первый язык панели, как у
    /// Tooltip экрана.
    /// </summary>
    /// <param name="owner">Элемент объекта.</param>
    /// <param name="language">LCID выбранного языка или <c>null</c>.</param>
    /// <returns>Текст; подсказки нет или нет строки на языке — пусто.</returns>
    public string Text(VarReference owner, int? language)
    {
        if (!_tooltips.TryGetValue(owner, out var tooltip) || !tooltip.InProperties || _strings.Languages is [])
        {
            return "";
        }
        return _strings.Text(LanguageChoice.Kept(_strings.Languages, language) ?? _strings.Languages[0], tooltip.TextIndex);
    }
}
