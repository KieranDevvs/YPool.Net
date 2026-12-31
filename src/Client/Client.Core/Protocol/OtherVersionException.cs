using System.IO;
using YPool.Common.Protocol;

namespace YPool.Client.Core.Protocol;

/// <summary>The server speaks another version of the game protocol than this client, which has to be brought up to date.</summary>
public sealed class OtherVersionException(int version)
    : IOException($"The server speaks game protocol version {version}; this client speaks version {GameProtocol.Version}.");
