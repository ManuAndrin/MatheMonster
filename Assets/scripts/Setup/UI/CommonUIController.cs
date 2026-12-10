using UnityEngine;

/// <summary>Initializes the shared pause, bag and ghost UI owned by CommonUI.prefab.</summary>
public sealed class CommonUIController : MonoBehaviour
{
    public void Initialize(GameModeContext context)
    {
        if (context == null)
        {
            Debug.LogError("CommonUIController received a null GameModeContext.", this);
            return;
        }
        ModeLayerBuilder.BuildCommonUIContents(context, transform);
    }
}
