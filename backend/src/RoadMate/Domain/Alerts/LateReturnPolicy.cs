namespace RoadMate.Domain.Alerts;

public sealed class LateReturnPolicy : IAlertTypePolicy
{
  public AlertType Type => AlertType.LateReturn;
  public bool NotifiesContacts => true;
  public TimeSpan? RepeatInterval(AlertTiming timing) => timing.Slow;
  public string ReasonText => "chưa về dù đã quá giờ dự kiến";
}
