// =============================================================================
// PHASE 11 — REPOSITORY (Infrastructure Layer)
// =============================================================================
// MeetingGroupRepository is the infrastructure implementation of IMeetingGroupRepository.
// It bridges the domain layer and EF Core — the domain only knows the interface,
// never the EF Core implementation.
//
// IMPORTANT:
//   AddAsync() does NOT call SaveChanges.
//   It only tells EF Core to start tracking the entity.
//   SaveChanges is called later by UnitOfWorkCommandHandlerDecorator via UnitOfWork.
//   This keeps the entire command in a single database transaction.
//
// EF CORE TRACKING:
//   When AddAsync(meetingGroup) is called, EF Core marks the entity as "Added".
//   When SaveChangesAsync() runs, EF Core generates INSERT statements for:
//     - meetings.MeetingGroups (the group itself)
//     - meetings.MeetingGroupMembers (the creator as Organizer)
//   The column mapping is defined in MeetingGroupsEntityTypeConfiguration.
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;
using Microsoft.EntityFrameworkCore;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Domain.MeetingGroups
{
    internal class MeetingGroupRepository : IMeetingGroupRepository
    {
        // MeetingsContext is the EF Core DbContext for the Meetings module.
        // It contains DbSet<MeetingGroup> and all other module aggregates.
        private readonly MeetingsContext _meetingsContext;

        internal MeetingGroupRepository(MeetingsContext meetingsContext)
        {
            _meetingsContext = meetingsContext;
        }

        // Registers the new MeetingGroup with EF Core's change tracker.
        // Does NOT save to the database — UnitOfWork.CommitAsync() does that.
        public async Task AddAsync(MeetingGroup meetingGroup)
        {
            await _meetingsContext.MeetingGroups.AddAsync(meetingGroup);
        }

        // Direct commit — used in rare cases outside the decorator pipeline.
        // Normally, UnitOfWork.CommitAsync() is used instead.
        public async Task<int> Commit()
        {
            return await _meetingsContext.SaveChangesAsync();
        }

        // Loads a MeetingGroup by its Id.
        // EF Core reconstructs the entity using the private parameterless constructor
        // and populates private fields via shadow properties defined in
        // MeetingGroupsEntityTypeConfiguration.
        public async Task<MeetingGroup> GetByIdAsync(MeetingGroupId id)
        {
            return await _meetingsContext.MeetingGroups.FirstOrDefaultAsync(x => x.Id == id);
        }
    }
}
