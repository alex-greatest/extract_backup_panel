using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;

namespace FlexRt.Parsing.Panel.Screens.Objects.Fields;

/// <summary>Чтение свойств режима TwoState (VIEW_STATEBUTTO): OnValue, оформление и подписи состояний.</summary>
internal static class SymbolicFieldStateReader
{
    /// <summary>Таблица двухпозиционных символических полей.</summary>
    public const string Table = "VIEW_STATEBUTTO";

    /// <summary>u32 OnValue у TwoState (шаг 15).</summary>
    private const int OnValueOffset = 0x20;

    /// <summary>u32 длина блока оформления от начала блока.</summary>
    private const int StyleSizeOffset = 0x14;

    /// <summary>Начало блока оформления.</summary>
    private const int StyleOffset = 0x18;

    /// <summary>Метка после блока оформления TwoState; за ней ссылка FONT и подписи.</summary>
    private const long StyleMark = 0x1ffffe00;

    /// <summary>От метки после оформления до дескрипторов Text off и Text on и их индексов.</summary>
    private const int TextOffset = 0x08;

    /// <summary>Длина блока дескрипторов и индексов Text off и Text on (четыре u32).</summary>
    private const int TextBlockSize = 0x10;

    /// <summary>Дескриптор Text off в TwoState.</summary>
    private const long OffTextDescriptor = 4;

    /// <summary>Дескриптор Text on в TwoState.</summary>
    private const long OnTextDescriptor = 0x80000003;

    /// <summary>Прочитать OnValue, оформление и подписи выключенного и включённого состояния.</summary>
    /// <returns>Поле режима TwoState; повреждённые части пропускаются с предупреждением.</returns>
    public static SymbolicFieldGeneral Read(FwxDocument doc, TocEntry table, TableItem item, long body, SymbolicFieldGeneral field)
    {
        var styled = field with { Appearance = SymbolicFieldAppearanceReader.ReadState(doc, table, item, body) };
        var p = item.Offset + body;
        if (body + OnValueOffset + 4 <= item.Length)
        {
            return ReadTexts(doc, item, body, styled with { OnValue = doc.Binary.D4(p + OnValueOffset) });
        }
        doc.Warnings.Add(new FwxFormatException(Table, p + OnValueOffset,
            "On value выходит за границы записи символического поля").Message);
        return styled;
    }

    /// <summary>Прочитать подписи выключенного и включённого состояния TwoState после блока оформления.</summary>
    /// <returns>Поле с подписями или прежними значениями при их отсутствии или ошибке.</returns>
    private static SymbolicFieldGeneral ReadTexts(FwxDocument doc, TableItem item, long body, SymbolicFieldGeneral field)
    {
        var b = doc.Binary;
        var p = item.Offset + body;
        var styleEnd = body + StyleOffset + b.D4(p + StyleSizeOffset);
        if (styleEnd > item.Length)
        {
            doc.Warnings.Add(new FwxFormatException(Table, p + StyleSizeOffset,
                "блок оформления выходит за границы записи символического поля").Message);
            return field;
        }
        var mark = (styleEnd + 3) / 4 * 4;
        if (mark + 4 > item.Length || b.D4(item.Offset + mark) != StyleMark)
        {
            return field;
        }
        var text = item.Offset + mark + TextOffset;
        if (mark + TextOffset + TextBlockSize > item.Length)
        {
            doc.Warnings.Add(new FwxFormatException(Table, item.Offset + mark,
                "подписи состояний выходят за границы записи символического поля").Message);
            return field;
        }
        if (b.D4(text) != OffTextDescriptor || b.D4(text + 0x08) != OnTextDescriptor)
        {
            return field;
        }
        try
        {
            return field with
            {
                OffTextIndex = SymbolTextReader.ReadIndex(doc, text + 0x04, Table),
                OnTextIndex = SymbolTextReader.ReadIndex(doc, text + 0x0c, Table),
                StateTextsRead = true
            };
        }
        catch (FwxFormatException error)
        {
            doc.Warnings.Add(error.Message);
            return field;
        }
    }
}
