// =============================================================================
// PHASE 11 — EF CORE MAPPING CONFIGURATION (Infrastructure Layer)
// =============================================================================
// This class tells EF Core how to map the MeetingGroup domain aggregate
// to the meetings.MeetingGroups database table.
//
// KEY TECHNIQUE — MAPPING PRIVATE FIELDS:
//   The MeetingGroup domain entity has all private fields (_name, _description, etc.)
//   to protect its state. EF Core cannot access private fields by default.
//   This configuration uses string-based shadow property names to map them directly.
//   Example: builder.Property<string>("_name").HasColumnName("Name")
//   This lets the domain stay clean while EF Core still persists everything correctly.
//
// OWNED ENTITIES:
//   MeetingGroupLocation is a Value Object — it has no identity of its own.
//   It is mapped as an "owned entity" (OwnsOne) — its properties are stored
//   as columns in the same MeetingGroups table (LocationCity, LocationCountryCode).
//
//   MeetingGroupMember is a child entity — it has its own table (MeetingGroupMembers)
//   but is owned by MeetingGroup. It is mapped as OwnsMany with a foreign key.
//
// This configuration is auto-discovered by MeetingsContext.OnModelCreating()
// via modelBuilder.ApplyConfigurationsFromAssembly(this.GetType().Assembly).
// =============================================================================

using CompanyName.MyMeetings.Modules.Meetings.Domain.MeetingGroups;
using CompanyName.MyMeetings.Modules.Meetings.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Domain.MeetingGroups
{
    internal class MeetingGroupsEntityTypeConfiguration : IEntityTypeConfiguration<MeetingGroup>
    {
        public void Configure(EntityTypeBuilder<MeetingGroup> builder)
        {
            // Maps to the meetings schema, MeetingGroups table.
            builder.ToTable("MeetingGroups", "meetings");

            builder.HasKey(x => x.Id);

            // Map private fields using their exact field names as strings.
            // EF Core uses reflection to access these private fields directly.
            builder.Property<string>("_name").HasColumnName("Name");
            builder.Property<string>("_description").HasColumnName("Description");
            builder.Property<MemberId>("_creatorId").HasColumnName("CreatorId");
            builder.Property<DateTime>("_createDate").HasColumnName("CreateDate");
            builder.Property<DateTime?>("_paymentDateTo").HasColumnName("PaymentDateTo");

            // MeetingGroupLocation is a Value Object — no separate table.
            // Its two properties are stored as columns in the MeetingGroups table.
            builder.OwnsOne<MeetingGroupLocation>("_location", b =>
            {
                b.Property(p => p.City).HasColumnName("LocationCity");
                b.Property(p => p.CountryCode).HasColumnName("LocationCountryCode");
            });

            // MeetingGroupMember is an owned child entity — stored in its own table.
            // The foreign key MeetingGroupId links members back to their group.
            // Composite primary key: (MemberId, MeetingGroupId, JoinedDate) —
            // allows the same member to rejoin after leaving (different JoinedDate).
            builder.OwnsMany<MeetingGroupMember>("_members", y =>
            {
                y.WithOwner().HasForeignKey("MeetingGroupId");
                y.ToTable("MeetingGroupMembers", "meetings");
                y.Property<MemberId>("MemberId");
                y.Property<MeetingGroupId>("MeetingGroupId");
                y.Property<DateTime>("JoinedDate").HasColumnName("JoinedDate");
                y.HasKey("MemberId", "MeetingGroupId", "JoinedDate");

                // Private fields on MeetingGroupMember — mapped the same way.
                y.Property<DateTime?>("_leaveDate").HasColumnName("LeaveDate");
                y.Property<bool>("_isActive").HasColumnName("IsActive");

                // MeetingGroupMemberRole is a Value Object — stored as a single column.
                y.OwnsOne<MeetingGroupMemberRole>("_role", b =>
                {
                    b.Property<string>(x => x.Value).HasColumnName("RoleCode");
                });
            });
        }
    }
}
