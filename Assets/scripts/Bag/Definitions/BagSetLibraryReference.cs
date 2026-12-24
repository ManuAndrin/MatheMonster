using UnityEngine;

/// <summary>
/// Resources-loadable pointer to the BagSetLibrary asset stored with the
/// other library assets. This keeps the catalogue outside Resources while
/// still making it available in Unity builds, including WebGL.
/// </summary>
[CreateAssetMenu(menuName = "Bag/Bag Set Library Reference", fileName = "BagSetLibraryReference")]
public class BagSetLibraryReference : ScriptableObject
{
    public BagSetLibrary library;
}
