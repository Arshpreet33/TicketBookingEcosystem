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
        model.Entity<Screen>().HasIndex(x => new { x.TheatreId, x.Name }).IsUnique();
        model.Entity<Seat>().HasIndex(x => new { x.ScreenId, x.Label }).IsUnique();
        model.Entity<Movie>().HasIndex(x => x.Title).IsUnique();
        model.Entity<Showtime>().HasIndex(x => new { x.ScreenId, x.StartsAtUtc }).IsUnique();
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

public class Theatre
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string TimeZoneId { get; set; }
}

public class Screen
{
    public int Id { get; set; }
    public int TheatreId { get; set; }
    public Theatre Theatre { get; set; } = null!;
    public required string Name { get; set; }
}

public class Seat
{
    public int Id { get; set; }
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public required string Label { get; set; }
}

public class Movie
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public int RuntimeMinutes { get; set; }
}

public class Showtime
{
    public int Id { get; set; }
    public int ScreenId { get; set; }
    public Screen Screen { get; set; } = null!;
    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public DateTime StartsAtUtc { get; set; }
}

public class Booking
{
    public int Id { get; set; }
    public int ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public required string ClientId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<BookingSeat> Seats { get; set; } = [];
}

public class BookingSeat
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int ShowtimeId { get; set; }
    public int SeatId { get; set; }
    public Seat Seat { get; set; } = null!;
}
