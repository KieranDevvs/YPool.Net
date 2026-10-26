namespace YPool.Client.Toolkit.Dialogs;

/// <summary><c>y.dialogs.YesNoDialogHandler</c>.</summary>
public interface IYesNoHandler
{
    void HandleNo(YesNoDialog dialog);

    void HandleYes(YesNoDialog dialog);
}
