namespace FlexRt.Model.Panel.Screens;

/// <summary>Свойства General символического поля.</summary>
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
}
