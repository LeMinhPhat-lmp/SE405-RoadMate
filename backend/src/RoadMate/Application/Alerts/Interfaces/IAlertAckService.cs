using RoadMate.Application.Tracking;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Interfaces;

public interface IAlertAckService
{
  Task<Result<AckPreviewResponse>> PreviewAsync(string token, CancellationToken cancellationToken);
  Task<Result<AckResultResponse>> AckAsync(string token, CancellationToken cancellationToken);
}
