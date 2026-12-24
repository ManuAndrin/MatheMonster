using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Instantiates the mode-layer prefabs and delegates runtime wiring to their
/// controllers. The structural objects live in the prefabs; dynamic contents
/// such as rack tiles and Canvas buttons are still created by their UI systems.
/// </summary>
public static class ModeLayerBuilder
{
    private const string ResourcesFolder = "ModeLayers/";

    public static void BuildPlayLayer(GameModeContext ctx)
    {
        var instance = InstantiateLayer("PlayLayer", ctx.WorldRoot);
        if (instance == null) return;
        ctx.PlayLayerRoot = instance;
        var controller = instance.GetComponent<PlayLayerController>();
        if (controller == null)
        {
            Debug.LogError("PlayLayer prefab is missing PlayLayerController.", instance);
            return;
        }
        controller.Initialize(ctx);
    }

    public static void BuildBuildLayer(GameModeContext ctx)
    {
        var instance = InstantiateLayer("BuildLayer", ctx.WorldRoot);
        if (instance == null) return;
        ctx.BuildLayerRoot = instance;
        var controller = instance.GetComponent<BuildLayerController>();
        if (controller == null)
        {
            Debug.LogError("BuildLayer prefab is missing BuildLayerController.", instance);
            return;
        }
        controller.Initialize(ctx);
    }

    public static void BuildDevLayer(GameModeContext ctx)
    {
        var instance = InstantiateLayer("DevLayer", ctx.WorldRoot);
        if (instance == null) return;
        ctx.DevLayerRoot = instance;
        var controller = instance.GetComponent<DevLayerController>();
        if (controller == null)
        {
            Debug.LogError("DevLayer prefab is missing DevLayerController.", instance);
            return;
        }
        controller.Initialize(ctx);
    }

    public static void BuildCommonUILayer(GameModeContext ctx)
    {
        var instance = InstantiateLayer("CommonUI", ctx.CanvasTransform);
        if (instance == null) return;
        ctx.CommonUIRoot = instance;
        var controller = instance.GetComponent<CommonUIController>();
        if (controller == null)
        {
            Debug.LogError("CommonUI prefab is missing CommonUIController.", instance);
            return;
        }
        controller.Initialize(ctx);
    }

    private static GameObject InstantiateLayer(string prefabName, Transform parent)
    {
        GameObject prefab = Resources.Load<GameObject>(ResourcesFolder + prefabName);
        if (prefab == null)
        {
            Debug.LogError($"[ModeLayerBuilder] Could not load Resources/{ResourcesFolder}{prefabName}.prefab. " +
                           "Check that the layer prefab exists under a Resources folder.");
            return null;
        }

        return Object.Instantiate(prefab, parent, false);
    }

    // The PlayLayer structure is serialized in PlayLayer.prefab. This method
    // initializes the components and creates only the dynamic UI contents.
    internal static GameObject BuildPlayLayerContents(GameModeContext ctx, Transform layerRoot)
    {
        var miniWindow = layerRoot.GetComponentInChildren<MiniBoardWindow>(true);
        var handManager = layerRoot.GetComponentInChildren<HandManager>(true);
        var rack = layerRoot.GetComponentInChildren<TileRackUI>(true);

        if (miniWindow == null || handManager == null || rack == null)
        {
            Debug.LogError("PlayLayer prefab must contain MiniBoardWindow, HandManager and TileRackUI components.", layerRoot);
            return null;
        }

        var canvasRoot = new GameObject("PlayLayerCanvasRoot", typeof(RectTransform));
        canvasRoot.transform.SetParent(ctx.CanvasTransform, false);
        var canvasRect = canvasRoot.GetComponent<RectTransform>();
        canvasRect.anchorMin = Vector2.zero;
        canvasRect.anchorMax = Vector2.one;
        canvasRect.offsetMin = Vector2.zero;
        canvasRect.offsetMax = Vector2.zero;
        ctx.PlayLayerCanvasRoot = canvasRoot.transform;

        miniWindow.Initialize(canvasRoot.transform, ctx.MiniBoardLayerIndex,
            ctx.MainBoardLayerIndex, asBottomStrip: false,
            cellSize: GridBoard.CellSize, startingZoomCells: ctx.StartingZoomCells);
        ctx.MiniWindow = miniWindow;
        ctx.MiniBoard = miniWindow.BoardManager;
        if (ctx.MiniBoard != null)
            ctx.MiniBoard.gameObject.AddComponent<BoardUndoHistory>();

        handManager.MainBoard = ctx.MainBoard;
        handManager.MiniBoard = miniWindow;
        handManager.MainBoardLayerIndex = ctx.MainBoardLayerIndex;
        handManager.MiniBoardLayerIndex = ctx.MiniBoardLayerIndex;

        rack.Initialize(canvasRoot.transform, handManager);
        ctx.Rack = rack;

        BuildBagButtons(ctx, canvasRoot.transform);
        BuildActionStrip(ctx, canvasRoot.transform);

        // Single-player Play gets a compact Clear Mini button beside the
        // calculator, plus a context menu for copy/paste. Dev and multiplayer
        // keep their existing menu/input behaviour.
        bool isSinglePlayerPlay = GameModeHost.CurrentMode is PlayMode &&
            PendingGameLaunch.Mode != PendingGameLaunch.LaunchMode.Multiplayer;
        if (isSinglePlayerPlay)
        {
            miniWindow.CreateClearMiniButton(canvasRoot.transform);

            var menuObject = new GameObject("PlayContextMenu");
            menuObject.transform.SetParent(canvasRoot.transform, false);
            var playMenu = menuObject.AddComponent<PlayMenuUI>();
            playMenu.menuWidth = 340f;
            playMenu.menuHeight = 220f;
            var opener = menuObject.AddComponent<BoardContextMenuOpener>();
            opener.Board = ctx.MainBoard;
            opener.Menu = playMenu;
        }

        // Only sessions launched from the Main Menu Multiplayer tab create a
        // network client. Ordinary single-player Play Mode stays local.
        if (PendingGameLaunch.Mode == PendingGameLaunch.LaunchMode.Multiplayer)
        {
            var multiplayerClient = canvasRoot.AddComponent<PlayModeMultiplayerClient>();
            multiplayerClient.Initialize(ctx);
        }
        return canvasRoot;
    }

