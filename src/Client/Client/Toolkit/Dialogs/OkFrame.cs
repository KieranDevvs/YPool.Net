using YPool.Client.Core.Text;
namespace YPool.Client.Toolkit.Dialogs;

/// <summary>A message in its own window with an OK button that closes it.</summary>
public class OkFrame : YahooFrame
{
    public OkFrame(string message, Processor processor, IStringLookup strings)
        : base(strings.LookupString(TextId.AlertFrameTitle), true, processor)
    {
        Container!.Add(new YahooLabel(message), 1, 1, 0, 0);
        var ok = new YahooButton(strings.LookupString(TextId.AlertFrameOk));
        SetDefaultAction(ok);
        Container.Add(ok, 1, 1, 0, 1);
        Pack();
        SetVisible(true);
    }
}
