using UnityEngine;

/// <summary>Initializes Build mode's main-board context menu. No mini board is created.</summary>
public sealed class BuildLayerController : MonoBehaviour
{
    public void Initialize(GameModeContext context)
    {
        if (context == null)
        {
            Debug.LogError("BuildLayerController received a null GameModeContext.", this);
            return;
        }
        ModeLayerBuilder.BuildBuildLayerContents(context, transform);
    }
}
