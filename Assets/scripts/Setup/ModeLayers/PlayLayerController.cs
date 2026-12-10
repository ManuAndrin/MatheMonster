using UnityEngine;

/// <summary>Initializes and owns the runtime Canvas subtree for PlayLayer.prefab.</summary>
public sealed class PlayLayerController : MonoBehaviour
{
    private GameObject _canvasRoot;

    public void Initialize(GameModeContext context)
    {
        if (context == null)
        {
            Debug.LogError("PlayLayerController received a null GameModeContext.", this);
            return;
        }
        _canvasRoot = ModeLayerBuilder.BuildPlayLayerContents(context, transform);
    }

    private void OnDestroy()
    {
        if (_canvasRoot != null)
        {
            if (Application.isPlaying) Destroy(_canvasRoot);
            else DestroyImmediate(_canvasRoot);
        }
    }
}
