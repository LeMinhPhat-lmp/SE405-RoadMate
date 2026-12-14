using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Contacts.DTOs.Requests;
using RoadMate.Application.Contacts.Interfaces;

namespace RoadMate.Api.Controllers;

public class EmergencyContactsController(IEmergencyContactService emergencyContactService, IContactTestService contactTestService) : ApiControllerBase
{
  [HttpGet("emergency-contacts")]
  public async Task<IActionResult> List(CancellationToken cancellationToken) => Handle(await emergencyContactService.ListAsync(UserId, cancellationToken));

  [HttpPost("emergency-contacts")]
  public async Task<IActionResult> Create(ContactRequest request, CancellationToken cancellationToken) => HandleCreated(await emergencyContactService.CreateAsync(UserId, request, cancellationToken));

  [HttpPut("emergency-contacts/{id:guid}")]
  public async Task<IActionResult> Update([FromRoute(Name = "id")] Guid contactId, ContactRequest request, CancellationToken cancellationToken) => Handle(await emergencyContactService.UpdateAsync(UserId, contactId, request, cancellationToken));

  [HttpDelete("emergency-contacts/{id:guid}")]
  public async Task<IActionResult> Delete([FromRoute(Name = "id")] Guid contactId, CancellationToken cancellationToken) => Handle(await emergencyContactService.DeleteAsync(UserId, contactId, cancellationToken));

  /// <remarks>
  /// ⚠ CẦN CẤU HÌNH: mặc định Sms:Provider=log nên chỉ GHI LOG, không có SMS thật. Push chỉ gửi khi có Firebase:CredentialPath
  /// và liên hệ đã liên kết tài khoản (số điện thoại Firebase đã xác thực). Xem docs/SETUP_AND_LIMITATIONS.md.
  /// </remarks>
  [HttpPost("emergency-contacts/{id:guid}/test")]
  [EnableRateLimiting("sms-test")]
  public async Task<IActionResult> Test([FromRoute(Name = "id")] Guid contactId, CancellationToken cancellationToken) => Handle(await contactTestService.TestAsync(UserId, contactId, cancellationToken));
}
