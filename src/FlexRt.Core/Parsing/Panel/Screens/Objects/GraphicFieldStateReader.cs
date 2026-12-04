using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Graphic I/O field в режиме Two states: тег, On value и картинки состояний.</summary>
internal static class GraphicFieldStateReader
{
    /// <summary>Таблица двухпозиционного поля.</summary>
    public const string Table = "VIEW_STATEBUTTO";

    /// <summary>u32 On value от конца ссылок, шаги 07–08.</summary>
    private const int OnValueOffset = 0x20;

    /// <summary>u32 длина блока оформления от его начала.</summary>
    private const int StyleSizeOffset = 0x14;

    /// <summary>Начало блока оформления от конца ссылок.</summary>
    private const int StyleOffset = 0x18;

    /// <summary>Дескриптор картинки выключенного состояния.</summary>
    private const long OffPicture = 0x20000006;

    /// <summary>Дескриптор картинки включённого состояния.</summary>
    private const long OnPicture = 0x20000005;

    /// <summary>Старший бит установлен у последней картинки, шаги 09 и 17–18.</summary>
    private const long LastPicture = 0x80000000;

    /// <summary>Дескриптор u32 и ссылка на картинку.</summary>
    private const int PictureEntrySize = 8;

    /// <summary>Прочитать свойства состояний, сохраняя известные поля при ошибке формата.</summary>
    /// <returns>General с прочитанными свойствами состояний.</returns>
    public static GraphicFieldGeneral Read(FwxDocument doc, TableItem item, long body, IReadOnlyList<VarReference> links,
        GraphicFieldGeneral field, bool hasPictures)
    {
        try
        {
            field = GraphicFieldListReader.ReadTag(doc, links, field);
            Check(item, body + OnValueOffset, 4);
            field = field with { OnValue = doc.Binary.D4(item.Offset + body + OnValueOffset) };
            if (hasPictures)
            {
                var styleEnd = body + StyleOffset + doc.Binary.D4(item.Offset + body + StyleSizeOffset);
                var first = (styleEnd + 3) / 4 * 4;
                var (off, on) = ReadPictures(doc, item, first);
                field = field with { PictureOff = off, PictureOn = on };
            }
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
        }
        return field;
    }

    /// <summary>Прочитать одну или две картинки по дескрипторам состояний.</summary>
    /// <returns>Картинки выключенного и включённого состояния.</returns>
    /// <exception cref="FwxFormatException">Блок картинок или ссылка повреждены.</exception>
    private static (VarReference? Off, VarReference? On) ReadPictures(FwxDocument doc, TableItem item, long offset)
    {
        VarReference? off = null;
        VarReference? on = null;
        for (var index = 0; index < 2; index++, offset += PictureEntrySize)
        {
            Check(item, offset, PictureEntrySize);
            var position = item.Offset + offset;
            var descriptor = doc.Binary.D4(position);
            var picture = ButtonDataReader.Picture(doc, position + 4, Table, "графическое поле", allowDispatch: true);
            switch (descriptor & ~LastPicture)
            {
                case OffPicture when off is null:
                    off = picture;
                    break;
                case OnPicture when on is null:
                    on = picture;
                    break;
                default:
                    throw new FwxFormatException(Table, position, $"дескриптор картинки графического поля 0x{descriptor:X} не разобран");
            }
            if ((descriptor & LastPicture) != 0)
            {
                return (off, on);
            }
        }
        throw new FwxFormatException(Table, item.Offset + offset, "нет последней картинки графического поля");
    }

    /// <summary>Проверить, что свойство помещается в элемент.</summary>
    /// <exception cref="FwxFormatException">Свойство выходит за границы элемента.</exception>
    private static void Check(TableItem item, long offset, int size)
    {
        if (offset > item.Length - size)
        {
            throw new FwxFormatException(Table, item.Offset + offset, "свойство графического поля выходит за границы элемента");
        }
    }
}
