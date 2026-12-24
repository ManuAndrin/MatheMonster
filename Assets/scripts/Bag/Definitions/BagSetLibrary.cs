using UnityEngine;

/// <summary>
/// Central catalogue of official bag-set definitions.
/// The asset lives in Assets/Prefabs/Libraries/Bag Sets and references
/// each official set asset directly.
/// </summary>
[CreateAssetMenu(menuName = "Bag/Bag Set Library", fileName = "BagSetLibrary")]
public class BagSetLibrary : ScriptableObject
{
    public BagSetDefinition[] sets = new BagSetDefinition[0];
}
