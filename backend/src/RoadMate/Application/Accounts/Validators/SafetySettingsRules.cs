using FluentValidation;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Accounts.Validators;

/// <summary>Shared FluentValidation rules for profile and per-trip safety settings.</summary>
public static class SafetySettingsRules
{
  public static IRuleBuilderOptions<T, string?> ValidCrashSensitivity<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
    ruleBuilder.Must(sensitivityValue => sensitivityValue is null || EnumWire.TryParse<CrashSensitivity>(sensitivityValue, out _)).WithError(Errors.InvalidSensitivity);

  public static IRuleBuilderOptions<T, int?> ValidIdleMinutes<T>(this IRuleBuilder<T, int?> ruleBuilder) =>
    ruleBuilder.InclusiveBetween(1, 240).WithError(Errors.InvalidIdle);
}
