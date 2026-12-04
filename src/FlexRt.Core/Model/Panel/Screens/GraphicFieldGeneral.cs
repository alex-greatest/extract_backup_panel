namespace FlexRt.Model.Panel.Screens;

/// <summary>Свойства графического поля, включая содержимое списка или двух состояний.</summary>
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

    /// <summary>Оформление графического поля из FWC.</summary>
    public GraphicFieldAppearance? Appearance { get; init; }

    /// <summary>Растягивание графики в Runtime. Null — значение не прочитано. FitToLargest в записи FWC отсутствует.</summary>
    public bool? StretchPicture { get; init; }

    /// <summary>Режим мигания Standard или Disabled. Null — значение не прочитано.</summary>
    public bool? Flashing { get; init; }

    /// <summary>Состояние флажка мигания при нарушении предела, если он доступен в режиме поля.</summary>
    public LimitFlashing? FlashOnLimit { get; init; }

    /// <summary>Цвета нарушения верхнего и нижнего пределов, если они сохранены в FWC.</summary>
    public LimitColors? Limits { get; init; }

    /// <summary>Номер права Authorization. Null — номер не прочитан или право не задано.</summary>
    public long? Authorization { get; init; }

    /// <summary>Проверена ли ссылка на право без ошибки формата.</summary>
    public bool AuthorizationRead { get; init; }

    /// <summary>Разрешено ли управление оператору. Null — значение не прочитано.</summary>
    public bool? AllowOperatorControl { get; init; }

    /// <summary>События графического поля в режимах ввода. Null — режим без событий.</summary>
    public IReadOnlyList<ObjectEvent>? Events { get; init; }
}
