using System.ComponentModel.DataAnnotations.Schema;

namespace Promo.Publisher.WhatsApp.Domain._Shared;

public abstract class BaseEntity
{
    private readonly List<BaseEvent> _domainEvents = [];

    public long Id { get; set; }

    [NotMapped] public IReadOnlyCollection<BaseEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void AddDomainEvent(BaseEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    public void RemoveDomainEvent(BaseEvent domainEvent)
    {
        _domainEvents.Remove(domainEvent);
    }

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }
}
