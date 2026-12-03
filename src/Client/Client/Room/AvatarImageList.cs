using System.Linq;
using YPool.Client.Toolkit;

namespace YPool.Client.Room;

/// <summary>The 45 avatar images (34 wide, 23 high): <c>Assets/Images/Avatars/avatar-00.png</c> to <c>avatar-44.png</c>.</summary>
public class AvatarImageList : YahooImageList
{
    public const int Count = 45;

    public AvatarImageList()
        : base(Enumerable.Range(0, Count).Select(index => $"Avatars/avatar-{index:00}"))
    {
    }
}
