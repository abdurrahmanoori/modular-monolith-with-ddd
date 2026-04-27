// =============================================================================
// PHASE 7 / PHASE 9 — COMMANDS SCHEDULER (Infrastructure Layer)
// =============================================================================
// CommandsScheduler is responsible for persisting commands to the
// meetings.InternalCommands database table for deferred/async execution.
//
// WHY persist to DB instead of executing immediately?
//   This implements the "Transactional Outbox" pattern for commands.
//   By writing the command to the DB in the same transaction as the current
//   operation, we guarantee the command will eventually be executed —
//   even if the process crashes immediately after.
//
// HOW IT WORKS:
//   1. Serializes the command to JSON (using AllPropertiesContractResolver
//      to include private/internal properties)
//   2. Inserts a row into meetings.InternalCommands with:
//      - Id: the command's unique Id
//      - EnqueueDate: current UTC time
//      - Type: fully qualified class name (used to deserialize later)
//      - Data: JSON payload
//      - ProcessedDate: NULL (background worker sets this when done)
//
// USED IN:
//   - MeetingGroupProposalAcceptedIntegrationEventHandler
//     → schedules AcceptMeetingGroupProposalCommand
//   - MeetingGroupProposalAcceptedNotificationHandler
//     → schedules CreateNewMeetingGroupCommand
//
// The Quartz.NET job ProcessInternalCommandsJob runs on a schedule and
// picks up all rows where ProcessedDate IS NULL.
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Application.Data;
using CompanyName.MyMeetings.BuildingBlocks.Infrastructure.Serialization;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using CompanyName.MyMeetings.Modules.Meetings.Application.Contracts;
using Dapper;
using Newtonsoft.Json;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing.InternalCommands
{
    public class CommandsScheduler : ICommandsScheduler
    {
        // Raw SQL connection via Dapper — bypasses EF Core for a direct insert.
        // This is intentional: the insert must be lightweight and not depend on
        // EF Core's change tracker.
        private readonly ISqlConnectionFactory _sqlConnectionFactory;

        public CommandsScheduler(ISqlConnectionFactory sqlConnectionFactory)
        {
            _sqlConnectionFactory = sqlConnectionFactory;
        }

        // Persists a void command (no return value) to the InternalCommands table.
        public async Task EnqueueAsync(ICommand command)
        {
            var connection = this._sqlConnectionFactory.GetOpenConnection();

            // Insert the command as a pending row. ProcessedDate is not set (NULL),
            // which is how the background worker identifies unprocessed commands.
            const string sqlInsert = "INSERT INTO [meetings].[InternalCommands] ([Id], [EnqueueDate] , [Type], [Data]) VALUES " +
                                     "(@Id, @EnqueueDate, @Type, @Data)";

            await connection.ExecuteAsync(sqlInsert, new
            {
                command.Id,
                EnqueueDate = DateTime.UtcNow,

                // Store the full type name so ProcessInternalCommandsCommandHandler
                // can deserialize the JSON back into the correct command type.
                Type = command.GetType().FullName,

                // Serialize ALL properties (including private/internal) so the
                // command can be fully reconstructed when it is processed later.
                Data = JsonConvert.SerializeObject(command, new JsonSerializerSettings
                {
                    ContractResolver = new AllPropertiesContractResolver()
                })
            });
        }

        public Task EnqueueAsync<T>(ICommand<T> command)
        {
            throw new NotImplementedException();
        }
    }
}
