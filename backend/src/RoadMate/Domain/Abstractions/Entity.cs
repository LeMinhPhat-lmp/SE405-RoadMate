using System.ComponentModel.DataAnnotations.Schema;

namespace RoadMate.Domain.Abstractions;

public abstract class Entity : IHasDomainEvents
{
  private readonly List<IDomainEvent> _domainEvents = [];

  public Guid Id { get; protected set; }

  [NotMapped] public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;
  protected void AddEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
  public void ClearDomainEvents() => _domainEvents.Clear();
}