    // Build mode deliberately contains only the main board plus its own menu.
    internal static void BuildBuildLayerContents(GameModeContext ctx, Transform layerRoot)
    {
        var menu = layerRoot.GetComponentInChildren<BuildMenuUI>(true);
        var opener = layerRoot.GetComponentInChildren<BoardContextMenuOpener>(true);
        if (menu == null || opener == null)
        {
            Debug.LogError("BuildLayer prefab must contain BuildMenuUI and BoardContextMenuOpener.", layerRoot);
            return;
        }
        opener.Board = ctx.MainBoard;
        opener.Menu = menu;
    }

    internal static void BuildDevLayerContents(GameModeContext ctx, Transform layerRoot)
    {
        // Keep the DevLayer prefab resilient to missing component references
        // after prefab edits/imports. The expected components live together on
        // DevContextMenu; add only whichever component is genuinely absent.
        Transform menuRoot = layerRoot.Find("DevContextMenu");
        if (menuRoot == null)
        {
            var existingMenu = layerRoot.GetComponentInChildren<DevMenuUI>(true);
            if (existingMenu != null) menuRoot = existingMenu.transform;
        }
        if (menuRoot == null)
        {
            var go = new GameObject("DevContextMenu");
            menuRoot = go.transform;
            menuRoot.SetParent(layerRoot, false);
        }

        var spawner = layerRoot.GetComponentInChildren<TestSpawner>(true);
        if (spawner == null) spawner = menuRoot.GetComponent<TestSpawner>() ?? menuRoot.gameObject.AddComponent<TestSpawner>();

        var menu = layerRoot.GetComponentInChildren<DevMenuUI>(true);
        if (menu == null) menu = menuRoot.GetComponent<DevMenuUI>() ?? menuRoot.gameObject.AddComponent<DevMenuUI>();

        var opener = layerRoot.GetComponentInChildren<BoardContextMenuOpener>(true);
        if (opener == null) opener = menuRoot.GetComponent<BoardContextMenuOpener>() ?? menuRoot.gameObject.AddComponent<BoardContextMenuOpener>();

        if (spawner == null || menu == null || opener == null)
        {
            Debug.LogError($"DevLayer setup failed. TestSpawner missing: {spawner == null}; " +
                           $"DevMenuUI missing: {menu == null}; BoardContextMenuOpener missing: {opener == null}.", layerRoot);
            return;
        }

        menu.testSpawner = spawner;
        opener.Board = ctx.MainBoard;
        opener.Menu = menu;
    }

