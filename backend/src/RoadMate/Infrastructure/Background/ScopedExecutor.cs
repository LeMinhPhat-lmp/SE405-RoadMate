using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Infrastructure.Background;

/// <summary>Runs work in a fresh scope (own DbContext/change tracker): a failure in one item cannot poison the next.</summary>
public sealed class ScopedExecutor(IServiceScopeFactory serviceScopeFactory) : IIsolatedExecutor
{
  public async Task RunAsync<TService>(Func<TService, Task> work, CancellationToken cancellationToken) where TService : notnull
  {
    cancellationToken.ThrowIfCancellationRequested();
    await using var serviceScope = serviceScopeFactory.CreateAsyncScope();
    cancellationToken.ThrowIfCancellationRequested();
    await work(serviceScope.ServiceProvider.GetRequiredService<TService>());
  }
}
