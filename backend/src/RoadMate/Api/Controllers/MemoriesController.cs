using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Journal.DTOs.Requests;
using RoadMate.Application.Journal.Interfaces;

namespace RoadMate.Api.Controllers;

public class MemoriesController(IMemoryService memoryService) : ApiControllerBase
{
  [HttpGet("trips/{id:guid}/memories")]
  public async Task<IActionResult> List([FromRoute(Name = "id")] Guid tripId, CancellationToken cancellationToken) => Handle(await memoryService.ListAsync(UserId, tripId, cancellationToken));

  [HttpGet("trips/{id:guid}/memories/paged")]
  public async Task<IActionResult> ListPaged([FromRoute(Name = "id")] Guid tripId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken) =>
    Handle(await memoryService.ListPageAsync(UserId, tripId, cursor, limit, cancellationToken));

  /// <remarks>Ảnh/video: xin URL upload ở POST trips/{id}/media/upload-url, upload xong gửi mediaPath ở đây. Server kiểm tra mediaPath thuộc đúng chuyến và (mặc định) file đã tồn tại.</remarks>
  [HttpPost("trips/{id:guid}/memories")]
  public async Task<IActionResult> Add([FromRoute(Name = "id")] Guid tripId, MemoryRequest request, CancellationToken cancellationToken) => HandleCreated(await memoryService.AddAsync(UserId, tripId, request, cancellationToken));

  [HttpPut("memories/{memoryId:guid}")]
  public async Task<IActionResult> Update(Guid memoryId, MemoryRequest request, CancellationToken cancellationToken) => Handle(await memoryService.UpdateAsync(UserId, memoryId, request, cancellationToken));

  [HttpDelete("memories/{memoryId:guid}")]
  public async Task<IActionResult> Delete(Guid memoryId, CancellationToken cancellationToken) => Handle(await memoryService.DeleteAsync(UserId, memoryId, cancellationToken));
}
