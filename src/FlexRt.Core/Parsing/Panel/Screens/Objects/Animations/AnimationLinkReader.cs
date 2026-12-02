using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Screens.Objects.Animations;

/// <summary>Таблица цели существующей ссылки анимации; отсутствующая таблица не означает отсутствие связи.</summary>
internal static class AnimationLinkReader
{
    /// <summary>Найти таблицу цели; смещение указывает на повреждённую ссылку в таблице источника.</summary>
    /// <returns>Таблица цели.</returns>
    /// <exception cref="FwxFormatException">Id таблицы отсутствует в TOC.</exception>
    public static TocEntry Table(FwxDocument doc, VarReference link, string source, long offset) =>
        doc.FindTable(link.Table)
        ?? throw new FwxFormatException(source, offset, $"таблица цели ссылки Id 0x{link.Table:X} отсутствует в TOC");

    /// <summary>Найти таблицу цели и проверить границы элемента, если ссылка ведёт на VAR, VARLIST или ARRAYELEMENT.</summary>
    /// <returns>Таблица цели ссылки.</returns>
    /// <exception cref="FwxFormatException">Таблица отсутствует в TOC либо элемент тега выходит за таблицу.</exception>
    public static TocEntry CheckTagTarget(FwxDocument doc, VarReference link, string source, long offset)
    {
        var table = Table(doc, link, source, offset);
        if (IoFieldTagReader.IsTagTable(table.Name))
        {
            ElementLink.Item(doc, table, link.Index);
        }
        return table;
    }
}
