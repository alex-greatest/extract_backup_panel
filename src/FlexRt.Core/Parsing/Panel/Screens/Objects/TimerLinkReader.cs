using FlexRt.Binary;
using FlexRt.Model.Panel;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Поиск и проверка прямых ссылок экранных объектов на таблицу <c>TIMER</c> (Flashing, System time).</summary>
internal static class TimerLinkReader
{
    /// <summary>Имя таблицы таймеров в TOC.</summary>
    public const string Table = "TIMER";

    /// <summary>Найти прямую ссылку на TIMER по второму и опциональному первому служебным словам.</summary>
    /// <returns>Таблица TIMER и номер элемента или <c>null</c>, если подходящей ссылки нет.</returns>
    public static (TocEntry Table, int Index)? Find(
        FwxDocument doc,
        TableItem item,
        long body,
        IReadOnlyList<VarReference> links,
        int secondWord,
        int? role = null,
        TocEntry? timerTable = null)
    {
        var timer = timerTable ?? doc.FindTable(Table);
        if (timer is null)
        {
            return null;
        }
        var referencesEnd = item.Offset + body;
        for (var index = 0; index < links.Count; index++)
        {
            var link = links[index];
            var remaining = links.Count - index;
            if (link.Table == timer.Id
                && ReferenceHeader.ReadSecondWord(doc.Binary, referencesEnd, remaining) == secondWord
                && (role is null || ReferenceHeader.ReadRole(doc.Binary, referencesEnd, remaining) == role.Value))
            {
                return (timer, link.Index);
            }
        }
        return null;
    }

    /// <summary>Проверить уже найденную ссылку на элемент TIMER; ошибка формата добавляет предупреждение.</summary>
    /// <returns><c>true</c> при валидной ссылке, <c>false</c> при <c>null</c>, <c>null</c> при повреждённом индексе.</returns>
    public static bool? Validate(FwxDocument doc, (TocEntry Table, int Index)? target, string owner)
    {
        if (target is not { } link)
        {
            return false;
        }
        try
        {
            _ = ElementLink.Item(doc, link.Table, link.Index, owner);
            return true;
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return null;
        }
    }

    /// <summary>Найти и проверить прямую ссылку на TIMER по служебным словам.</summary>
    /// <returns><c>true</c>, <c>false</c> или <c>null</c> с предупреждением при повреждённой ссылке.</returns>
    public static bool? Read(
        FwxDocument doc,
        TableItem item,
        long body,
        IReadOnlyList<VarReference> links,
        string owner,
        int secondWord,
        int? role = null,
        TocEntry? timerTable = null) =>
        Validate(doc, Find(doc, item, body, links, secondWord, role, timerTable), owner);
}
