using UnityEngine;

/// <summary>
/// GameCore-owned singleton that owns the active GameMode and its context.
/// It is registered before Apply so spawn/content gates can query the mode
/// while its layers are being constructed.
/// </summary>
public sealed class GameModeHost : MonoBehaviour
{
    public static GameModeHost Instance { get; private set; }

    public GameMode Mode { get; private set; }
    public GameModeContext Context { get; private set; }

    public static GameMode CurrentMode => Instance != null ? Instance.Mode : null;
    public static GameModeContext CurrentContext => Instance != null ? Instance.Context : null;

    public void Initialize(GameMode mode, GameModeContext ctx)
    {
        if (mode == null) throw new System.ArgumentNullException(nameof(mode));
        if (ctx == null) throw new System.ArgumentNullException(nameof(ctx));
        if (Instance != null && Instance != this)
            Debug.LogWarning("[GameModeHost] Replacing an existing scene mode host.");

        Instance = this;
        Mode = mode;
        Context = ctx;

        // The host is available before builders create anything that consults
        // GameModeHost.CurrentMode (for example GridBallFactory).
        mode.Apply(ctx);
    }

    /// <summary>Clears mode-specific state before its additive scene is unloaded.</summary>
    public void ClearModeForSwitch()
    {
        Mode = null;
        if (Context != null)
        {
            Context.MiniBoard = null;
            Context.Rack = null;
            Context.MiniWindow = null;
            Context.PlayLayerRoot = null;
            Context.PlayLayerCanvasRoot = null;
            Context.BuildLayerRoot = null;
            Context.DevLayerRoot = null;
            Context.CommonUIRoot = null;
            if (Context.DragController != null)
            {
                Context.DragController.RegularBagButtonRef = null;
                Context.DragController.MonsterBagButtonRef = null;
            }
            Context.WorldRoot = null;
            Context.CanvasTransform = null;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Mode = null;
            Context = null;
        }
    }
}
