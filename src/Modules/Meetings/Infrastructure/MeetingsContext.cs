// =============================================================================
// PHASE 11 — EF CORE DB CONTEXT (Infrastructure Layer)
// =============================================================================
// MeetingsContext is the EF Core DbContext for the entire Meetings module.
// It is the single point through which all database reads and writes flow
// for this module.
//
// ROLE IN THE FLOW:
//   - MeetingGroupRepository uses _meetingsContext.MeetingGroups to add/query groups
//   - UnitOfWork holds a reference to this context and calls SaveChangesAsync()
//   - DomainEventsAccessor queries this context's ChangeTracker to collect
//     domain events from all tracked entities before committing
//
// SPECIAL DB SETS:
//   - OutboxMessages: stores serialized domain event notifications for reliable
//     cross-module delivery (written by DomainEventsDispatcher)
//   - InternalCommands: stores scheduled commands for async background processing
//     (written by CommandsScheduler, read by ProcessInternalCommandsCommandHandler)
//
// MODEL CONFIGURATION:
//   OnModelCreating() scans this assembly for all IEntityTypeConfiguration<T>
//   implementations and applies them automatically. This includes:
//   - MeetingGroupsEntityTypeConfiguration (maps MeetingGroup + MeetingGroupMember)
//   - And all other entity configurations in the Infrastructure.Domain folder
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Application.Outbox;
using CompanyName.MyMeetings.BuildingBlocks.Infrastructure.InternalCommands;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingCommentingConfigurations;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingComments;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroupProposals;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;
using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingMemberCommentLikes;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Meetings;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members.MemberSubscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure
{
    public class MeetingsContext : DbContext
    {
        // The main aggregate in our flow — maps to meetings.MeetingGroups table.
        public DbSet<MeetingGroup> MeetingGroups { get; set; }

        public DbSet<Meeting> Meetings { get; set; }

        // The proposal aggregate — maps to meetings.MeetingGroupProposals table.
        // Used in Phase 5 (ProposeNew) and Phase 9 (Accept).
        public DbSet<MeetingGroupProposal> MeetingGroupProposals { get; set; }

        // Stores serialized domain event notifications for cross-module delivery.
        // Written by DomainEventsDispatcher, read by ProcessOutboxJob (Quartz).
        public DbSet<OutboxMessage> OutboxMessages { get; set; }

        // Stores scheduled commands for async background processing.
        // Written by CommandsScheduler, read by ProcessInternalCommandsCommandHandler.
        public DbSet<InternalCommand> InternalCommands { get; set; }

        public DbSet<Member> Members { get; set; }

        public DbSet<MemberSubscription> MemberSubscriptions { get; set; }

        public DbSet<MeetingComment> MeetingComments { get; set; }

        public DbSet<MeetingCommentingConfiguration> MeetingCommentingConfigurations { get; set; }

        public DbSet<MeetingMemberCommentLike> MeetingMemberCommentLikes { get; set; }

        private readonly ILoggerFactory _loggerFactory;

        public MeetingsContext(DbContextOptions options, ILoggerFactory loggerFactory)
            : base(options)
        {
            _loggerFactory = loggerFactory;
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // optionsBuilder.UseLoggerFactory(_loggerFactory).EnableSensitiveDataLogging();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            // Scans this assembly for all IEntityTypeConfiguration<T> implementations
            // and applies them. This picks up MeetingGroupsEntityTypeConfiguration
            // and all other entity configurations automatically.
            => modelBuilder.ApplyConfigurationsFromAssembly(this.GetType().Assembly);
    }
}
