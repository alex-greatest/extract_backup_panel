using FlexRt.Binary;
using FlexRt.Model.Panel;
using FlexRt.Model.Panel.Screens;
using FlexRt.Parsing.Panel.Screens.Objects.Fields;

namespace FlexRt.Parsing.Panel.Screens.Objects;

/// <summary>Flashing, Limits и Security у графических полей TP700 Comfort.</summary>
internal static class GraphicFieldRuntimeReader
{
    /// <summary>Стиль окна VIEW_OCX после первых двух слов тела. У VIEW_STATEBUTTO стиль открывает тело.</summary>
    private const int OcxWindowStyleOffset = 0x04;

    /// <summary>Прочитать таймер, цвета пределов и свойства безопасности графического поля.</summary>
    /// <returns>Свойства поля с данными Runtime, доступными в FWC.</returns>
    public static GraphicFieldGeneral Read(FwxDocument doc, TableItem item, long body,
        IReadOnlyList<VarReference> links, GraphicFieldGeneral field, string owner)
    {
        var state = field.Mode == GraphicFieldMode.TwoState;
        var (limits, limitFlash) = FieldLimitsReader.Read(doc, links, owner, includePropertyAdapter: !state);
        var (authorization, authorizationRead) = ScreenObjectSecurityReader.TryReadAuthorization(doc, links);
        var offset = state ? 0 : OcxWindowStyleOffset;
        return field with
        {
            Flashing = ScreenObjectFlashingReader.ReadDirectTimer(doc, item, body, links, owner),
            FlashOnLimit = state ? null : limitFlash,
            Limits = limits,
            Authorization = authorization,
            AuthorizationRead = authorizationRead,
            AllowOperatorControl = ScreenObjectSecurityReader.AllowsOperatorControl(doc.Binary.D4(item.Offset + body + offset))
        };
    }
}
