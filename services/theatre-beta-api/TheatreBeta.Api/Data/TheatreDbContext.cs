using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using NUlid;

namespace TheatreBeta.Api.Data;

public class TheatreDbContext(DbContextOptions<TheatreDbContext> options) : DbContext(options)
{
    public DbSet<Theatre> Theatres => Set<Theatre>();
    public DbSet<Screen> Screens => Set<Screen>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Screening> Screenings => Set<Screening>();
    public DbSet<TicketOrder> TicketOrders => Set<TicketOrder>();
    public DbSet<TicketSeat> TicketSeats => Set<TicketSeat>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Theatre>().Property(x => x.Name).HasMaxLength(100);
        model.Entity<Theatre>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<Screen>().Property(x => x.Name).HasMaxLength(50);
        model.Entity<Screen>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<Seat>().Property(x => x.Label).HasMaxLength(10);
        model.Entity<Seat>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<Movie>().Property(x => x.Title).HasMaxLength(200);
        model.Entity<Movie>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<TicketOrder>().Property(x => x.ClientId).HasMaxLength(200);
        model.Entity<TicketOrder>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<Theatre>().HasIndex(x => x.Name).IsUnique();
        model.Entity<Theatre>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Screen>().HasIndex(x => new { x.TheatreId, x.Name }).IsUnique();
        model.Entity<Screen>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Seat>().HasIndex(x => new { x.ScreenId, x.Label }).IsUnique();
        model.Entity<Seat>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Movie>().HasIndex(x => x.Title).IsUnique();
        model.Entity<Movie>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Screening>().HasIndex(x => new { x.ScreenId, x.StartsAtUtc }).IsUnique();
        model.Entity<Screening>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Screening>().Property(x => x.PublicId).HasMaxLength(26).IsUnicode(false);
        model.Entity<Screening>().HasIndex(x => new { x.StartsAtUtc, x.Id });
        model.Entity<Screening>().Property(x => x.Price).HasPrecision(10, 2);
        model.Entity<TicketOrder>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<TicketOrder>().HasAlternateKey(x => new { x.Id, x.ScreeningId });
        model.Entity<TicketSeat>().HasOne(x => x.Order).WithMany(x => x.Seats)
            .HasForeignKey(x => new { x.OrderId, x.ScreeningId }).HasPrincipalKey(x => new { x.Id, x.ScreeningId });
        model.Entity<TicketSeat>().HasIndex(x => new { x.ScreeningId, x.SeatId }).IsUnique()
            .HasDatabaseName("UX_TicketSeats_Screening_Seat");
        foreach (var foreignKey in model.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TheatreDbContext>
{
    public TheatreDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder().AddUserSecrets<TheatreDbContext>(optional: true)
            .AddEnvironmentVariables().Build();
        var connectionString = configuration.GetConnectionString("Theatre")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Theatre.");
        return new TheatreDbContext(new DbContextOptionsBuilder<TheatreDbContext>().UseSqlServer(connectionString).Options);
    }
}

public abstract class EntityMetadata
{
    public string Status { get; set; } = "Active";
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTimeOffset DateCreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DateUpdatedUtc { get; set; }
}

public sealed class Theatre : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public required string Name { get; set; }
    public required string TimeZoneId { get; set; }
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
}

public sealed class Screen : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public int TheatreId { get; set; }
    public Theatre Theatre { get; set; } = null!;
    public required string Name { get; set; }
    public string Format { get; set; } = "Standard";
}

public sealed class Seat : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public required string Label { get; set; }
    public string Row { get; set; } = "";
    public int Number { get; set; }
    public string Category { get; set; } = "Standard";
    public bool IsAccessible { get; set; }
}

public sealed class Movie : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public required string Title { get; set; }
    public int RuntimeMinutes { get; set; }
    public string Info { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Language { get; set; } = "";
    public DateOnly ReleaseDate { get; set; }
    public string Rating { get; set; } = "";
}

public sealed class Screening : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset EndsAtUtc { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "CAD";
}

public sealed class TicketOrder : EntityMetadata
{
    public int Id { get; set; }
    public string PublicId { get; set; } = Ulid.NewUlid().ToString();
    public int ScreeningId { get; set; }
    public Screening Screening { get; set; } = null!;
    public required string ClientId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public List<TicketSeat> Seats { get; set; } = [];
}

public sealed class TicketSeat : EntityMetadata
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public TicketOrder Order { get; set; } = null!;
    public int ScreeningId { get; set; }
    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;
}
