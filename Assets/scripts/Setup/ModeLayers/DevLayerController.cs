using UnityEngine;

/// <summary>Initializes Dev mode's test menu and board context-menu opener.</summary>
public sealed class DevLayerController : MonoBehaviour
{
    public void Initialize(GameModeContext context)
    {
        if (context == null)
        {
            Debug.LogError("DevLayerController received a null GameModeContext.", this);
            return;
        }
        ModeLayerBuilder.BuildDevLayerContents(context, transform);
    }
}
