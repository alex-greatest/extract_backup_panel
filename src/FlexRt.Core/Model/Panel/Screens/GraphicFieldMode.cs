namespace FlexRt.Model.Panel.Screens;

/// <summary>Режим Graphic I/O field в TIA.</summary>
public enum GraphicFieldMode
{
    /// <summary>Ввод.</summary>
    Input,

    /// <summary>Ввод и вывод.</summary>
    InputOutput,

    /// <summary>Вывод.</summary>
    Output,

    /// <summary>Два состояния с отдельными картинками.</summary>
    TwoState
}
