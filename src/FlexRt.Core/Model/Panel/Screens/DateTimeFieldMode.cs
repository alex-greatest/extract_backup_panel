namespace FlexRt.Model.Panel.Screens;

/// <summary>Режим поля даты и времени TIA (Type → Mode).</summary>
public enum DateTimeFieldMode
{
    /// <summary>Только вывод даты или времени (VIEW_OUT).</summary>
    Output,

    /// <summary>Ввод и вывод даты или времени (VIEW_IN с кодом режима 1).</summary>
    InputOutput
}
