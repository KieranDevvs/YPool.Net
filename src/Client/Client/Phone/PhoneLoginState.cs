using YPool.Client.Room;

namespace YPool.Client.Phone;

/// <summary>The sign-in form. What is typed in it is the page's until it is sent.</summary>
/// <param name="Mode">Which form it is.</param>
/// <param name="Message">What it says over the boxes.</param>
/// <param name="Name">The user name to start with.</param>
/// <param name="Code">The new recovery code to show, if there is one.</param>
/// <param name="IsBusy">It waits for the server.</param>
/// <param name="Clearings">How many times the passwords have been cleared: the page clears its boxes when this changes.</param>
public sealed record PhoneLoginState(LoginMode Mode, string Message, string Name, string? Code, bool IsBusy, int Clearings);
