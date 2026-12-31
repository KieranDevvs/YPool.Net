using System;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace YPool.Data;

/// <summary>
/// The YPool database (PostgreSQL, SQL Server or SQLite). Tables and columns use snake_case on every provider; the
/// legacy MySQL names are listed in <c>docs/name-map.md</c>. The few provider differences are in
/// <see cref="ApplyProviderConventions"/>: identity columns, the "now" default, case-sensitive names on SQL Server
/// and UTC timestamps.
/// </summary>
public sealed class YPoolDbContext(DbContextOptions<YPoolDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<SignIn> SignIns => Set<SignIn>();

    public DbSet<PoolProfile> PoolProfiles => Set<PoolProfile>();

    public DbSet<RoomLogin> RoomLogins => Set<RoomLogin>();

    public DbSet<PoolBan> PoolBans => Set<PoolBan>();

    public DbSet<PoolRoom> PoolRooms => Set<PoolRoom>();

    public DbSet<PoolGameRecord> PoolGames => Set<PoolGameRecord>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(account => account.Name);
            entity.Property(account => account.Name).HasMaxLength(Account.NameMaxLength);
            entity.Property(account => account.CreatedAt).HasDefaultValueSql(NowSql);
            entity.Property(account => account.PasswordHash).HasMaxLength(255);
            entity.Property(account => account.RecoveryHash).HasMaxLength(64);
            entity.Property(account => account.SessionToken).HasMaxLength(72);
            entity.Property(account => account.Ip).HasMaxLength(45).HasDefaultValue("0.0.0.0");
            entity.Property(account => account.PoolTableColor).HasMaxLength(16);
            entity.HasOne(account => account.PoolProfile).WithOne(profile => profile.Account).HasForeignKey<PoolProfile>(profile => profile.Name)
                .OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PoolProfile>(entity =>
        {
            entity.ToTable("pool_profiles");
            entity.HasKey(profile => profile.Name);
            entity.Property(profile => profile.Name).HasMaxLength(Account.NameMaxLength);
            entity.Property(profile => profile.Rating).HasDefaultValue(PoolProfile.InitialRating);
            entity.Property(profile => profile.Ip).HasMaxLength(45).HasDefaultValue("0.0.0.0");
            entity.HasIndex(profile => new { profile.Ip, profile.Name });
        });

        model.Entity<SignIn>(entity =>
        {
            entity.ToTable("sign_ins");
            entity.HasKey(signIn => signIn.Token);
            entity.Property(signIn => signIn.Token).HasMaxLength(72);
            entity.Property(signIn => signIn.Name).HasMaxLength(Account.NameMaxLength);
            entity.HasIndex(signIn => signIn.Name);
            entity.HasOne(signIn => signIn.Account).WithMany().HasForeignKey(signIn => signIn.Name).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<RoomLogin>(entity =>
        {
            entity.ToTable("pool_room_logins");
            entity.HasKey(login => new { login.Name, login.Room });
            entity.Property(login => login.Name).HasMaxLength(Account.NameMaxLength);
            entity.Property(login => login.Room).HasMaxLength(64);
            entity.HasOne(login => login.Account).WithMany().HasForeignKey(login => login.Name).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PoolBan>(entity =>
        {
            entity.ToTable("pool_bans");
            entity.HasKey(ban => ban.Name);
            entity.Property(ban => ban.Name).HasMaxLength(Account.NameMaxLength);
            entity.Property(ban => ban.Admin).HasMaxLength(Account.NameMaxLength);
            entity.Property(ban => ban.Ip).HasMaxLength(45);
            entity.HasIndex(ban => ban.Ip);
        });

        model.Entity<PoolRoom>(entity =>
        {
            entity.ToTable("pool_rooms");
            entity.HasKey(room => new { room.Name, room.Country });
            entity.Property(room => room.Name).HasMaxLength(32);
            entity.Property(room => room.Country).HasMaxLength(2);
        });

        model.Entity<PoolGameRecord>(entity =>
        {
            entity.ToTable("pool_games");
            entity.HasKey(game => game.Id);

            if (Database.IsNpgsql())
            {
                entity.Property(game => game.Id).UseIdentityAlwaysColumn();
            }

            // SQL Server: an IDENTITY column; SQLite: INTEGER PRIMARY KEY AUTOINCREMENT (both by convention).
            entity.Property(game => game.PlayedAt).HasDefaultValueSql(NowSql);
            entity.HasIndex(game => game.PlayedAt);
        });

        ApplySnakeCase(model);
        ApplyProviderConventions(model);
    }

    /// <summary>SQL for the current UTC time, as a column default.</summary>
    private string NowSql =>
        Database.IsSqlServer() ? "SYSUTCDATETIME()"
        : Database.IsSqlite() ? "CURRENT_TIMESTAMP"
        : "now()";

    /// <summary>
    /// SQL Server collation for text columns. Its default collations ignore case, so <c>Bob</c> and <c>bob</c>
    /// would be the same account; a binary collation compares exactly, as PostgreSQL, SQLite and C# do.
    /// </summary>
    public const string SqlServerCollation = "Latin1_General_100_BIN2";

    private static readonly ValueConverter<DateTime, DateTime> UtcDateTime =
        new(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private void ApplyProviderConventions(ModelBuilder model)
    {
        if (Database.IsNpgsql())
        {
            return; // timestamptz already reads back as UTC.
        }

        var sqlServer = Database.IsSqlServer();

        foreach (var entity in model.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (sqlServer && property.ClrType == typeof(string))
                {
                    property.SetCollation(SqlServerCollation);
                }

                // SQL Server datetime2 and SQLite text carry no time zone; every timestamp YPool stores is UTC.
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(UtcDateTime);
                }
            }
        }
    }

    private static void ApplySnakeCase(ModelBuilder model)
    {
        foreach (var entity in model.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }

            foreach (var key in entity.GetKeys())
            {
                key.SetName(ToSnakeCase(key.GetName() ?? ""));
            }

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                foreignKey.SetConstraintName(ToSnakeCase(foreignKey.GetConstraintName() ?? ""));
            }

            foreach (var index in entity.GetIndexes())
            {
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName() ?? ""));
            }
        }
    }

    internal static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);

        for (var i = 0; i < name.Length; i++)
        {
            var character = name[i];

            if (char.IsUpper(character))
            {
                if (i > 0 && name[i - 1] != '_' && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(character));
            }
            else
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }
}
