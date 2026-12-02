using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Parsing.Panel.Screens.Objects.Animations;

/// <summary>Ссылки движения VIEW_MOVE: VAR/VARLIST/ARRAYELEMENT для Direct либо VIEW_MOVE_ADAPT для движения по диапазону.</summary>
internal static class FieldMovementReader
{
    /// <summary>Таблица адаптера движения по диапазону.</summary>
    private const string AdapterTable = "VIEW_MOVE_ADAPT";

    /// <summary>Второе служебное слово ссылки X в VIEW_MOVE; для Y — 0x1a (опыты 14–17).</summary>
    private const int XAxis = 0x19;

    /// <summary>Второе служебное слово ссылки Y в VIEW_MOVE.</summary>
    private const int YAxis = 0x1a;

    /// <summary>Размер тела VIEW_MOVE_ADAPT: два u32, две f64, четыре i16 координат.</summary>
    private const int BodySize = 0x20;

    /// <summary>Смещение первой ссылки в заголовке элемента.</summary>
    private const int ReferencesOffset = 0x08;

    /// <summary>Размер одной ссылки в заголовке элемента.</summary>
    private const long LinkSize = 8;

    /// <summary>Смещение второго служебного слова внутри 8-байтной ссылки.</summary>
    private const int SecondWordOffset = 0x06;

    /// <summary>Отображаемое имя тега, если его не удалось прочитать.</summary>
    private const string UnknownTag = "?";

    /// <summary>Первое слово u32 тела VIEW_MOVE_ADAPT (наблюдение: всегда 2 на всех проверенных движениях).</summary>
    private const long AdaptedKind = 2;

    /// <summary>Прочитать движение; обычная группа возвращает null, повреждённая ссылка движения — непрочитанное движение.</summary>
    /// <returns>Настройки движения; сбой — IsRead false и предупреждение.</returns>
    public static FieldMovement? Read(FwxDocument doc, TableItem wrapper, IReadOnlyList<VarReference> links)
    {
        try
        {
            return ReadCore(doc, wrapper, links);
        }
        catch (FwxFormatException e)
        {
            doc.Warnings.Add($"{e.Message} (движение поля не прочитано)");
            return new FieldMovement(false, null, null, null, null, null, null, null, null, false);
        }
    }

    /// <summary>Разобрать ссылки осей X/Y или адаптер движения по диапазону без перехвата ошибок формата.</summary>
    /// <returns>Настройки движения либо <c>null</c>, если в группе нет ссылок движения.</returns>
    /// <exception cref="FwxFormatException">Ссылка или элемент адаптера не сходится.</exception>
    private static FieldMovement? ReadCore(FwxDocument doc, TableItem wrapper, IReadOnlyList<VarReference> links)
    {
        (TocEntry Table, TableItem Item)? adapter = null;
        VarReference? xAxis = null;
        VarReference? yAxis = null;
        for (var i = 0; i < links.Count; i++)
        {
            var offset = wrapper.Offset + ReferencesOffset + i * LinkSize;
            var axis = doc.Binary.D2(offset + SecondWordOffset);
            if (links[i].Table == 0 || axis is not (XAxis or YAxis))
            {
                continue;
            }
            var table = AnimationLinkReader.CheckTagTarget(doc, links[i], ObjectWrapperReader.MoveTable, offset);
            if (table.Name == AdapterTable)
            {
                adapter ??= (table, ElementLink.Item(doc, table, links[i].Index));
            }
            else if (IoFieldTagReader.IsTagTable(table.Name))
            {
                if (axis == XAxis)
                {
                    xAxis ??= links[i];
                }
                else
                {
                    yAxis ??= links[i];
                }
            }
        }
        if (adapter is { } adapted)
        {
            return Adapted(doc, adapted.Table, adapted.Item);
        }
        if (xAxis is null && yAxis is null)
        {
            return null;
        }
        return new FieldMovement(true,
            xAxis is { } x ? TagName(doc, x) : null,
            yAxis is { } y ? TagName(doc, y) : null,
            null, null, null, null, null, null);
    }

    /// <summary>Движение по диапазону: два f64 с +0x08 и координаты с +0x18 от конца ссылок.</summary>
    /// <returns>Диапазон, тег и точки движения.</returns>
    /// <exception cref="FwxFormatException">Элемент адаптера не сходится.</exception>
    private static FieldMovement Adapted(FwxDocument doc, TocEntry table, TableItem item)
    {
        var b = doc.Binary;
        var (end, links) = ReferenceHeader.Read(b, item, table.Name);
        if (links.Count == 0 || end + BodySize > item.Length || b.D4(item.Offset + end) != AdaptedKind)
        {
            throw new FwxFormatException(table.Name, item.Offset, $"запись {item.Index + 1}: движение по диапазону не разобрано");
        }
        var p = item.Offset + end;
        AnimationLinkReader.CheckTagTarget(doc, links[0], table.Name, item.Offset + ReferencesOffset);
        return new FieldMovement(false, TagName(doc, links[0]), null, b.F64(p + 0x08), b.F64(p + 0x10),
            (short)b.D2(p + 0x18), (short)b.D2(p + 0x1a), (short)b.D2(p + 0x1c), (short)b.D2(p + 0x1e));
    }

    /// <summary>Прочитать имя тега по одиночной ссылке; не определено — <see cref="UnknownTag"/>.</summary>
    /// <returns>Имя тега либо <c>?</c>.</returns>
    private static string TagName(FwxDocument doc, VarReference link) => IoFieldTagReader.ReadSingle(doc, link).Name ?? UnknownTag;
}
