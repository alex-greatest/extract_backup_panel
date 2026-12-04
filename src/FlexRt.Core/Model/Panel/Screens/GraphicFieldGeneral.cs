namespace FlexRt.Model.Panel.Screens;

/// <summary>General графического поля: тег, режим и содержимое списка или двух состояний.</summary>
public sealed record GraphicFieldGeneral(VarReference Element, GraphicFieldMode Mode)
{
    /// <summary>Имя управляющего тега.</summary>
    public string? Tag { get; init; }

    /// <summary>Связь с тегом есть, но имя не прочитано.</summary>
    public string? TagVia { get; init; }

    /// <summary>Номер выбранного бита, если он хранится в записи списка.</summary>
    public int? BitNumber { get; init; }

    /// <summary>Есть ссылка на Graphic list.</summary>
    public bool HasList { get; init; }

    /// <summary>Записи Graphic list или null, если формат списка не разобран.</summary>
    public IReadOnlyList<GraphicListEntry>? Entries { get; init; }

    /// <summary>Ключи Graphic list — номера битов вместо диапазонов.</summary>
    public bool ListUsesBitNumbers { get; init; }

    /// <summary>Значение включённого состояния в режиме Two states.</summary>
    public long? OnValue { get; init; }

    /// <summary>Картинка выключенного состояния.</summary>
    public VarReference? PictureOff { get; init; }

    /// <summary>Картинка включённого состояния.</summary>
    public VarReference? PictureOn { get; init; }

    /// <summary>Растягивание графики в Runtime. Null — значение не прочитано. FitToLargest в записи FWC отсутствует.</summary>
    public bool? StretchPicture { get; init; }
}
