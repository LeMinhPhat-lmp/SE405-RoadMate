namespace RoadMate.Api.Workers;

public static class WorkerIdentity
{
  public static string New(string workerKind) => $"{workerKind}:{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid().ToString("N")[..6]}";
}
