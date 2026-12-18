using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TheatreAlpha.Api.Data;

public class TheatreDbContext(DbContextOptions<TheatreDbContext> options) : DbContext(options)
{
    public DbSet<Theatre> Theatres => Set<Theatre>();
    public DbSet<Screen> Screens => Set<Screen>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Showtime> Showtimes => Set<Showtime>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingSeat> BookingSeats => Set<BookingSeat>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Theatre>().HasIndex(x => x.Name).IsUnique();
        model.Entity<Theatre>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Theatre>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Screen>().HasIndex(x => new { x.TheatreId, x.Name }).IsUnique();
        model.Entity<Screen>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Screen>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Seat>().HasIndex(x => new { x.ScreenId, x.Label }).IsUnique();
        model.Entity<Seat>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Seat>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Movie>().HasIndex(x => x.Title).IsUnique();
        model.Entity<Movie>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Movie>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Showtime>().HasIndex(x => new { x.ScreenId, x.StartsAtUtc }).IsUnique();
        model.Entity<Showtime>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Showtime>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Showtime>().HasIndex(x => new { x.StartsAtUtc, x.Id });
        model.Entity<Showtime>().Property(x => x.Price).HasPrecision(10, 2);
        model.Entity<Booking>().Property(x => x.PublicId).HasDefaultValueSql("uuidv7()");
        model.Entity<Booking>().HasIndex(x => x.PublicId).IsUnique();
        model.Entity<Booking>().HasAlternateKey(x => new { x.Id, x.ShowtimeId });
        model.Entity<BookingSeat>().HasOne(x => x.Booking).WithMany(x => x.Seats)
            .HasForeignKey(x => new { x.BookingId, x.ShowtimeId })
            .HasPrincipalKey(x => new { x.Id, x.ShowtimeId });
        model.Entity<BookingSeat>().HasIndex(x => new { x.ShowtimeId, x.SeatId }).IsUnique()
            .HasDatabaseName("ux_booking_seats_showtime_seat");
    }
}

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TheatreDbContext>
{
    public TheatreDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<TheatreDbContext>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = configuration.GetConnectionString("Theatre")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Theatre using user secrets or an environment variable.");
        return new TheatreDbContext(new DbContextOptionsBuilder<TheatreDbContext>()
            .UseNpgsql(connectionString).Options);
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

public class Theatre : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public required string TimeZoneId { get; set; }
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
}

public class Screen : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int TheatreId { get; set; }
    public Theatre Theatre { get; set; } = null!;
    public required string Name { get; set; }
    public string Format { get; set; } = "Standard";
}

public class Seat : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public required string Label { get; set; }
    public string Row { get; set; } = "";
    public int Number { get; set; }
    public string Category { get; set; } = "Standard";
    public bool IsAccessible { get; set; }
}

public class Movie : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public required string Title { get; set; }
    public int RuntimeMinutes { get; set; }
    public string Info { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Language { get; set; } = "";
    public DateOnly ReleaseDate { get; set; }
    public string Rating { get; set; } = "";
}

public class Showtime : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "CAD";
}

public class Booking : EntityMetadata
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public required string ClientId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<BookingSeat> Seats { get; set; } = [];
}

public class BookingSeat : EntityMetadata
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int ShowtimeId { get; set; }
    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;
}
