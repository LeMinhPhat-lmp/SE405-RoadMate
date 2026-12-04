using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;

namespace RoadMate.Domain.Social;

public sealed class TripComment : FullAuditedEntity, IAggregateRoot
{
  public const int MaxContentLength = 1000;

  private TripComment() { }

  public Guid TripId { get; private set; }
  public Guid AuthorId { get; private set; }
  public Guid? ParentCommentId { get; private set; }
  public string Content { get; private set; } = string.Empty;

  public Trip? Trip { get; private set; }
  public User? Author { get; private set; }
  public TripComment? ParentComment { get; private set; }

  public static Result<TripComment> Create(Guid tripId, Guid authorId, Guid? parentCommentId, string content)
  {
    if (string.IsNullOrWhiteSpace(content)) return TripSocialErrors.CommentContentRequired;
    var trimmedContent = content.Trim();
    if (trimmedContent.Length > MaxContentLength) return TripSocialErrors.CommentContentTooLong;

    return new TripComment
    {
      Id = Guid.NewGuid(),
      TripId = tripId,
      AuthorId = authorId,
      ParentCommentId = parentCommentId,
      Content = trimmedContent
    };
  }
}
