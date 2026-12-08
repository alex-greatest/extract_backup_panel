using FlexRt.Export;
using FlexRt.Export.PanelData.Tags;

namespace FlexRt.Ui.Components.Inspector;

/// <summary>Данные тега для секции Process в свойствах и анимациях объекта.</summary>
internal static class TagProcessCells
{
    /// <summary>Найти данные тега HMI на листе «Теги» открытой панели.</summary>
    /// <returns>Тег ПЛК, адрес и тип данных; отсутствующие значения остаются пустыми.</returns>
    public static (ReportCell PlcTag, ReportCell Address, ReportCell DataType) Find(ReportTable? tags, string? tag)
    {
        if (tags is null || string.IsNullOrEmpty(tag))
        {
            return ("", "", "");
        }
        var columns = tags.Columns.ToList();
        var name = columns.IndexOf(TagsTable.NameColumn);
        if (name < 0 || tags.Rows.FirstOrDefault(cells => cells[name].Display == tag) is not { } row)
        {
            return ("", "", "");
        }
        return (Cell(row, columns.IndexOf(TagsTable.PlcTagColumn)),
            Cell(row, columns.IndexOf(TagsTable.AddressColumn)),
            Cell(row, columns.IndexOf(TagsTable.DataTypeColumn)));
    }

    /// <summary>Отформатировать имя тега или отметку о неразобранной таблице связи.</summary>
    /// <returns>Имя тега, <c>? (таблица N)</c> или пустая строка.</returns>
    public static string FormatTag(string? tag, string? via) =>
        tag ?? (via is { } source ? $"? ({source})" : "");

    /// <summary>Прочитать ячейку, если строка и колонка найдены.</summary>
    /// <returns>Значение ячейки или пустая строка.</returns>
    private static ReportCell Cell(ReportCell[] row, int index) => index >= 0 ? row[index] : "";
}
