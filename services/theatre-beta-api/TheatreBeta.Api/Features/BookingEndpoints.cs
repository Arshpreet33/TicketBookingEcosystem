namespace TheatreBeta.Api.Features;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/screenings", async (DateOnly? date, int? page, int? pageSize, IBookingService service, CancellationToken ct) =>
        {
            var actualPage = page ?? 1;
            var size = pageSize ?? 100;
            if (actualPage < 1 || size is < 1 or > 500 || (long)(actualPage - 1) * size > int.MaxValue)
                return Results.BadRequest("Page must be positive and pageSize must be between 1 and 500.");
            if (date == DateOnly.MaxValue)
                return Results.BadRequest("The requested date is out of range.");
            return Results.Ok(await service.GetScreeningsAsync(date, actualPage, size, ct));
        })
            .WithSummary("List movie screenings");

        api.MapGet("/screenings/{id:int}/availability", async (int id, IBookingService service, CancellationToken ct) =>
        {
            var seats = await service.GetAvailabilityAsync(id, ct);
            return seats is null ? Results.NotFound() : Results.Ok(new AvailabilityResponse(id, seats));
        })
        .WithSummary("Get seat availability for a screening")
        .Produces<AvailabilityResponse>()
        .Produces(StatusCodes.Status404NotFound);

        api.MapPost("/ticket-orders", async (CreateOrderRequest request, HttpContext http, IBookingService service, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("sub")?.Value;
            if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 200) return Results.Forbid();
            if (request.SeatIds is null || request.SeatIds.Length == 0 ||
                request.SeatIds.Any(id => id <= 0) || request.SeatIds.Distinct().Count() != request.SeatIds.Length)
                return Results.BadRequest("Provide one or more distinct seat IDs.");
            var result = await service.CreateOrderAsync(request.ScreeningId, request.SeatIds, clientId, ct);
            return result.Status switch
            {
                CreateOrderStatus.NotFound => Results.NotFound("Screening not found."),
                CreateOrderStatus.Started => Results.BadRequest("The screening has already started."),
                CreateOrderStatus.InvalidSeats => Results.BadRequest("All seats must belong to the screening's screen."),
                CreateOrderStatus.SeatUnavailable => Results.Conflict("One or more seats are already booked."),
                CreateOrderStatus.Created when result.Order is not null =>
                    Results.Created($"/api/ticket-orders/{result.Order.OrderId}", result.Order),
                _ => throw new InvalidOperationException("Unexpected order result.")
            };
        })
        .WithSummary("Create a confirmed ticket order")
        .Produces<OrderResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        api.MapGet("/ticket-orders/{id:int}", async (int id, HttpContext http, IBookingService service, CancellationToken ct) =>
        {
            var clientId = http.User.FindFirst("sub")?.Value;
            if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 200) return Results.Forbid();
            var order = await service.GetOrderAsync(id, clientId, ct);
            return order is null ? Results.NotFound() : Results.Ok(order);
        })
        .WithSummary("Get an order created by this client")
        .Produces<OrderResponse>()
        .Produces(StatusCodes.Status404NotFound);
    }
}

/// <summary>Seats to book for a screening.</summary>
public sealed record CreateOrderRequest(int ScreeningId, int[]? SeatIds);
/// <summary>Seat availability for one screening.</summary>
public sealed record AvailabilityResponse(int ScreeningId, IReadOnlyList<SeatResponse> Seats);
