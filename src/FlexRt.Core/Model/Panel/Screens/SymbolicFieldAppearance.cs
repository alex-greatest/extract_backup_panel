namespace FlexRt.Model.Panel.Screens;

/// <summary>Оформление символического поля из таблиц стилей FWC: рамка, текст, заливка и шрифты.</summary>
/// <param name="Border">Рамка из PS_BorderedShap или подблока 0x0000 в PS_Combo; не прочитана — null.</param>
/// <param name="Text">Цвет, выравнивание, ориентация и отступы текста из PS_Text; не прочитаны — null.</param>
/// <param name="Fill">Цвет и прозрачность заливки из PS_Fill_Color; не прочитаны — null.</param>
/// <param name="Fonts">Шрифты по языкам Runtime из FONT; не прочитаны — пустой список.</param>
public sealed record SymbolicFieldAppearance(
    BorderStyle? Border,
    TextStyle? Text,
    ButtonFill? Fill,
    IReadOnlyList<LanguageFont> Fonts);
