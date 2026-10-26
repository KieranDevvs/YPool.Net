namespace YPool.Client.Room;

/// <summary><c>y.po.PoolTableCreator</c>: the pool table creator, whose dialog is the Game Options dialog.</summary>
public class PoolTableCreator : TableCreator
{
    /// <summary>Java <c>a</c>: the Game Options dialog.</summary>
    internal PoolTableCreatorDialog? Dialog { get; private set; }

    public override void Cancel()
    {
        Dialog!.Close();
        base.Cancel();
    }

    public override void CreateDialog() => Dialog = new PoolTableCreatorDialog(this, Container!);
}
