namespace Ridesharing.Monolith.Rides.Domain;

public sealed class RideEntity
{
    public const int MaxSeats = 8;

    public Guid Id { get; private set; }
    public Guid DriverId { get; private set; }

    // Route saved in the Geo module; labels are copied here for listings and notifications.
    public Guid GeoRouteId { get; private set; }
    public string StartLocationId { get; private set; } = string.Empty;
    public string DestinationLocationId { get; private set; } = string.Empty;
    public string StartLabel { get; private set; } = string.Empty;
    public string DestinationLabel { get; private set; } = string.Empty;

    public DateTimeOffset DepartureAtUtc { get; private set; }
    public int TotalSeats { get; private set; }

    // Decreased atomically in the database when a booking is accepted (RB-04).
    public int AvailableSeats { get; private set; }

    // Informational only; the system handles no payments (RB-08).
    public decimal Price { get; private set; }

    public RideStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private RideEntity()
    {
    }

    public static RideEntity Create(
        Guid driverId,
        RideRoute route,
        DateTimeOffset departureAtUtc,
        int seats,
        decimal price,
        DateTimeOffset now)
    {
        EnsureValidOffer(departureAtUtc, seats, price, now);

        var ride = new RideEntity
        {
            Id = Guid.NewGuid(),
            DriverId = driverId,
            // timestamptz stores UTC; clients may send any offset.
            DepartureAtUtc = departureAtUtc.ToUniversalTime(),
            TotalSeats = seats,
            AvailableSeats = seats,
            Price = price,
            Status = RideStatus.Active,
            CreatedAtUtc = now
        };

        ride.SetRoute(route);
        return ride;
    }

    // RB-01; lets callers validate the offer before saving its route in the Geo module.
    public static void EnsureValidOffer(DateTimeOffset departureAtUtc, int seats, decimal price, DateTimeOffset now)
    {
        EnsureValidDeparture(departureAtUtc, now);
        EnsureValidSeats(seats);
        EnsureValidPrice(price);
    }

    public bool IsDriver(Guid userId)
    {
        return DriverId == userId;
    }

    public bool HasDeparted(DateTimeOffset now)
    {
        return DepartureAtUtc <= now;
    }

    public void EnsureIsDriver(Guid userId)
    {
        if (!IsDriver(userId))
        {
            throw new RidesDomainException(RidesErrorCode.Forbidden, "Only the driver can manage this ride.");
        }
    }

    // RB-03: no booking of own, cancelled or departed rides; RB-02: request can't exceed current availability.
    public void EnsureCanBeRequestedBy(Guid passengerId, int seats, DateTimeOffset now)
    {
        if (IsDriver(passengerId))
        {
            throw new RidesDomainException(RidesErrorCode.OwnRide, "You can't book your own ride.");
        }

        EnsureIsOpenForBookings(now);

        if (seats < 1)
        {
            throw new RidesDomainException(RidesErrorCode.InvalidSeats, "At least one seat must be booked.");
        }

        if (seats > AvailableSeats)
        {
            throw new RidesDomainException(
                RidesErrorCode.NotEnoughSeats,
                $"Only {AvailableSeats} seat(s) are available.");
        }
    }

    public void EnsureIsOpenForBookings(DateTimeOffset now)
    {
        if (Status != RideStatus.Active)
        {
            throw new RidesDomainException(RidesErrorCode.RideNotActive, "The ride is not active.");
        }

        if (HasDeparted(now))
        {
            throw new RidesDomainException(RidesErrorCode.RideDeparted, "The ride has already departed.");
        }
    }

    // RB-06: route, departure and seats are locked once the ride has open bookings; price can always change.
    public void Update(
        RideRoute? route,
        DateTimeOffset? departureAtUtc,
        int? seats,
        decimal? price,
        bool hasOpenBookings,
        DateTimeOffset now)
    {
        EnsureCanUpdate(route is not null, departureAtUtc, seats, hasOpenBookings, now);

        if (departureAtUtc is not null)
        {
            EnsureValidDeparture(departureAtUtc.Value, now);
            DepartureAtUtc = departureAtUtc.Value.ToUniversalTime();
        }

        if (seats is not null)
        {
            EnsureValidSeats(seats.Value);

            // Without open bookings no seats are taken, so availability resets to the new total.
            TotalSeats = seats.Value;
            AvailableSeats = seats.Value;
        }

        if (price is not null)
        {
            EnsureValidPrice(price.Value);
            Price = price.Value;
        }

        if (route is not null)
        {
            SetRoute(route);
        }
    }

    // Lets callers check RB-06 before saving a new route in the Geo module.
    public void EnsureCanUpdate(
        bool changesRoute,
        DateTimeOffset? departureAtUtc,
        int? seats,
        bool hasOpenBookings,
        DateTimeOffset now)
    {
        EnsureIsOpenForBookings(now);

        var changesLockedDetails =
            changesRoute ||
            (departureAtUtc is not null && departureAtUtc != DepartureAtUtc) ||
            (seats is not null && seats != TotalSeats);

        if (changesLockedDetails && hasOpenBookings)
        {
            throw new RidesDomainException(
                RidesErrorCode.RideHasBookings,
                "Route, departure time and seats can't be changed once the ride has bookings.");
        }
    }

    public void Cancel(DateTimeOffset now)
    {
        EnsureIsOpenForBookings(now);
        Status = RideStatus.Cancelled;
    }

    private void SetRoute(RideRoute route)
    {
        GeoRouteId = route.GeoRouteId;
        StartLocationId = route.StartLocationId;
        DestinationLocationId = route.DestinationLocationId;
        StartLabel = route.StartLabel;
        DestinationLabel = route.DestinationLabel;
    }

    // RB-01: departure in the future.
    private static void EnsureValidDeparture(DateTimeOffset departureAtUtc, DateTimeOffset now)
    {
        if (departureAtUtc <= now)
        {
            throw new RidesDomainException(RidesErrorCode.InvalidDeparture, "Departure time must be in the future.");
        }
    }

    // RB-01: at least one seat.
    private static void EnsureValidSeats(int seats)
    {
        if (seats is < 1 or > MaxSeats)
        {
            throw new RidesDomainException(
                RidesErrorCode.InvalidSeats,
                $"Number of seats must be between 1 and {MaxSeats}.");
        }
    }

    private static void EnsureValidPrice(decimal price)
    {
        if (price < 0)
        {
            throw new RidesDomainException(RidesErrorCode.InvalidPrice, "Price can't be negative.");
        }
    }
}
