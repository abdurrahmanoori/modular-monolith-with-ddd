// =============================================================================
// PHASE 6 — DOMAIN EVENTS DISPATCHER (Infrastructure / BuildingBlocks Layer)
// =============================================================================
// Called by UnitOfWork.CommitAsync() BEFORE SaveChanges.
// This is the engine that turns domain events into observable notifications.
//
// TWO THINGS HAPPEN HERE:
//
//   A) IN-PROCESS PUBLISHING via MediatR:
//      Each domain event is published as a MediatR notification.
//      Any INotificationHandler<TDomainEvent> registered in the IoC container
//      will handle it synchronously in the same thread/transaction.
//      Example: MeetingGroupProposedNotificationHandler publishes an IntegrationEvent.
//
//   B) OUTBOX PERSISTENCE for cross-module delivery:
//      Domain event notifications that have a registered IDomainEventNotification<T>
//      wrapper are serialized as JSON and saved to the Outbox table.
//      A background worker (ProcessOutboxJob) later reads these and publishes them
//      to the In-Memory Event Bus so other modules can react.
//      This guarantees at-least-once delivery even if the Event Bus is temporarily unavailable.
//
// FLOW:
//   UnitOfWork.CommitAsync()
//     → DomainEventsDispatcher.DispatchEventsAsync()  ← YOU ARE HERE
//       → mediator.Publish(MeetingGroupProposedDomainEvent)
//         → MeetingGroupProposedNotificationHandler.Handle()
//           → _eventsBus.Publish(MeetingGroupProposedIntegrationEvent)
//             → Administration module receives it
//       → Outbox.Add(OutboxMessage) — serialized notification saved to DB
//     → DbContext.SaveChangesAsync()
// =============================================================================

using Autofac;
using Autofac.Core;
using CompanyName.MyMeetings.BuildingBlocks.Application.Events;
using CompanyName.MyMeetings.BuildingBlocks.Application.Outbox;
using CompanyName.MyMeetings.BuildingBlocks.Domain;
using CompanyName.MyMeetings.BuildingBlocks.Infrastructure.Serialization;
using MediatR;
using Newtonsoft.Json;

namespace CompanyName.MyMeetings.BuildingBlocks.Infrastructure.DomainEventsDispatching
{
    public class DomainEventsDispatcher : IDomainEventsDispatcher
    {
        // MediatR — used to publish domain events to in-process handlers.
        private readonly IMediator _mediator;

        // Autofac scope — used to resolve IDomainEventNotification<T> wrappers
        // for each domain event type (if one is registered).
        private readonly ILifetimeScope _scope;

        // Outbox — used to persist domain event notifications for reliable
        // cross-module delivery via the background Outbox processor.
        private readonly IOutbox _outbox;

        // Collects domain events from all EF Core tracked entities.
        private readonly IDomainEventsAccessor _domainEventsProvider;

        // Maps domain event notification types to their string names for serialization.
        private readonly IDomainNotificationsMapper _domainNotificationsMapper;

        public DomainEventsDispatcher(
            IMediator mediator,
            ILifetimeScope scope,
            IOutbox outbox,
            IDomainEventsAccessor domainEventsProvider,
            IDomainNotificationsMapper domainNotificationsMapper)
        {
            _mediator = mediator;
            _scope = scope;
            _outbox = outbox;
            _domainEventsProvider = domainEventsProvider;
            _domainNotificationsMapper = domainNotificationsMapper;
        }

        public async Task DispatchEventsAsync()
        {
            // Step 1: Collect all domain events from every EF Core tracked entity.
            // For example, after ProposeNew() runs, MeetingGroupProposal has
            // MeetingGroupProposedDomainEvent in its _domainEvents list.
            var domainEvents = _domainEventsProvider.GetAllDomainEvents();

            // Step 2: For each domain event, try to resolve its notification wrapper.
            // A notification wrapper (IDomainEventNotification<T>) is needed to
            // serialize the event into the Outbox for cross-module delivery.
            // Not every domain event has a notification wrapper — only those that
            // need to cross module boundaries.
            List<IDomainEventNotification<IDomainEvent>> domainEventNotifications = [];
            foreach (var domainEvent in domainEvents)
            {
                Type domainEvenNotificationType = typeof(IDomainEventNotification<>);
                var domainNotificationWithGenericType = domainEvenNotificationType.MakeGenericType(domainEvent.GetType());

                // ResolveOptional returns null if no notification wrapper is registered.
                var domainNotification = _scope.ResolveOptional(domainNotificationWithGenericType, new List<Parameter>
                {
                    new NamedParameter("domainEvent", domainEvent),
                    new NamedParameter("id", domainEvent.Id)
                });

                if (domainNotification != null)
                {
                    domainEventNotifications.Add(domainNotification as IDomainEventNotification<IDomainEvent>);
                }
            }

            // Step 3: Clear the events from entities BEFORE publishing.
            // This prevents re-dispatching if something triggers another round.
            _domainEventsProvider.ClearAllDomainEvents();

            // Step 4: Publish each domain event via MediatR (in-process, synchronous).
            // All INotificationHandler<T> implementations for this event type will run now.
            // Example: MeetingGroupProposedNotificationHandler publishes to the Event Bus.
            foreach (var domainEvent in domainEvents)
            {
                await _mediator.Publish(domainEvent);
            }

            // Step 5: Serialize notification wrappers into the Outbox table.
            // These will be picked up by ProcessOutboxJob (Quartz background worker)
            // and published to the In-Memory Event Bus for cross-module delivery.
            // This ensures reliable delivery even if the Event Bus call fails.
            foreach (var domainEventNotification in domainEventNotifications)
            {
                var type = _domainNotificationsMapper.GetName(domainEventNotification.GetType());
                var data = JsonConvert.SerializeObject(domainEventNotification, new JsonSerializerSettings
                {
                    ContractResolver = new AllPropertiesContractResolver()
                });

                var outboxMessage = new OutboxMessage(
                    domainEventNotification.Id,
                    domainEventNotification.DomainEvent.OccurredOn,
                    type,
                    data);

                _outbox.Add(outboxMessage);
            }
        }
    }
}
