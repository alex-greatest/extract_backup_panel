namespace FlexRt.Model.Panel.Screens;

/// <summary>
/// Прочитанные анимации объекта экрана: Appearance (ADAPTDYNATTRIBU → SYMB), условия Visibility и Control enable
/// (VIEW_DARK) и движения (VIEW_MOVE).
/// </summary>
/// <param name="Appearance">Анимация цветов и мигания; ссылки нет — <c>null</c>, сбой — <c>Ranges == null</c>.</param>
/// <param name="Conditions">Условия Visibility и Control enable из обёрток объекта.</param>
/// <param name="Movements">Движения из обёрток объекта, от внутренней к внешней.</param>
public sealed record ScreenObjectAnimations(
    AppearanceAnimation? Appearance,
    IReadOnlyList<FieldCondition> Conditions,
    IReadOnlyList<FieldMovement> Movements)
{
    /// <summary>Пустой набор анимаций для объекта без настроек анимации в файле.</summary>
    public static ScreenObjectAnimations Empty { get; } = new(null, [], []);
}
