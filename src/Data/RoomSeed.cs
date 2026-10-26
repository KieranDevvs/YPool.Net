using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace YPool.Data;

/// <summary>
/// The pool rooms a new database starts with: the 277 historical Yahoo Pool rooms from the legacy
/// <c>database_creation.sql</c>, of which the curated 15 are public (<c>sql/set_pool_rooms_curated_visible.sql</c>).
/// </summary>
public static partial class RoomSeed
{
    public static int Count => Rows.Length;

    public static IEnumerable<PoolRoom> CreateRooms() =>
        Rows.Select(row => new PoolRoom
        {
            Name = row.Name,
            Label = row.Label,
            Country = row.Country,
            IsPublic = row.IsPublic,
            // The legacy rows all held "Welcome to room <label>", which the server already sends by default.
            WelcomeMessage = "",
            OccupantCount = 0,
        });

    /// <summary>Adds the rooms when the room table is empty (run by EF Core after migrating).</summary>
    public static async Task SeedAsync(DbContext context, CancellationToken cancellationToken)
    {
        var rooms = context.Set<PoolRoom>();

        if (await rooms.AnyAsync(cancellationToken))
        {
            return;
        }

        rooms.AddRange(CreateRooms());
        await context.SaveChangesAsync(cancellationToken);
    }

    public static void Seed(DbContext context)
    {
        var rooms = context.Set<PoolRoom>();

        if (rooms.Any())
        {
            return;
        }

        rooms.AddRange(CreateRooms());
        context.SaveChanges();
    }
}
