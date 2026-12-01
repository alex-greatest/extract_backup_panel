using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Parsing.Panel.Screens.Styles;

/// <summary>
/// Элемент PS_BorderedShap (64 байта): рамка и углы объекта. Сверено с TIA на шаговых копиях
/// <c>data/real/steps-iofield/</c> 17–21 (Project1, V21): каждое поле меняется одно со своим свойством.
/// </summary>
internal static class BorderStyleReader
{
    /// <summary>Имя таблицы.</summary>
    public const string Table = "PS_BorderedShap";

    /// <summary>Начало полезной нагрузки рамки в PS_BorderedShap (+0x00 — u16 EdgeStyle: 1 Solid, 2 Double line, 3 пунктир).</summary>
    private const int PayloadOffset = 0x14;

    /// <summary>u16 ширина рамки относительно начала полезной нагрузки рамки.</summary>
    private const int WidthOffset = 0x02;

    /// <summary>R, G, B цвета рамки относительно начала полезной нагрузки рамки.</summary>
    private const int ColorOffset = 0x04;

    /// <summary>R, G, B цвета фона рамки относительно начала полезной нагрузки рамки.</summary>
    private const int BackColorOffset = 0x08;

    /// <summary>Четыре u16 радиуса углов относительно начала полезной нагрузки рамки; читается первый.</summary>
    private const int CornerRadiusOffset = 0x0c;

    /// <summary>Наименьшая длина полезной нагрузки рамки: от стиля до конца первого радиуса.</summary>
    public const int PayloadMinLength = CornerRadiusOffset + 2;

    /// <summary>Наименьшая длина элемента PS_BorderedShap: до конца первого радиуса.</summary>
    private const int MinLength = PayloadOffset + PayloadMinLength;

    /// <summary>Прочитать рамку по ссылке из элемента объекта.</summary>
    /// <param name="doc">Документ панели.</param>
    /// <param name="table">Таблица (Id из ссылки, имя — Table).</param>
    /// <param name="index">Номер элемента из ссылки, с нуля.</param>
    /// <param name="owner">Чья ссылка — для сообщения.</param>
    /// <returns>Рамка и углы.</returns>
    /// <exception cref="FwxFormatException">Ссылка за последним элементом, элемент вне таблицы или короче.</exception>
    public static BorderStyle Read(FwxDocument doc, TocEntry table, int index, string owner)
    {
        var item = StyleElement.Item(doc, table, index, MinLength, owner);
        return ReadPayload(doc.Binary, item.Offset + PayloadOffset);
    }

    /// <summary>Прочитать рамку из полезной нагрузки подблока 0x0000 (PS_BorderedShap и PS_Combo).</summary>
    /// <param name="b">Бинарные данные файла панели.</param>
    /// <param name="offset">Абсолютное смещение поля EdgeStyle; буфер должен вмещать <see cref="PayloadMinLength"/> байт.</param>
    /// <returns>Рамка и углы.</returns>
    public static BorderStyle ReadPayload(FwxBinary b, long offset) => new(
        b.D2(offset),
        b.D2(offset + WidthOffset),
        StyleElement.Rgb(b, offset + ColorOffset),
        StyleElement.Rgb(b, offset + BackColorOffset),
        b.D2(offset + CornerRadiusOffset));
}
