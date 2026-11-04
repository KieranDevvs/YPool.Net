namespace YPool.Client.Toolkit.Dialogs;

public interface IYesNoHandler
{
    void HandleNo(YesNoDialog dialog);

    void HandleYes(YesNoDialog dialog);
}
