// =============================================================================
// PHASE 1 — HTTP REQUEST BODY (API Layer)
// =============================================================================
// This is the very first object that gets populated when a client sends:
//   POST /api/meetings/meetinggroupproposals
//
// ASP.NET Core deserializes the incoming JSON body into this class automatically.
// It is a pure data container — no logic, no validation, no domain knowledge.
// Its only job is to carry the raw HTTP payload into the controller action.
//
// After the controller reads this, it maps these values into a
// ProposeMeetingGroupCommand and the request object is discarded.
// =============================================================================

namespace CompanyName.MyMeetings.API.Modules.Meetings.MeetingGroupProposals
{
    public class ProposeMeetingGroupRequest
    {
        // The display name for the new meeting group (e.g. "Warsaw .NET Developers")
        public string Name { get; set; }

        // A short description of what the group is about
        public string Description { get; set; }

        // The city where the group will primarily meet
        public string LocationCity { get; set; }

        // ISO country code for the group's location (e.g. "PL", "US")
        public string LocationCountryCode { get; set; }
    }
}
