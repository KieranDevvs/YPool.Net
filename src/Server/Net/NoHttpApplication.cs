using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;

namespace YPool.Server.Net;

/// <summary>
/// What a Kestrel server must be started with, for a server whose endpoints speak something other than HTTP: their
/// connections never reach it.
/// </summary>
internal sealed class NoHttpApplication : IHttpApplication<IFeatureCollection>
{
    public IFeatureCollection CreateContext(IFeatureCollection contextFeatures) => contextFeatures;

    public Task ProcessRequestAsync(IFeatureCollection context) => throw new InvalidOperationException("The game port doesn't serve HTTP.");

    public void DisposeContext(IFeatureCollection context, Exception? exception)
    {
    }
}
