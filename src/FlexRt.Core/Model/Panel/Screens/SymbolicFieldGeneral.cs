namespace FlexRt.Model.Panel.Screens;

/// <summary>Свойства General, Appearance, Layout, Flashing, Limits, Security и Events символического поля.</summary>
/// <param name="Element">Ссылка на элемент объекта.</param>
/// <param name="Mode">Режим, если распознан.</param>
/// <param name="Tag">Имя тега поля.</param>
/// <param name="TagUnread">Связь с тегом есть, имя тега не прочитано.</param>
/// <param name="BitNumber">Номер бита, если прочитан.</param>
/// <param name="VisibleEntries">Число видимых записей, если прочитано.</param>
/// <param name="HasTextList">В файле есть список или ссылка на него.</param>
/// <param name="Entries">Прочитанные записи списка или null.</param>
public sealed record SymbolicFieldGeneral(
    VarReference Element,
    SymbolicFieldMode? Mode,
    string? Tag,
    bool TagUnread,
    int? BitNumber,
    int? VisibleEntries,
    bool HasTextList,
    IReadOnlyList<SymbolTextEntry>? Entries)
{
    /// <summary>Номер строки выключенного состояния в TwoState.</summary>
    public int? OffTextIndex { get; init; }

    /// <summary>Номер строки включённого состояния в TwoState.</summary>
    public int? OnTextIndex { get; init; }

    /// <summary>Ссылки на подписи TwoState прочитаны, включая пустые.</summary>
    public bool StateTextsRead { get; init; }

    /// <summary>Значение включённого состояния в TwoState.</summary>
    public long? OnValue { get; init; }

    /// <summary>Записи списка сопоставлены номерам битов тега.</summary>
    public bool ListUsesBitNumbers { get; init; }

    /// <summary>Оформление поля: рамка, текст, заливка и шрифты по языкам; не прочитано — null.</summary>
    public SymbolicFieldAppearance? Appearance { get; init; }

    /// <summary>Разрешено ли управление оператору; неизвестно — null.</summary>
    public bool? AllowOperatorControl { get; init; }

    /// <summary>Номер права Authorization; ссылки на право нет — null.</summary>
    public long? Authorization { get; init; }

    /// <summary>Ссылки на Authorization проверены, в том числе когда ссылки на право нет.</summary>
    public bool AuthorizationRead { get; init; }

    /// <summary>Flashing Standard; не прочитано — null.</summary>
    public bool? Flashing { get; init; }

    /// <summary>Цвета Limits (из ADAPTVALUECHANG / ADAPTPROPERTY или SYMB при мигании по пределам); в файле нет — null.</summary>
    public LimitColors? Limits { get; init; }

    /// <summary>Flash on limit violation (Flashing); без Range у тега в файле нет.</summary>
    public LimitFlashing FlashOnLimit { get; init; } = LimitFlashing.NotInFile;

    /// <summary>События символического поля (Input и Input/output); у Output и TwoState в файл не попадают — null.</summary>
    public IReadOnlyList<ObjectEvent>? Events { get; init; }

    /// <summary>Показывать кнопку выпадающего списка (Layout → Button for selection list у VIEW_COMBOBOX); у Output и TwoState — null.</summary>
    public bool? ShowDropDownButton { get; init; }
}
