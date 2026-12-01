using FlexRt.Model.Panel.Screens;

namespace FlexRt.Ui.Panel.Screens;

/// <summary>Геометрия и режим обрезки текстовой области внутри рамки объекта экрана.</summary>
/// <param name="Bounds">Размер объекта на панели.</param>
/// <param name="Border">Ширина рамки с левой, верхней и нижней сторон в пикселях.</param>
/// <param name="RightInset">Отступ от правого края объекта (рамка и при наличии стрелка списка).</param>
/// <param name="ClipHorizontal">Обрезать горизонтальный текст по Margins через clip-path.</param>
internal readonly record struct ScreenTextBox(ScreenRect Bounds, int Border, int RightInset, bool ClipHorizontal = false);
