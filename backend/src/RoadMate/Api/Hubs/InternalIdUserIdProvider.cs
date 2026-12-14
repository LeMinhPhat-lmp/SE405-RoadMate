using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using RoadMate.Api.Auth;

namespace RoadMate.Api.Hubs;

/// <summary>Maps SignalR <c>Clients.User(userId)</c> to RoadMate's internal user GUID claim (<c>rm_uid</c>).</summary>
public sealed class InternalIdUserIdProvider : IUserIdProvider
{
  public string? GetUserId(HubConnectionContext connection) =>
    connection.User?.FindFirstValue(UserClaims.InternalId);
}
