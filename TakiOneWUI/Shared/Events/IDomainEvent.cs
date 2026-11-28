namespace TakiOneWUI.Shared.Events;

public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}
