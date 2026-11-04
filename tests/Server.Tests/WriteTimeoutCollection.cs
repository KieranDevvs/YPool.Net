using Xunit;
using YPool.Server.Net;

namespace YPool.Server.Tests;

/// <summary>Tests that change <see cref="LegacyConnection.WriteTimeout"/> don't run alongside each other.</summary>
[CollectionDefinition(nameof(WriteTimeoutCollection))]
public sealed class WriteTimeoutCollection;
