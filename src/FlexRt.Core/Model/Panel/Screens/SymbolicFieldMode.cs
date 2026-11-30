namespace FlexRt.Model.Panel.Screens;

/// <summary>Режим Symbolic I/O field в TIA.</summary>
public enum SymbolicFieldMode
{
    /// <summary>Ввод.</summary>
    Input,

    /// <summary>Ввод и вывод.</summary>
    InputOutput,

    /// <summary>Вывод.</summary>
    Output,

    /// <summary>Двухпозиционное поле.</summary>
    TwoState
}
