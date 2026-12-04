using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Domain.Social;

public sealed class TripBookmark : Entity
{
  private TripBookmark() { }

  public Guid TripId { get; private set; }
  public Guid UserId { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; }

  public Trip? Trip { get; private set; }
  public User? User { get; private set; }

  public static TripBookmark Create(Guid tripId, Guid userId, DateTimeOffset createdAt) => new()
  {
    Id = Guid.NewGuid(),
    TripId = tripId,
    UserId = userId,
    CreatedAt = createdAt
  };
}
