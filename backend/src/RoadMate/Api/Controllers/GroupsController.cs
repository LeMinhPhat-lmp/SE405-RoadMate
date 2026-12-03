using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Groups.DTOs.Requests;

namespace RoadMate.Api.Controllers;

/// <remarks>
/// Nhóm phượt (tối đa 10 xe). Thời gian thực bằng polling: vị trí thành viên + tin mới trả kèm
/// <c>POST trips/{id}/heartbeat</c> (cần gắn chuyến vào nhóm bằng <c>PUT trips/{id}/group</c>).
/// </remarks>
public class GroupsController(IGroupService groupService, IGroupMessageService groupMessageService) : ApiControllerBase
{
  [HttpPost("groups")]
  public async Task<IActionResult> Create(CreateGroupRequest request, CancellationToken cancellationToken) => HandleCreated(await groupService.CreateAsync(UserId, request, cancellationToken));

  /// <summary>Vào nhóm bằng mã 6 ký tự. Giới hạn tần suất để chống dò mã.</summary>
  [HttpPost("groups/join")]
  [EnableRateLimiting("public")]
  public async Task<IActionResult> Join(JoinGroupRequest request, CancellationToken cancellationToken) => Handle(await groupService.JoinAsync(UserId, request, cancellationToken));

  [HttpGet("groups")]
  public async Task<IActionResult> ListMine(CancellationToken cancellationToken) => Handle(await groupService.ListMineAsync(UserId, cancellationToken));

  [HttpGet("groups/{id:guid}")]
  public async Task<IActionResult> Get([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) => Handle(await groupService.GetAsync(UserId, groupId, cancellationToken));

  [HttpPost("groups/{id:guid}/leave")]
  public async Task<IActionResult> Leave([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) => Handle(await groupService.LeaveAsync(UserId, groupId, cancellationToken));

  /// <summary>Trưởng đoàn xoá thành viên.</summary>
  [HttpDelete("groups/{id:guid}/members/{memberUserId:guid}")]
  public async Task<IActionResult> RemoveMember([FromRoute(Name = "id")] Guid groupId, Guid memberUserId, CancellationToken cancellationToken) =>
    Handle(await groupService.RemoveMemberAsync(UserId, groupId, memberUserId, cancellationToken));

  [HttpPut("groups/{id:guid}/meeting-point")]
  public async Task<IActionResult> SetMeetingPoint([FromRoute(Name = "id")] Guid groupId, MeetingPointRequest request, CancellationToken cancellationToken) =>
    Handle(await groupService.SetMeetingPointAsync(UserId, groupId, request, cancellationToken));

  /// <summary>Trưởng đoàn bấm xuất phát: bật cảnh báo tụt đoàn.</summary>
  [HttpPost("groups/{id:guid}/start")]
  public async Task<IActionResult> Start([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) => Handle(await groupService.StartAsync(UserId, groupId, cancellationToken));

  [HttpPost("groups/{id:guid}/close")]
  public async Task<IActionResult> Close([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) => Handle(await groupService.CloseAsync(UserId, groupId, cancellationToken));

  /// <summary>Sinh mã mời mới (mã cũ hết hiệu lực).</summary>
  [HttpPost("groups/{id:guid}/code")]
  public async Task<IActionResult> RegenerateCode([FromRoute(Name = "id")] Guid groupId, CancellationToken cancellationToken) => Handle(await groupService.RegenerateCodeAsync(UserId, groupId, cancellationToken));

  /// <summary>Tin nhắn nhóm; <c>since</c> (UTC) chỉ lấy tin mới hơn mốc này.</summary>
  [HttpGet("groups/{id:guid}/messages")]
  public async Task<IActionResult> Messages([FromRoute(Name = "id")] Guid groupId, [FromQuery] DateTime? since, CancellationToken cancellationToken) =>
    Handle(await groupMessageService.ListMessagesAsync(UserId, groupId, since, cancellationToken));

  /// <summary>Tin nhắn nhóm phân trang theo con trỏ (keyset cursor).</summary>
  [HttpGet("groups/{id:guid}/messages/paged")]
  public async Task<IActionResult> MessagesPaged([FromRoute(Name = "id")] Guid groupId, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken) =>
    Handle(await groupMessageService.ListMessagesPageAsync(UserId, groupId, cursor, limit, cancellationToken));

  /// <summary>Gửi tin định sẵn: rest | out_of_fuel | need_help | police. "need_help" còn push cho cả nhóm.</summary>
  [HttpPost("groups/{id:guid}/messages")]
  public async Task<IActionResult> SendMessage([FromRoute(Name = "id")] Guid groupId, SendGroupMessageRequest request, CancellationToken cancellationToken) =>
    HandleCreated(await groupMessageService.SendMessageAsync(UserId, groupId, request, cancellationToken));

  /// <summary>Gắn chuyến của mình vào nhóm (groupId = null để gỡ).</summary>
  [HttpPut("trips/{tripId:guid}/group")]
  public async Task<IActionResult> AttachTrip(Guid tripId, AttachTripRequest request, CancellationToken cancellationToken) =>
    Handle(await groupService.AttachTripAsync(UserId, tripId, request.GroupId, cancellationToken));
}
