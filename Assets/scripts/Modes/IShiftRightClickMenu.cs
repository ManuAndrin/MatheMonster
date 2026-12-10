using UnityEngine;

/// <summary>
/// Contract for a menu that can be opened at a board cell. BaseMenuUI provides
/// the shared lifecycle; the mode-specific subclasses provide their contents.
/// </summary>
public interface IShiftRightClickMenu
{
    bool IsOpen { get; }
    void OpenAt(GridBoardManager targetBoard, Vector2Int cell);
    void Close();
}
