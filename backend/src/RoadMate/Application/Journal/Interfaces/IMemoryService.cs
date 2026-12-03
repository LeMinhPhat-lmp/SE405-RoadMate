using RoadMate.Application.Journal.DTOs.Requests;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Journal.Interfaces;

public interface IMemoryService
{
  Task<Result<List<MemoryResponse>>> ListAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<CursorPageResponse<MemoryResponse>>> ListPageAsync(Guid userId, Guid tripId, string? cursor, int? limit, CancellationToken cancellationToken);
  Task<Result<MemoryResponse>> AddAsync(Guid userId, Guid tripId, MemoryRequest request, CancellationToken cancellationToken);
  Task<Result<MemoryResponse>> UpdateAsync(Guid userId, Guid memoryId, MemoryRequest request, CancellationToken cancellationToken);
  Task<Result> DeleteAsync(Guid userId, Guid memoryId, CancellationToken cancellationToken);
}
