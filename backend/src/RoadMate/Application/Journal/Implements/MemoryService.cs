using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Journal.DTOs.Requests;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Application.Journal.Mappers;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Journal.Implements;

public class MemoryService(ITripRepository tripRepository, IMemoryRepository memoryRepository, IMediaReferenceChecker mediaReferenceChecker, IUnitOfWork unitOfWork, IMediaStorage mediaStorage,
  TimeProvider timeProvider, ILogger<MemoryService> logger) : IMemoryService
{
  public async Task<Result<List<MemoryResponse>>> ListAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    if (await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken) is null) return Errors.TripNotFound;
    return (await memoryRepository.ListByTripAsync(tripId, cancellationToken)).Select(memory => memory.ToDto(mediaStorage)).ToList();
  }

  public async Task<Result<CursorPageResponse<MemoryResponse>>> ListPageAsync(Guid userId, Guid tripId, string? cursor, int? limit, CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    if (await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken) is null) return Errors.TripNotFound;
    var memoryPage = await memoryRepository.ListByTripPageAsync(tripId, cursorPosition, CursorPagination.NormalizeLimit(limit), cancellationToken);
    return new CursorPageResponse<MemoryResponse>(memoryPage.Items.Select(memory => memory.ToDto(mediaStorage)).ToList(), memoryPage.NextCursor, memoryPage.HasMore);
  }

  public async Task<Result<MemoryResponse>> AddAsync(Guid userId, Guid tripId, MemoryRequest request, CancellationToken cancellationToken)
  {
    if (await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken) is null) return Errors.TripNotFound;
    var memoryDraft = request.ToDraft();
    var createMemoryResult = Memory.Create(tripId, memoryDraft, timeProvider.GetUtcNow());
    if (createMemoryResult.IsFailure) return createMemoryResult.Error;
    var mediaCheckResult = await mediaReferenceChecker.CheckAsync(userId, tripId, memoryDraft.Type, memoryDraft.MediaPath, null, cancellationToken);
    if (mediaCheckResult.IsFailure) return mediaCheckResult.Error;
    await memoryRepository.AddAsync(createMemoryResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    logger.LogInformation("Thêm kỷ niệm {MemoryId} ({Type}) vào chuyến {TripId}", createMemoryResult.Value.Id, createMemoryResult.Value.Type, tripId);
    return createMemoryResult.Value.ToDto(mediaStorage);
  }

  public async Task<Result<MemoryResponse>> UpdateAsync(Guid userId, Guid memoryId, MemoryRequest request, CancellationToken cancellationToken)
  {
    var memory = await memoryRepository.GetOwnedAsync(memoryId, userId, cancellationToken);
    if (memory is null) return Errors.MemoryNotFound;
    var memoryDraft = request.ToDraft();
    var mediaCheckResult = await mediaReferenceChecker.CheckAsync(userId, memory.TripId, memoryDraft.Type, memoryDraft.MediaPath, memory.MediaPath, cancellationToken, memory.Type);
    if (mediaCheckResult.IsFailure) return mediaCheckResult.Error;
    var applyResult = memory.ApplyChanges(memoryDraft, timeProvider.GetUtcNow());
    if (applyResult.IsFailure) return applyResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return memory.ToDto(mediaStorage);
  }

  public async Task<Result> DeleteAsync(Guid userId, Guid memoryId, CancellationToken cancellationToken)
  {
    var memory = await memoryRepository.GetOwnedAsync(memoryId, userId, cancellationToken);
    if (memory is null) return Errors.MemoryNotFound;
    memoryRepository.Delete(memory);                  // soft delete; the Storage file is kept (only purged later)
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }
}
