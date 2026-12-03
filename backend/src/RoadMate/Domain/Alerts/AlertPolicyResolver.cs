using RoadMate.Domain.Common;

namespace RoadMate.Domain.Alerts;

public sealed class AlertPolicyResolver : IAlertPolicyResolver
{
  private readonly Dictionary<AlertType, IAlertTypePolicy> _policiesByType;

  public AlertPolicyResolver(IEnumerable<IAlertTypePolicy> policies)
  {
    var policyList = policies.ToList();
    var duplicatePolicyGroup = policyList.GroupBy(policy => policy.Type).FirstOrDefault(policyGroup => policyGroup.Count() > 1);
    if (duplicatePolicyGroup is not null) throw new InvalidOperationException($"Có nhiều hơn một policy cho loại cảnh báo '{duplicatePolicyGroup.Key}'.");
    _policiesByType = policyList.ToDictionary(policy => policy.Type);
    var missingAlertType = EnumWire.Values<AlertType>().FirstOrDefault(alertType => !_policiesByType.ContainsKey(alertType));
    if (_policiesByType.Count != EnumWire.Values<AlertType>().Count) throw new InvalidOperationException($"Thiếu policy cho loại cảnh báo '{missingAlertType}'.");
  }

  public IAlertTypePolicy For(AlertType alertType) => _policiesByType[alertType];

  public static AlertPolicyResolver CreateDefault() => new(DefaultPolicies());

  public static IEnumerable<IAlertTypePolicy> DefaultPolicies() =>
    [new CrashPolicy(), new SosPolicy(), new IdlePolicy(), new LostSignalPolicy(), new LateReturnPolicy(), new LowBatteryPolicy(), new OffRoutePolicy()];
}
