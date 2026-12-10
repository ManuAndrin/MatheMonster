using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Entry point for an additive mode scene. The GameCore scene supplies the
/// shared board/input context; this component creates this scene's Canvas and
/// asks the selected GameMode to compose its own prefab layers here.
/// </summary>
public sealed class ModeSceneBootstrapper : MonoBehaviour
{
    private bool _initialized;
    private GameObject _canvasObject;

    public void Initialize(GameModeContext context, GameMode mode, GameModeHost host)
    {
        if (_initialized)
        {
            Debug.LogWarning($"[{name}] Mode scene was initialized more than once.", this);
            return;
        }
        if (context == null || mode == null || host == null)
        {
            Debug.LogError("ModeSceneBootstrapper received a missing context, mode or host.", this);
            return;
        }

        _initialized = true;
        SceneManager.SetActiveScene(gameObject.scene);

        // All mode-specific prefabs and dynamically-created UI are parented
        // beneath this scene, so unloading it cleans up the complete mode.
        context.WorldRoot = transform;

        _canvasObject = new GameObject("ModeCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        // Keep the overlay Canvas as a scene root. Screen Space Overlay canvases
        // should not be nested beneath the non-UI bootstrapper transform.

        var canvas = _canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = _canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        context.CanvasTransform = _canvasObject.transform;

        host.Initialize(mode, context);
    }
}
