// =============================================================================
// BUILDING BLOCK — BASE ENTITY (Domain Layer)
// =============================================================================
// Every domain entity in this system inherits from Entity.
// It provides two fundamental DDD capabilities:
//
//   1. DOMAIN EVENTS — Entities can raise domain events to signal that
//      something meaningful happened in the domain.
//      Events are stored in a private list and dispatched AFTER the
//      transaction commits (by DomainEventsDispatcher inside UnitOfWork).
//
//   2. BUSINESS RULE ENFORCEMENT — Entities can check business rules
//      via CheckRule(). If a rule is broken, a BusinessRuleValidationException
//      is thrown immediately, preventing the entity from entering an invalid state.
//
// HOW DOMAIN EVENTS FLOW:
//   Entity.AddDomainEvent(event)
//     → stored in _domainEvents list (in memory only)
//     → UnitOfWork.CommitAsync() is called by UnitOfWorkCommandHandlerDecorator
//       → DomainEventsDispatcher.DispatchEventsAsync()
//         → mediator.Publish(event) → in-process notification handlers run
//         → event serialized into Outbox table for cross-module delivery
//       → DbContext.SaveChangesAsync() → entity saved to DB
// =============================================================================

namespace CompanyName.MyMeetings.BuildingBlocks.Domain
{
    public abstract class Entity
    {
        // Private list — only this entity can add events to it.
        // Initialized lazily (only when the first event is added).
        private List<IDomainEvent> _domainEvents;

        /// <summary>
        /// Domain events occurred.
        /// </summary>
        // Read-only view exposed so DomainEventsAccessor can collect events
        // from all tracked EF Core entities before committing.
        public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents?.AsReadOnly();

        // Called by DomainEventsDispatcher after all events have been dispatched.
        // Prevents the same events from being dispatched twice.
        public void ClearDomainEvents()
        {
            _domainEvents?.Clear();
        }

        /// <summary>
        /// Add domain event.
        /// </summary>
        /// <param name="domainEvent">Domain event.</param>
        // Called inside domain entity methods (e.g. MeetingGroupProposal constructor,
        // MeetingGroupProposal.Accept(), MeetingGroup constructor) to record that
        // something significant happened. The event is NOT published immediately —
        // it waits until UnitOfWork.CommitAsync() is called.
        protected void AddDomainEvent(IDomainEvent domainEvent)
        {
            _domainEvents ??= [];

            this._domainEvents.Add(domainEvent);
        }

        // Enforces a business rule. If the rule is broken (IsBroken() returns true),
        // throws BusinessRuleValidationException with the rule's description.
        // Used in domain methods like MeetingGroupProposal.Accept() to guard
        // against invalid state transitions.
        protected void CheckRule(IBusinessRule rule)
        {
            if (rule.IsBroken())
            {
                throw new BusinessRuleValidationException(rule);
            }
        }
    }
}
