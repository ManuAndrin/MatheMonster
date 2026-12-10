
using UnityEngine;

public class GridBallPrefabs : MonoBehaviour
{
    public static GridBallPrefabs Instance { get; private set; }

    [Tooltip("The unified prefab used for every grid ball.")]
    public GameObject BallPrefab;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
