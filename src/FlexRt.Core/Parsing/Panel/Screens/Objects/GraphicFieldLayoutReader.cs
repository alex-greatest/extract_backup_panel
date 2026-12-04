using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Buttons;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Признак растягивания Graphic I/O field из подтверждённого потока.</summary>
internal static class GraphicFieldLayoutReader
{
    /// <summary>AutoSizing u32 у Two states: 0 — исходный размер, 1 — растягивание, как у Button.</summary>
    private const int StateAutoSizingOffset = 0x28;

    /// <summary>AutoSizing u16 у Input, Input/output и Output: 0 — исходный размер, 0xffff — растягивание.</summary>
    private const int OcxAutoSizingOffset = 0x30;

    /// <summary>
    /// Прочитать AutoSizing из известного потока. TIA V21, TP700 Comfort, steps-graphic-layout, шаги 00–03:
    /// изменение FitToLargest сохранило записи полей при тех же размерах. Для Two states пары компиляций
    /// из редактора (editor/adjust и none, largest и stretch) различались только GUID в заголовке FWC.
    /// </summary>
    /// <returns>Растягивание графики, либо null с предупреждением при повреждении поля.</returns>
    public static bool? ReadStretch(FwxDocument doc, TocEntry table, TableItem item, long body, GraphicFieldMode mode) =>
        ButtonDataReader.ReadValue<bool?>(doc, () =>
        {
            var state = mode == GraphicFieldMode.TwoState;
            var offset = body + (state ? StateAutoSizingOffset : OcxAutoSizingOffset);
            var position = item.Offset + offset;
            if (offset > item.Length - (state ? 4 : 2))
            {
                throw new FwxFormatException(table.Name, position, "AutoSizing графического поля выходит за границы элемента");
            }
            var code = state ? doc.Binary.D4(position) : doc.Binary.D2(position);
            return code switch
            {
                0 => false,
                1 when state => true,
                0xffff when !state => true,
                _ => throw new FwxFormatException(table.Name, position, $"код AutoSizing графического поля 0x{code:X} не разобран")
            };
        }, null);
}
