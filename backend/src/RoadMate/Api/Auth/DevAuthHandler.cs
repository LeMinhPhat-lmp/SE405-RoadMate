using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace RoadMate.Api.Auth;

public class DevAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> authenticationOptionsMonitor, ILoggerFactory loggerFactory, UrlEncoder urlEncoder)
  : AuthenticationHandler<AuthenticationSchemeOptions>(authenticationOptionsMonitor, loggerFactory, urlEncoder)
{
  public new const string Scheme = "Dev";

  protected override Task<AuthenticateResult> HandleAuthenticateAsync()
  {
    var firebaseUid = Request.Headers["X-Dev-Uid"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(firebaseUid) && Request.Path.StartsWithSegments("/hubs"))
    {
      firebaseUid = Request.Query["dev_uid"].FirstOrDefault();
    }
    if (string.IsNullOrWhiteSpace(firebaseUid)) return Task.FromResult(AuthenticateResult.NoResult());
    var claims = new List<Claim>
    {
      new(UserClaims.FirebaseUid, firebaseUid), new("sub", firebaseUid),
      new("email", Request.Headers["X-Dev-Email"].FirstOrDefault() ?? $"{firebaseUid}@dev.local"),
      new("name", firebaseUid)
    };
    var phoneNumber = Request.Headers["X-Dev-Phone"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(phoneNumber)) claims.Add(new Claim("phone_number", phoneNumber));
    var devRole = Request.Headers["X-Dev-Role"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(devRole)) claims.Add(new Claim("role", devRole.Trim()));
    var authenticationTicket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme)), Scheme);
    return Task.FromResult(AuthenticateResult.Success(authenticationTicket));
  }
}
