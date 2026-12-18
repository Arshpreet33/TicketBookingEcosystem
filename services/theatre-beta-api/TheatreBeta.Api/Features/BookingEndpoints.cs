using NUlid;

namespace TheatreBeta.Api.Features;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/theatres", async (IBookingService service, CancellationToken ct) =>
            Results.Ok(await service.GetTheatresAsync(ct)))
            .WithSummary("List theatres and their public IDs");

        api.MapGet("/screenings", async (
            string theatreId, DateOnly? date, int? page, int? pageSize, IBookingService service, CancellationToken ct) =>
        {
            if (!TryNormalize(theatreId, out var publicTheatreId))
                return Results.BadRequest("Provide a valid theatre ULID in the theatreId query parameter.");
            var actualPage = page ?? 1;
            var size = pageSize ?? 100;
            if (actualPage < 1 || size is < 1 or > 500 || (long)(actualPage - 1) * size > int.MaxValue)
                return Results.BadRequest("Page must be positive and pageSize must be between 1 and 500.");
            if (date == DateOnly.MaxValue)
                return Results.BadRequest("The requested date is out of range.");
            var screenings = await service.GetScreeningsAsync(publicTheatreId, date, actualPage, size, ct);
            return screenings is null ? Results.NotFound("Theatre not found.") : Results.Ok(screenings);
        })
            .WithSummary("List screenings for a theatre")
            .Produces<IReadOnlyList<ScreeningResponse>>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        api.MapGet("/screenings/{screeningId}/availability", async (
            string screeningId, string theatreId, IBookingService service, CancellationToken ct) =>
        {
            if (!TryNormalize(theatreId, out var publicTheatreId) ||
                !TryNormalize(screeningId, out var publicScreeningId))
                return Results.BadRequest("Provide valid theatre and screening ULIDs.");
            var seats = await service.GetAvailabilityAsync(publicTheatreId, publicScreeningId, ct);
            return seats is null ? Results.NotFound() : Results.Ok(new AvailabilityResponse(publicScreeningId, seats));
        })
        .WithSummary("Get seat availability for a theatre screening")
        .Produces<AvailabilityResponse>()
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);

        api.MapPost("/ticket-orders", async (
            string theatreId, CreateOrderRequest request, HttpContext http, IBookingService service, CancellationToken ct) =>
        {
            if (!TryNormalize(theatreId, out var publicTheatreId) ||
                request is null || !TryNormalize(request.ScreeningId, out var publicScreeningId) ||
                request.SeatIds is null || request.SeatIds.Length == 0)
                return Results.BadRequest("Provide valid theatre, screening, and seat ULIDs.");
            var publicSeatIds = new string[request.SeatIds.Length];
            for (var index = 0; index < request.SeatIds.Length; index++)
                if (!TryNormalize(request.SeatIds[index], out publicSeatIds[index]))
                    return Results.BadRequest("Provide valid theatre, screening, and seat ULIDs.");
            if (publicSeatIds.Distinct(StringComparer.Ordinal).Count() != publicSeatIds.Length)
                return Results.BadRequest("Provide distinct seat ULIDs.");

            var clientId = http.User.FindFirst("sub")?.Value;
            if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 200) return Results.Forbid();
            var result = await service.CreateOrderAsync(publicTheatreId, publicScreeningId, publicSeatIds, clientId, ct);
            return result.Status switch
            {
                CreateOrderStatus.NotFound => Results.NotFound("Theatre or screening not found."),
                CreateOrderStatus.Started => Results.BadRequest("The screening has already started."),
                CreateOrderStatus.InvalidSeats => Results.BadRequest("All seats must belong to the screening's screen."),
                CreateOrderStatus.SeatUnavailable => Results.Conflict("One or more seats are already booked."),
                CreateOrderStatus.Created when result.Order is not null =>
                    Results.Created($"/api/ticket-orders/{result.Order.OrderId}?theatreId={Uri.EscapeDataString(publicTheatreId)}", result.Order),
                _ => throw new InvalidOperationException("Unexpected order result.")
            };
        })
        .WithSummary("Create a confirmed ticket order")
        .Produces<OrderResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        api.MapGet("/ticket-orders/{orderId}", async (
            string orderId, string theatreId, HttpContext http, IBookingService service, CancellationToken ct) =>
        {
            if (!TryNormalize(theatreId, out var publicTheatreId) ||
                !TryNormalize(orderId, out var publicOrderId))
                return Results.BadRequest("Provide valid theatre and order ULIDs.");
            var clientId = http.User.FindFirst("sub")?.Value;
            if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 200) return Results.Forbid();
            var order = await service.GetOrderAsync(publicTheatreId, publicOrderId, clientId, ct);
            return order is null ? Results.NotFound() : Results.Ok(order);
        })
        .WithSummary("Get an order created by this client")
        .Produces<OrderResponse>()
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);
    }

    private static bool TryNormalize(string? value, out string normalized)
    {
        if (Ulid.TryParse(value, out var parsed))
        {
            normalized = parsed.ToString();
            return true;
        }
        normalized = string.Empty;
        return false;
    }
}

/// <summary>Seats to book for a screening.</summary>
public sealed record CreateOrderRequest(string? ScreeningId, string[]? SeatIds);
/// <summary>Seat availability for one screening.</summary>
public sealed record AvailabilityResponse(string ScreeningId, IReadOnlyList<SeatResponse> Seats);
