using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Domain.Groups;

public sealed class GroupJoinRequest : AuditableEntity, IAggregateRoot
{
  public const int MaxMessageLength = 500;
  public const int MaxBikeSnapshotLength = 120;
  public const int MaxRejectionReasonLength = 300;

  private GroupJoinRequest() { }

  public Guid GroupId { get; private set; }
  public Guid ApplicantId { get; private set; }
  public JoinRequestStatus Status { get; private set; } = JoinRequestStatus.Pending;
  public string? Message { get; private set; }
  public string? BikeSnapshot { get; private set; }
  public Guid? ReviewedByUserId { get; private set; }
  public DateTimeOffset? ReviewedAt { get; private set; }
  public string? RejectionReason { get; private set; }

  public Group? Group { get; private set; }
  public User? Applicant { get; private set; }
  public User? ReviewedByUser { get; private set; }

  public static Result<GroupJoinRequest> CreatePending(Guid groupId, Guid applicantId, string? message, string? bikeSnapshot)
  {
    var normalizedMessage = NormalizeOptionalText(message);
    if (normalizedMessage is { Length: > MaxMessageLength }) return GroupErrors.MessageTooLong;
    var normalizedBikeSnapshot = NormalizeOptionalText(bikeSnapshot);
    if (normalizedBikeSnapshot is { Length: > MaxBikeSnapshotLength }) return GroupErrors.BikeSnapshotTooLong;

    return new GroupJoinRequest
    {
      Id = Guid.NewGuid(),
      GroupId = groupId,
      ApplicantId = applicantId,
      Status = JoinRequestStatus.Pending,
      Message = normalizedMessage,
      BikeSnapshot = normalizedBikeSnapshot
    };
  }

  public static Result<GroupJoinRequest> CreateAutoApproved(Guid groupId, Guid applicantId, string? message, string? bikeSnapshot, DateTimeOffset approvedAt)
  {
    var createResult = CreatePending(groupId, applicantId, message, bikeSnapshot);
    if (createResult.IsFailure) return createResult.Error;

    var joinRequest = createResult.Value;
    joinRequest.Status = JoinRequestStatus.Approved;
    joinRequest.ReviewedAt = approvedAt;
    return joinRequest;
  }

  public Result Approve(Guid reviewerUserId, DateTimeOffset reviewedAt)
  {
    if (Status != JoinRequestStatus.Pending) return GroupErrors.JoinRequestNotPending;
    Status = JoinRequestStatus.Approved;
    ReviewedByUserId = reviewerUserId;
    ReviewedAt = reviewedAt;
    RejectionReason = null;
    Touch(reviewedAt);
    return Result.Success();
  }

  public Result Reject(Guid reviewerUserId, string? reason, DateTimeOffset reviewedAt)
  {
    if (Status != JoinRequestStatus.Pending) return GroupErrors.JoinRequestNotPending;
    var normalizedReason = NormalizeOptionalText(reason);
    if (normalizedReason is { Length: > MaxRejectionReasonLength }) return GroupErrors.RejectionReasonTooLong;

    Status = JoinRequestStatus.Rejected;
    ReviewedByUserId = reviewerUserId;
    ReviewedAt = reviewedAt;
    RejectionReason = normalizedReason;
    Touch(reviewedAt);
    return Result.Success();
  }

  public Result Cancel(Guid actorUserId, DateTimeOffset cancelledAt)
  {
    if (ApplicantId != actorUserId) return GroupErrors.JoinRequestForbidden;
    if (Status != JoinRequestStatus.Pending) return GroupErrors.JoinRequestNotPending;

    Status = JoinRequestStatus.Cancelled;
    Touch(cancelledAt);
    return Result.Success();
  }

  private static string? NormalizeOptionalText(string? rawText)
  {
    if (string.IsNullOrWhiteSpace(rawText)) return null;
    return rawText.Trim();
  }
}
