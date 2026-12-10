namespace FlexRt.Model.Panel.Screens;

/// <summary>
/// Свойства General, Appearance и Layout поля даты и времени (Date/time field): режим, отображение даты и времени,
/// длинный формат, системное время, тег процесса, оформление и отступы из таблиц стилей.
/// </summary>
/// <param name="Element">Элемент объекта: Id таблицы и номер элемента.</param>
/// <param name="Mode">Режим (Type → Mode): Output или Input/output.</param>
/// <param name="ShowDate">Отображение даты (Field → Show date).</param>
/// <param name="ShowTime">Отображение времени (Field → Show time).</param>
/// <param name="LongFormat">Длинный формат даты и времени (Format → Long date/time format).</param>
/// <param name="SystemTime">
/// Отображение системного времени (Format → System time): <c>true</c> при проверенной ссылке
/// <c>TIMER (0, 0x37)</c>, <c>false</c> при отсутствии ссылки, <c>null</c> при повреждённой ссылке.
/// </param>
public sealed record DateTimeFieldGeneral(
    VarReference Element,
    DateTimeFieldMode Mode,
    bool ShowDate,
    bool ShowTime,
    bool LongFormat,
    bool? SystemTime)
{
    /// <summary>Имя управляющего тега при снятом System time.</summary>
    public string? Tag { get; init; }

    /// <summary>Связь с тегом есть, но имя не прочитано.</summary>
    public string? TagVia { get; init; }

    /// <summary>Оформление поля из таблиц стилей FWC (рамка, текст, заливка, шрифты); не прочитано — null.</summary>
    public FieldAppearance? Appearance { get; init; }
}
