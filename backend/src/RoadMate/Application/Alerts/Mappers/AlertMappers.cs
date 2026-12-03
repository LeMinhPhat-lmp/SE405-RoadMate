using RoadMate.Application.Alerts.DTOs.Responses;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Mappers;

public static class AlertMappers
{
  public static DeliveryResponse ToDto(this NotificationDelivery delivery) => new(delivery.ContactId, EnumWire.ToWire(delivery.Channel), EnumWire.ToWire(delivery.Status), delivery.Error);
  public static DeliveryResponse ToResponse(this NotificationDelivery delivery) => delivery.ToDto();

  /// <summary>Deliveries/acks are passed explicitly (the aggregate's navigation collections may not be loaded).</summary>
  public static AlertResponse ToDto(this Alert alert, IEnumerable<NotificationDelivery>? deliveries, IEnumerable<AlertAck> acknowledgments) => new(
    alert.Id, alert.TripId, EnumWire.ToWire(alert.Type), EnumWire.ToWire(alert.Status), alert.Lat, alert.Lng, alert.Battery, alert.RepeatCount, alert.CreatedAt,
    alert.ResolvedAt.ToWire(), alert.ResolvedBy is { } resolvedBy ? EnumWire.ToWire(resolvedBy) : null, deliveries?.Select(delivery => delivery.ToDto()).ToList(),
    acknowledgments.Select(acknowledgment => new AlertAckResponse(acknowledgment.ContactId, acknowledgment.AckedAt.ToWire())).ToList(), alert.Simulation is { } simulationMode ? EnumWire.ToWire(simulationMode) : null);
  public static AlertResponse ToResponse(this Alert alert, IEnumerable<NotificationDelivery>? deliveries, IEnumerable<AlertAck> acknowledgments) => alert.ToDto(deliveries, acknowledgments);
}
