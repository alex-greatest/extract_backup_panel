namespace FlexRt.Model.Panel.Screens;

/// <summary>Диапазон значений и номер строки подписи в STRINGSTORE. У записи по умолчанию границ нет.</summary>
/// <param name="From">Нижняя граница диапазона или номер бита.</param>
/// <param name="To">Верхняя граница диапазона.</param>
/// <param name="TextIndex">Индекс готовой строки или шаблона динамического текста.</param>
/// <param name="Dynamic">Текст содержит подстановку значения в Runtime.</param>
public sealed record SymbolTextEntry(long? From, long? To, int? TextIndex, bool Dynamic = false);
