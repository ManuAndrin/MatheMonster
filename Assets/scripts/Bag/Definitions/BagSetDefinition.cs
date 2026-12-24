using UnityEngine;

/// <summary>
/// An official, immutable pairing of regular and monster BagDefinition assets.
/// Place assets in Assets/Resources/BagSets so the runtime can discover them.
/// </summary>
[CreateAssetMenu(menuName = "Bag/Official Bag Set", fileName = "OfficialBagSet")]
public class BagSetDefinition : ScriptableObject
{
    [Tooltip("Stable ID used by saved selections and multiplayer matchmaking.")]
    public string id = "";

    public string displayName = "New Set";
    public int sortOrder;
    public BagLibrary regularLibrary;
    public BagLibrary monsterLibrary;
    public BagDefinition regularBag;
    public BagDefinition monsterBag;
}
