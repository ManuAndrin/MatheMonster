/// <summary>
/// The outcome of GameMode.ValidateDrop for one ball against one target board.
///   Allow  — existing drop behavior (move / swap / rack consume)
///   Reject — cancel the whole drag (snap back)
///   CopyTo — spawn a regular copy on CopyTargetBoard; originals stay put
/// </summary>
public struct DropResult
{
    public enum Kind { Allow, Reject, CopyTo }

    public Kind Result;
    public GridBoardManager CopyTargetBoard;

    public static DropResult Allow()
        => new DropResult { Result = Kind.Allow };

    public static DropResult Reject()
        => new DropResult { Result = Kind.Reject };

    public static DropResult CopyTo(GridBoardManager target)
        => new DropResult { Result = Kind.CopyTo, CopyTargetBoard = target };
}