using UnityEngine;

/// <summary>
/// References shared by the active mode and its layer builders.
/// Core references are populated by GameSceneSetup before Apply runs;
/// mode-specific references are populated by ModeLayerBuilder.
/// </summary>
public sealed class GameModeContext
{
    // Core scene objects (owned by GameCore).
    public GridBoardManager MainBoard;
    public GridDragController DragController;
    public Camera MainCamera;
    public float StartingZoomCells;
    public BoardCameraController CameraController;
    public GridCellHighlighter Highlighter;
    // Mode-scene roots (owned by the currently loaded additive mode scene).
    public Transform WorldRoot;
    public Transform CanvasTransform;

    // Mode-specific objects (null when the mode does not create them).
    public GridBoardManager MiniBoard;
    public TileRackUI Rack;
    public MiniBoardWindow MiniWindow;

    // Instantiated Phase 3B prefab roots.
    public GameObject PlayLayerRoot;
    public Transform PlayLayerCanvasRoot;
    public GameObject BuildLayerRoot;
    public GameObject DevLayerRoot;
    public GameObject CommonUIRoot;

    public int MainBoardLayerIndex;
    public int MiniBoardLayerIndex;
}
