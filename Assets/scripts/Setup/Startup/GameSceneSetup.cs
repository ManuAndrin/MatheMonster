using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class GameSceneSetup : MonoBehaviour
{
    [Tooltip("If true, builds the game in Awake. Set this in the GameCore scene. " +
             "Leave false only if you're driving BuildGame() manually from a " +
             "menu for a special case.")]
    public bool AutoStart = true;

    [Header("Camera Zoom (Grid Cells)")]
    [Min(1f)]
    [Tooltip("Smallest vertical view, measured in grid cells.")]
    public float ZoomInLimitCells = 5f;

    [Min(1f)]
    [Tooltip("Initial vertical view, measured in grid cells.")]
    public float StartingZoomCells = 10f;

    [Min(1f)]
    [Tooltip("Largest vertical view, measured in grid cells.")]
    public float ZoomOutLimitCells = 50f;

    [Header("Grid Hover Glow")]
    [Min(0)]
    [Tooltip("Number of neighboring grid cells affected by the pointer glow.")]
    public int GlowRadiusCells = 1;

    [Min(0.01f)]
    [Tooltip("How long, in seconds, the glow takes to fade out after the pointer leaves a cell.")]
    public float GlowFadeDurationSeconds = 0.4f;

    [Min(0.1f)]
    [Tooltip("How far, in grid cells, each glow source fades outward from its center. Independent of Glow Radius.")]
    public float GlowFadeDistanceCells = 2f;

    [Header("Temporary Diagnostics")]
    [Tooltip("Logs blank-ball spawning, prefab sprite/scale, and sprite resolution details to the Console.")]
    public bool EnableBallSpawnDiagnostics = true;

    [Header("Grid Size")]
    [Min(1f)]
    [Tooltip("Full diameter of the ball sprite in source-image pixels. The grid cell is sized to match this diameter.")]
    public float GridCellDiameterPixels = 1862f;

    [Min(1f)]
    [Tooltip("Pixels Per Unit used by the ball sprites. Must match the sprites' import setting.")]
    public float SpritePixelsPerUnit = 200f;
    public const int MiniBoardLayerIndex = 22;
    public const int MainBoardLayerIndex = 23;

    
    [Header("Unified Grid Ball")]
    [Tooltip("The single prefab used for all grid balls. Must contain BallNumber and GridBall.")]
    public GameObject BallPrefab;

    [Header("Grid Ball Sprites")]
    public Sprite NumberSprite;
    [Tooltip("Shared sprite for empty and text balls.")]
    public Sprite EmptyTextSprite;
    public Sprite DirectionalOperatorSprite;
    public Sprite FunctionSprite;
    public Sprite NonDirectionalOperatorSprite;

    [Header("Ball Type Editor")]
    public List<BallTypeDefinition> DefaultBallTypes = new List<BallTypeDefinition>();
    public List<BallTypeDefinition> MonsterBallTypes = new List<BallTypeDefinition>();
    public List<MultiBallMonsterDefinition> MultiBallMonsterTypes = new List<MultiBallMonsterDefinition>();

    // Legacy serialized fields retained so existing GameCore scenes migrate safely.
    [SerializeField, HideInInspector] private Sprite MonsterSprite;
    [SerializeField, HideInInspector] private List<BallTypeDefinition> BallTypes = new List<BallTypeDefinition>();
    [SerializeField, HideInInspector] private bool BallTypesInitialized;
    [SerializeField, HideInInspector] private bool NewBallListsInitialized;

    [Header("Grid Ball Rotation Defaults")]
    [Tooltip("Direction the directional-operator sprite's output tip faces when its Transform rotation is zero.")]
    public DirectionalOperator.Facing DirectionalOperatorDefaultDirection = DirectionalOperator.Facing.West;
    [Tooltip("Direction the function sprite's output side faces when its Transform rotation is zero.")]
    public DirectionalOperator.Facing FunctionOperatorDefaultDirection = DirectionalOperator.Facing.South;


    private bool _isBuilding;
    private GameModeContext _activeContext;
    private GameModeHost _modeHost;
    private Scene _activeModeScene;

    private void OnValidate() { EnsureDefaultBallTypes(); }

    private void EnsureDefaultBallTypes()
    {
        if (DefaultBallTypes == null) DefaultBallTypes = new List<BallTypeDefinition>();
        if (MonsterBallTypes == null) MonsterBallTypes = new List<BallTypeDefinition>();
        if (MultiBallMonsterTypes == null) MultiBallMonsterTypes = new List<MultiBallMonsterDefinition>();
        if (NewBallListsInitialized) return;

        // Migrate the first editor version without discarding scene-assigned sprites.
        if (DefaultBallTypes.Count == 0 && BallTypes != null && BallTypes.Count > 0)
            DefaultBallTypes = new List<BallTypeDefinition>(BallTypes);

        if (DefaultBallTypes.Count == 0)
        {
            DefaultBallTypes.Add(BallTypeDefinition.Builtin("Number", "", NumberSprite, DirectionalOperator.Facing.North, BallShape.Number));
            DefaultBallTypes.Add(BallTypeDefinition.Builtin("Empty / Text", "", EmptyTextSprite, DirectionalOperator.Facing.North, BallShape.Text));
            DefaultBallTypes.Add(BallTypeDefinition.Builtin("Directional Operator", "", DirectionalOperatorSprite, DirectionalOperatorDefaultDirection, BallShape.DirectionalOperatorStraight));
            DefaultBallTypes.Add(BallTypeDefinition.Builtin("Function", "", FunctionSprite, FunctionOperatorDefaultDirection, BallShape.Function));
            DefaultBallTypes.Add(BallTypeDefinition.Builtin("Non-directional Operator", "", NonDirectionalOperatorSprite, DirectionalOperator.Facing.North, BallShape.NonDirectionalOperator));
        }

        // Built-in ball families are classified by code/shape, not token lists.
        foreach (BallTypeDefinition definition in DefaultBallTypes)
        {
            if (definition == null) continue;
            switch (definition.TypeName)
            {
                case "Number":
                    definition.ContentTokens = "";
                    definition.MatchByShape = true;
                    definition.MatchingShape = BallShape.Number;
                    break;
                case "Empty / Text":
                    definition.ContentTokens = "";
                    definition.MatchByShape = true;
                    definition.MatchingShape = BallShape.Text;
                    break;
                case "Directional Operator":
                    definition.ContentTokens = "";
                    definition.MatchByShape = true;
                    definition.MatchingShape = BallShape.DirectionalOperatorStraight;
                    break;
                case "Function":
                    definition.ContentTokens = "";
                    definition.MatchByShape = true;
                    definition.MatchingShape = BallShape.Function;
                    break;
                case "Non-directional Operator":
                    definition.ContentTokens = "";
                    definition.MatchByShape = true;
                    definition.MatchingShape = BallShape.NonDirectionalOperator;
                    break;
            }
        }

        if (MonsterBallTypes.Count == 0 && MonsterSprite != null)
        {
            MonsterBallTypes.Add(new BallTypeDefinition
            {
                TypeName = "All Monsters",
                MonsterKey = "*",
                Sprite = MonsterSprite,
                OverrideDefaults = true,
                UseCustomSides = false,
                MatchByShape = false
            });
        }
        EnsureFootprintAnchors(DefaultBallTypes);
        EnsureFootprintAnchors(MonsterBallTypes);
        NewBallListsInitialized = true;
    }

    private static void EnsureFootprintAnchors(List<BallTypeDefinition> definitions)
    {
        if (definitions == null) return;
        foreach (BallTypeDefinition definition in definitions)
        {
            if (definition == null) continue;
            if (definition.Footprint == null)
                definition.Footprint = new List<Vector2Int>();
            if (!definition.Footprint.Contains(Vector2Int.zero))
                definition.Footprint.Insert(0, Vector2Int.zero);
        }
    }

    private void Awake()
    {
        if (!AutoStart) return;
        EnsureDefaultBallTypes();
        BuildGame();
    }

    /// <summary>
    /// Starts the Phase 3C flow: build the shared core, load the selected mode
    /// scene additively, initialize that scene's layer prefabs, then finalize
    /// camera/drag contexts once all boards exist.
    /// </summary>
    public void BuildGame()
    {
        if (!_isBuilding)
            StartCoroutine(BuildGameRoutine());
    }

    private IEnumerator BuildGameRoutine()
    {
        _isBuilding = true;

        GameMode mode = GameModeRegistry.Create(PendingGameLaunch.Mode);
        GameModeContext ctx = BuildCore();
        _activeContext = ctx;

        var hostGo = new GameObject("GameModeHost");
        hostGo.transform.SetParent(transform, false);
        var host = hostGo.AddComponent<GameModeHost>();
        _modeHost = host;

        string modeSceneName = GameModeRegistry.GetSceneName(PendingGameLaunch.Mode);
        AsyncOperation loadOperation = null;
        try
        {
            loadOperation = SceneManager.LoadSceneAsync(modeSceneName, LoadSceneMode.Additive);
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[GameSceneSetup] Could not load mode scene '{modeSceneName}'. " +
                           "Add it to File > Build Settings > Scenes In Build.\n" + exception);
            _isBuilding = false;
            yield break;
        }

        if (loadOperation == null)
        {
            Debug.LogError($"[GameSceneSetup] Scene '{modeSceneName}' is not in Build Settings. " +
                           "Add all three mode scenes to Scenes In Build.");
            _isBuilding = false;
            yield break;
        }

        while (!loadOperation.isDone)
            yield return null;

        Scene modeScene = SceneManager.GetSceneByName(modeSceneName);
        if (!modeScene.IsValid() || !modeScene.isLoaded)
        {
            Debug.LogError($"[GameSceneSetup] Mode scene '{modeSceneName}' failed to load.");
            _isBuilding = false;
            yield break;
        }

        SceneManager.SetActiveScene(modeScene);
        _activeModeScene = modeScene;
        ModeSceneBootstrapper bootstrapper = FindBootstrapper(modeScene);
        if (bootstrapper == null)
        {
            Debug.LogError($"[GameSceneSetup] Scene '{modeSceneName}' needs a " +
                           "ModeSceneBootstrapper component on one of its root objects.");
            _isBuilding = false;
            yield break;
        }

        bootstrapper.Initialize(ctx, mode, host);
        ApplyGridVisualSettings();
        FinalizeCore(ctx);
        _isBuilding = false;
    }

    /// <summary>
    /// Loads a different mode scene without rebuilding GameCore. This is the
    /// supported entry point for future in-game mode switching UI.
    /// </summary>
    public void SwitchMode(PendingGameLaunch.LaunchMode targetMode)
    {
        if (_isBuilding)
        {
            Debug.LogWarning("[GameSceneSetup] Cannot switch modes while another scene transition is running.");
            return;
        }
        if (_activeContext == null || _modeHost == null)
        {
            Debug.LogError("[GameSceneSetup] BuildGame must complete before switching modes.");
            return;
        }
        StartCoroutine(SwitchModeRoutine(targetMode));
    }

    private IEnumerator SwitchModeRoutine(PendingGameLaunch.LaunchMode targetMode)
    {
        _isBuilding = true;
        string targetSceneName = GameModeRegistry.GetSceneName(targetMode);
        if (_activeModeScene.IsValid() && _activeModeScene.name == targetSceneName)
        {
            _isBuilding = false;
            yield break;
        }

        // Make GameCore active before unloading the old mode scene.
        Scene coreScene = gameObject.scene;
        if (coreScene.IsValid() && coreScene.isLoaded)
            SceneManager.SetActiveScene(coreScene);

        _modeHost.ClearModeForSwitch();
        ClearModeReferences(_activeContext);
        FinalizeCore(_activeContext); // Main-board-only input/camera contexts.

        if (_activeModeScene.IsValid() && _activeModeScene.isLoaded)
        {
            AsyncOperation unloadOperation = SceneManager.UnloadSceneAsync(_activeModeScene);
            if (unloadOperation != null)
                while (!unloadOperation.isDone) yield return null;
        }
        _activeModeScene = default;

        PendingGameLaunch.Mode = targetMode;
        string loadName = GameModeRegistry.GetSceneName(targetMode);
        AsyncOperation loadOperation = null;
        try
        {
            loadOperation = SceneManager.LoadSceneAsync(loadName, LoadSceneMode.Additive);
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[GameSceneSetup] Could not load mode scene '{loadName}'.\n" + exception);
        }

        if (loadOperation == null)
        {
            Debug.LogError($"[GameSceneSetup] Mode scene '{loadName}' is unavailable. Check Build Settings.");
            _isBuilding = false;
            yield break;
        }
        while (!loadOperation.isDone) yield return null;

        Scene newModeScene = SceneManager.GetSceneByName(loadName);
        if (!newModeScene.IsValid() || !newModeScene.isLoaded)
        {
            Debug.LogError($"[GameSceneSetup] Mode scene '{loadName}' failed to load.");
            _isBuilding = false;
            yield break;
        }

        SceneManager.SetActiveScene(newModeScene);
        _activeModeScene = newModeScene;
        ModeSceneBootstrapper bootstrapper = FindBootstrapper(newModeScene);
        if (bootstrapper == null)
        {
            Debug.LogError($"[GameSceneSetup] Scene '{loadName}' has no ModeSceneBootstrapper.");
            _isBuilding = false;
            yield break;
        }

        bootstrapper.Initialize(_activeContext, GameModeRegistry.Create(targetMode), _modeHost);
        ApplyGridVisualSettings();
        FinalizeCore(_activeContext);
        _isBuilding = false;
    }

    private static void ClearModeReferences(GameModeContext ctx)
    {
        if (ctx == null) return;
        ctx.MiniBoard = null;
        ctx.Rack = null;
        ctx.MiniWindow = null;
        ctx.PlayLayerRoot = null;
        ctx.PlayLayerCanvasRoot = null;
        ctx.BuildLayerRoot = null;
        ctx.DevLayerRoot = null;
        ctx.CommonUIRoot = null;
        if (ctx.DragController != null)
        {
            ctx.DragController.RegularBagButtonRef = null;
            ctx.DragController.MonsterBagButtonRef = null;
        }
        ctx.WorldRoot = null;
        ctx.CanvasTransform = null;
    }

    private static ModeSceneBootstrapper FindBootstrapper(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var bootstrapper = root.GetComponentInChildren<ModeSceneBootstrapper>(true);
            if (bootstrapper != null) return bootstrapper;
        }
        return null;
    }

    /// <summary>
    /// Converts a source-sprite pixel measurement into world units using the
    /// sprite import Pixels Per Unit setting. This is independent of camera
    /// resolution and zoom.
    /// </summary>
    private float SpritePixelsToWorldUnits(float pixels)
    {
        if (SpritePixelsPerUnit <= 0f) return GridBoard.CellSize;
        return pixels / SpritePixelsPerUnit;
    }

    /// <summary>Creates only objects shared by every mode.</summary>
    private GameModeContext BuildCore()
    {
        GridBallFactory.DiagnosticsEnabled = EnableBallSpawnDiagnostics;

        // ---- Main camera ----
        var camGo = new GameObject("MainCamera");
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var mainCamera = camGo.AddComponent<Camera>();
        mainCamera.orthographic = true;
        GridBoard.SetCellSize(SpritePixelsToWorldUnits(GridCellDiameterPixels));
        mainCamera.clearFlags = CameraClearFlags.SolidColor;
        mainCamera.backgroundColor = new Color(0x23 / 255f, 0x35 / 255f, 0x52 / 255f, 1f);
        camGo.transform.SetParent(transform, false);
        mainCamera.cullingMask = 1 << MainBoardLayerIndex;
        camGo.tag = "MainCamera";
        var cameraController = camGo.AddComponent<BoardCameraController>();
        cameraController.ConfigureZoom(
            GridBoard.CellSize,
            ZoomInLimitCells,
            StartingZoomCells,
            ZoomOutLimitCells);

        // ---- Main board and its renderers ----
        var boardGo = new GameObject("MainBoard");
        boardGo.transform.SetParent(transform, false);
        boardGo.layer = MainBoardLayerIndex;
        var mainBoard = boardGo.AddComponent<GridBoardManager>();
        mainBoard.BoardId = "main";

        
        // ---- Shared prefab and sprite services ----
        var prefabHolderGo = new GameObject("GridBallPrefabs");
        prefabHolderGo.transform.SetParent(transform, false);

        var prefabHolder = prefabHolderGo.AddComponent<GridBallPrefabs>();
        prefabHolder.BallPrefab = BallPrefab;

        var spriteFactoryGo = new GameObject("BallSpriteFactory");
        spriteFactoryGo.transform.SetParent(transform, false);

        var spriteFactory = spriteFactoryGo.AddComponent<BallSpriteFactory>();

        spriteFactory.Configure(
            NumberSprite,
            EmptyTextSprite,
            DirectionalOperatorSprite,
            FunctionSprite,
            NonDirectionalOperatorSprite,
            DirectionalOperatorDefaultDirection,
            FunctionOperatorDefaultDirection,
            DefaultBallTypes,
            MonsterBallTypes);


        // ---- Main-board renderers and history ----
        var gridRenderer = boardGo.AddComponent<GridRenderer>();
        gridRenderer.TargetCamera = mainCamera;
        gridRenderer.OverrideLayerIndex = MainBoardLayerIndex;

        var bracketRenderer = boardGo.AddComponent<GridBracketRenderer>();
        bracketRenderer.SortingOrder = -1;
        boardGo.AddComponent<BoardUndoHistory>();

        // ---- Shared interaction systems ----
        var highlightGo = new GameObject("Highlighter");
        highlightGo.transform.SetParent(transform, false);
        var highlighter = highlightGo.AddComponent<GridCellHighlighter>();

        var dragGo = new GameObject("GridDrag");
        dragGo.transform.SetParent(transform, false);
        var dragController = dragGo.AddComponent<GridDragController>();
        dragController.Highlighter = highlighter;

        var ballHoverRouterGo = new GameObject("BallHoverRouter");
        ballHoverRouterGo.transform.SetParent(transform, false);
        ballHoverRouterGo.AddComponent<BallHoverRouter>();
        ballHoverRouterGo.AddComponent<BallHoverDisplay>();

        var keyboardSpawnerGo = new GameObject("KeyboardSpawner");
        keyboardSpawnerGo.transform.SetParent(transform, false);
        keyboardSpawnerGo.AddComponent<KeyboardSpawner>();

        var lassoGo = new GameObject("LassoSelection");
        lassoGo.transform.SetParent(transform, false);
        lassoGo.AddComponent<LassoSelection>();

        // ---- Shared EventSystem ----
        // Each additive mode scene owns its own Canvas and mode-specific UI.
        // The EventSystem stays in GameCore so there is only one active input system.
        if (UnityEngine.EventSystems.EventSystem.current == null)
        {
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.transform.SetParent(transform, false);
            eventSystemGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        return new GameModeContext
        {
            MainBoard = mainBoard,
            DragController = dragController,
            MainCamera = mainCamera,
            CameraController = cameraController,
            Highlighter = highlighter,
            WorldRoot = null, // Assigned to the loaded additive mode-scene root.
            CanvasTransform = null, // Created by ModeSceneBootstrapper in that scene.
            MainBoardLayerIndex = MainBoardLayerIndex,
            MiniBoardLayerIndex = MiniBoardLayerIndex,
        };
    }

    /// <summary>
    /// Called after Apply has created any optional board. The input and camera
    /// systems need the complete board list before the first frame updates.
    /// </summary>

    private void ApplyGridVisualSettings()
    {
        GridRenderer[] renderers = FindObjectsByType<GridRenderer>(FindObjectsSortMode.None);
        Color selectionColor = new Color(0.45f, 0.82f, 1f, 1f);

        float fadeDuration = Mathf.Max(0.01f, GlowFadeDurationSeconds);
        foreach (GridRenderer renderer in renderers)
        {
            if (renderer == null) continue;
            renderer.GlowRadiusCells = Mathf.Max(0, GlowRadiusCells);
            renderer.GlowFadeDistanceCells = Mathf.Max(0.1f, GlowFadeDistanceCells);
            // GridRenderer fades intensity linearly from 1 to 0.
            renderer.GlowFadeSpeed = 1f / fadeDuration;
            selectionColor = renderer.GlowColor;
            selectionColor.a = 1f;
        }

        LassoSelection lasso = FindFirstObjectByType<LassoSelection>();
        if (lasso != null)
        {
            lasso.SelectionColor = selectionColor;
            lasso.MarqueeColor = new Color(
                selectionColor.r, selectionColor.g, selectionColor.b, 0.22f);
        }
    }

    private static void FinalizeCore(GameModeContext ctx)
    {
        var boardContexts = new System.Collections.Generic.List<GridDragController.BoardContext>
        {
            new GridDragController.BoardContext
            {
                Name = "Main",
                Board = ctx.MainBoard,
                Camera = ctx.MainCamera,
                UiRect = null,
                LayerIndex = ctx.MainBoardLayerIndex,
            }
        };

        var cameraContexts = new System.Collections.Generic.List<BoardCameraController.CameraContext>
        {
            new BoardCameraController.CameraContext
            {
                Name = "Main",
                Camera = ctx.MainCamera,
                UiRect = null,
                LayerIndex = ctx.MainBoardLayerIndex,
            }
        };

        if (ctx.MiniWindow != null)
        {
            boardContexts.Add(new GridDragController.BoardContext
            {
                Name = "Mini",
                Board = ctx.MiniWindow.BoardManager,
                Camera = ctx.MiniWindow.MiniCamera,
                UiRect = ctx.MiniWindow.UiRect,
                LayerIndex = ctx.MiniBoardLayerIndex,
            });

            cameraContexts.Add(new BoardCameraController.CameraContext
            {
                Name = "Mini",
                Camera = ctx.MiniWindow.MiniCamera,
                UiRect = ctx.MiniWindow.UiRect,
                LayerIndex = ctx.MiniBoardLayerIndex,
            });
        }

        ctx.DragController.Initialize(boardContexts.ToArray());
        ctx.CameraController.Initialize(cameraContexts.ToArray());
    }
}
