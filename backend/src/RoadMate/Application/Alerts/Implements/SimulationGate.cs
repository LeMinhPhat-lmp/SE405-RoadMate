using Microsoft.Extensions.Options;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Alerts.Implements;

public sealed class SimulationGate(IOptions<DebugOptions> debugOptions) : ISimulationGate
{
  public bool AllowsSend(Alert alert, string phoneNumber) => alert.Simulation switch
  {
    null => true,
    SimulationMode.DryRun => false,
    _ => debugOptions.Value.AllowedPhones.Select(PhoneNumber.Normalize).Contains(phoneNumber),
  };
}
