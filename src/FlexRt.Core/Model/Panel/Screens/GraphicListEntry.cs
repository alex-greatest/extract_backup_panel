namespace FlexRt.Model.Panel.Screens;

/// <summary>Диапазон значений, номер бита или запись по умолчанию в Graphic list.</summary>
/// <param name="From">Нижняя граница или номер бита, null для записи по умолчанию.</param>
/// <param name="To">Верхняя граница, null для номера бита и записи по умолчанию.</param>
/// <param name="Picture">Ссылка на картинку значения, null при повреждённой ссылке.</param>
public sealed record GraphicListEntry(long? From, long? To, VarReference? Picture);
