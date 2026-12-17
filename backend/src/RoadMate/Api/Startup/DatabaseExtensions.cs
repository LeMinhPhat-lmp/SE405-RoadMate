using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RoadMate.Application.Accounts;
using RoadMate.Domain.Users;
using RoadMate.Infrastructure.Persistence;

namespace RoadMate.Api.Startup;

public static class DatabaseExtensions
{
  /// <summary>
  /// Database:AutoMigrate=true (hoặc khoá cũ Database:EnsureCreated=true) -> áp dụng EF Core migrations khi khởi động,
  /// đồng thời seed sẵn tài khoản dev-admin nếu đang chạy Development + Auth:UseDevAuth=true + Admin:SeedDevAdmin=true.
  /// </summary>
  public static void EnsureDatabaseCreatedIfConfigured(this WebApplication webApplication)
  {
    var shouldMigrate = webApplication.Configuration.GetValue<bool>("Database:AutoMigrate")
      || webApplication.Configuration.GetValue<bool>("Database:EnsureCreated");

    using var serviceScope = webApplication.Services.CreateScope();
    var dbContext = serviceScope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (shouldMigrate)
    {
      dbContext.Database.Migrate();
    }

    var isDevAuthEnabled = webApplication.Environment.IsDevelopment()
      && webApplication.Configuration.GetValue<bool>("Auth:UseDevAuth");
    var adminOptions = serviceScope.ServiceProvider.GetRequiredService<IOptions<AdminBootstrapOptions>>().Value;
    if (!isDevAuthEnabled || !adminOptions.SeedDevAdmin) return;

    var timeProvider = serviceScope.ServiceProvider.GetRequiredService<TimeProvider>();
    SeedDevAdmin(dbContext, adminOptions, timeProvider, webApplication.Logger);
  }

  public static void SeedDevAdmin(
    AppDbContext dbContext,
    AdminBootstrapOptions adminOptions,
    TimeProvider timeProvider,
    ILogger? logger = null)
  {
    var uid = string.IsNullOrWhiteSpace(adminOptions.DevAdminUid) ? "dev-admin" : adminOptions.DevAdminUid.Trim();
    var email = string.IsNullOrWhiteSpace(adminOptions.DevAdminEmail) ? "admin@dev.local" : adminOptions.DevAdminEmail.Trim();
    var name = string.IsNullOrWhiteSpace(adminOptions.DevAdminName) ? "RoadMate Dev Admin" : adminOptions.DevAdminName.Trim();
    var now = timeProvider.GetUtcNow();

    var existing = dbContext.Users.IgnoreQueryFilters()
      .FirstOrDefault(u => u.FirebaseUid == uid || (u.Email != null && u.Email.ToLower() == email.ToLower()));

    if (existing is null)
    {
      var devAdmin = User.Create(uid, email, name);
      devAdmin.SetRole(UserRole.Admin, now);
      dbContext.Users.Add(devAdmin);
      dbContext.SaveChanges();
      logger?.LogInformation("[DEV AUTH] Đã tạo sẵn tài khoản Admin: X-Dev-Uid={Uid} ({Email})", uid, email);
      return;
    }

    var changed = false;
    if (existing.IsDeleted)
    {
      existing.Restore();
      changed = true;
    }
    if (existing.IsBanned)
    {
      existing.Unban(now);
      changed = true;
    }
    if (!existing.IsAdmin)
    {
      existing.SetRole(UserRole.Admin, now);
      changed = true;
    }

    if (changed)
    {
      dbContext.SaveChanges();
      logger?.LogInformation("[DEV AUTH] Đã cập nhật quyền Admin cho tài khoản dev: X-Dev-Uid={Uid} ({Email})", existing.FirebaseUid, existing.Email);
    }
    else
    {
      logger?.LogInformation("[DEV AUTH] Tài khoản Admin dev đã sẵn sàng: X-Dev-Uid={Uid} ({Email})", existing.FirebaseUid, existing.Email);
    }
  }
}
