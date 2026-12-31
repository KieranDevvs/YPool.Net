namespace YPool.Client.Phone;

public enum PhoneItemKind
{
    Text,

    /// <summary>The blue tab over what follows.</summary>
    Tab,
    Button,
    TickBox,

    /// <summary>One of several of which one is chosen.</summary>
    Choice,
    TextBox,
    Password,
    DropDown,

    /// <summary>A list to choose a line from.</summary>
    List,
    Chat,

    /// <summary>Pictures to choose one from.</summary>
    Pictures,
    Picture,

    /// <summary>A line between two parts.</summary>
    Line,
}