    internal static void BuildCommonUIContents(GameModeContext ctx, Transform layerRoot)
    {
        GameMode mode = GameModeHost.CurrentMode;
        var pauseMenu = layerRoot.GetComponent<PauseMenuDialog>();
        var bagPanel = layerRoot.GetComponent<BagPanelUI>();
        var ghost = layerRoot.GetComponentInChildren<GhostUIRenderer>(true);

        if (pauseMenu == null || ghost == null)
        {
            Debug.LogError("CommonUI prefab must contain PauseMenuDialog and GhostUIRenderer.", layerRoot);
            return;
        }

        pauseMenu.enabled = mode == null || mode.WantsPauseMenu;
        // Bag editing now lives in Collection > Bags in the main menu.
        if (bagPanel != null) bagPanel.enabled = false;
        ghost.transform.SetAsLastSibling();
    }

    private static void BuildBagButtons(GameModeContext ctx, Transform canvasRoot)
    {
        GameMode mode = GameModeHost.CurrentMode;
        if (mode == null || !mode.WantsBagButtons || mode.WantsTestMenu) return;

        ctx.DragController.RegularBagButtonRef = CreateBagButton(
            canvasRoot, "BagButton", "BAG", BagKind.Regular,
            new Vector2(-20f, 0f), 33, Color.white);
        ctx.DragController.MonsterBagButtonRef = CreateBagButton(
            canvasRoot, "MonsterBagButton", "MONSTER BAG", BagKind.Monster,
            new Vector2(-165f, 0f), 22,
            new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 1f));
    }

    private static BagButton CreateBagButton(Transform canvasTransform, string objectName,
        string labelText, BagKind kind, Vector2 anchoredPosition, int fontSize, Color labelColor)
    {
        var buttonGo = new GameObject(objectName);
        buttonGo.transform.SetParent(canvasTransform, false);
        var rect = buttonGo.AddComponent<RectTransform>();
        buttonGo.AddComponent<CanvasRenderer>();
        // Keep the bag controls halfway down the right edge, away from
        // the turn panel above the rack.
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(135f, 135f);

        var image = buttonGo.AddComponent<Image>();
        image.color = new Color(0x08 / 255f, 0x47 / 255f, 0x39 / 255f, 1f);
        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(buttonGo.transform, false);
        var labelRect = labelGo.AddComponent<RectTransform>();
        labelGo.AddComponent<CanvasRenderer>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        var label = labelGo.AddComponent<Text>();
        label.text = labelText;
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = labelColor;

        var button = buttonGo.AddComponent<Button>();
        button.targetGraphic = image;
        var bagButton = buttonGo.AddComponent<BagButton>();
        bagButton.Kind = kind;
        button.onClick.AddListener(bagButton.OnClick);
        return bagButton;
    }

    private static void BuildActionStrip(GameModeContext ctx, Transform canvasRoot)
    {
        GameMode mode = GameModeHost.CurrentMode;
        if (mode == null || !mode.WantsActionStrip || mode.WantsTestMenu ||
            PendingGameLaunch.Mode == PendingGameLaunch.LaunchMode.Multiplayer)
            return;

        BuildActionButton(canvasRoot, "ClearMain", "Clear Main",
            new Color(0x13 / 255f, 0x90 / 255f, 0xAC / 255f, 1f), Color.white,
            20f, 280f, BagActions.ClearMainBoard);
        BuildActionButton(canvasRoot, "ClearMini", "Clear Mini",
            new Color(0x30 / 255f, 0xBA / 255f, 0xB3 / 255f, 1f),
            new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f),
            20f, 380f, BagActions.ClearMiniBoard);
        BuildActionButton(canvasRoot, "ClearRack", "Clear Rack",
            new Color(0xE5 / 255f, 0xBE / 255f, 0x3E / 255f, 1f),
            new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f),
            20f, 480f, BagActions.ClearRack);
        BuildActionButton(canvasRoot, "ResetBag", "Reset Bag",
            new Color(0xE2 / 255f, 0x65 / 255f, 0x60 / 255f, 1f),
            new Color(0x18 / 255f, 0x1E / 255f, 0x28 / 255f),
            20f, 580f, BagActions.ResetBag);
    }

    private static void BuildActionButton(Transform canvasTransform, string name, string label,
        Color color, Color textColor, float xOffset, float yOffset,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(canvasTransform, false);
        var rect = go.AddComponent<RectTransform>();
        go.AddComponent<CanvasRenderer>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-xOffset, yOffset);
        rect.sizeDelta = new Vector2(165f, 84f);
        var image = go.AddComponent<Image>();
        image.color = color;
        var labelGo = new GameObject("Label");
        labelGo.transform.SetParent(go.transform, false);
        var labelRect = labelGo.AddComponent<RectTransform>();
        labelGo.AddComponent<CanvasRenderer>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(4f, 4f);
        labelRect.offsetMax = new Vector2(-4f, -4f);
        var text = labelGo.AddComponent<Text>();
        text.text = label;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 22;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = textColor;
        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
    }
}
