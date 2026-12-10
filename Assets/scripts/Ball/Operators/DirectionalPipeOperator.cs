using UnityEngine;

[DisallowMultipleComponent]
public sealed class DirectionalPipeOperator : MonoBehaviour
{
    private BallNumber _ball;
    private GridBall _gridBall;
    private DirectionalOperator _dop;

    private void Awake()
    {
        _ball     = GetComponent<BallNumber>();
        _gridBall = GetComponent<GridBall>();
        _dop      = GetComponent<DirectionalOperator>();
    }

    public static DirectionalPipeOperator EnsureOn(BallNumber ball)
    {
        if (ball == null) return null;
        var p = ball.GetComponent<DirectionalPipeOperator>();
        if (p == null) p = ball.gameObject.AddComponent<DirectionalPipeOperator>();
        p.enabled = true;
        return p;
    }
}