// =============================================================================
// PHASE 8 — BACKGROUND WORKER: PROCESS INTERNAL COMMANDS (Infrastructure Layer)
// =============================================================================
// This handler is triggered by a Quartz.NET scheduled job (ProcessInternalCommandsJob)
// that runs on a recurring schedule (e.g. every few seconds).
//
// PURPOSE:
//   Pick up all unprocessed commands from the meetings.InternalCommands table
//   and execute them through the same decorator pipeline as regular commands.
//
// THIS IS HOW ASYNC COMMAND PROCESSING WORKS:
//   1. CommandsScheduler.EnqueueAsync() writes a command to the DB
//   2. This handler reads it back and executes it
//   3. UnitOfWorkCommandHandlerDecorator stamps ProcessedDate = UtcNow after success
//
// RETRY LOGIC:
//   Uses Polly to retry failed commands up to 3 times with increasing delays
//   (1s, 2s, 3s). If all retries fail, the error is recorded in the DB row
//   and the command is marked as processed (with an error) to prevent infinite loops.
//
// COMMANDS PROCESSED HERE (in our MeetingGroup flow):
//   - AcceptMeetingGroupProposalCommand  (Phase 9)
//   - CreateNewMeetingGroupCommand       (Phase 10)
// =============================================================================

using CompanyName.MyMeetings.BuildingBlocks.Application.Data;
using CompanyName.MyMeetings.Modules.Meetings.Application.Configuration.Commands;
using Dapper;
using Newtonsoft.Json;
using Polly;

namespace CompanyName.MyMeetings.Modules.Meetings.Infrastructure.Configuration.Processing.InternalCommands
{
    internal class ProcessInternalCommandsCommandHandler : ICommandHandler<ProcessInternalCommandsCommand>
    {
        private readonly ISqlConnectionFactory _sqlConnectionFactory;

        public ProcessInternalCommandsCommandHandler(
            ISqlConnectionFactory sqlConnectionFactory)
        {
            _sqlConnectionFactory = sqlConnectionFactory;
        }

        public async Task Handle(ProcessInternalCommandsCommand command, CancellationToken cancellationToken)
        {
            var connection = this._sqlConnectionFactory.GetOpenConnection();

            // Query all commands that have not been processed yet (ProcessedDate IS NULL),
            // ordered by EnqueueDate to preserve FIFO execution order.
            const string sql = $"""
                                SELECT 
                                    [Command].[Id] AS [{nameof(InternalCommandDto.Id)}], 
                                    [Command].[Type] AS [{nameof(InternalCommandDto.Type)}], 
                                    [Command].[Data] AS [{nameof(InternalCommandDto.Data)}] 
                                FROM [meetings].[InternalCommands] AS [Command] 
                                WHERE [Command].[ProcessedDate] IS NULL 
                                ORDER BY [Command].[EnqueueDate]
                                """;
            var commands = await connection.QueryAsync<InternalCommandDto>(sql);

            var internalCommandsList = commands.AsList();

            // Polly retry policy: retry up to 3 times with increasing wait times.
            // This handles transient failures (e.g. DB deadlocks, temporary unavailability).
            var policy = Policy
                .Handle<Exception>()
                .WaitAndRetryAsync(new[]
                {
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(3)
                });

            foreach (var internalCommand in internalCommandsList)
            {
                var result = await policy.ExecuteAndCaptureAsync(() => ProcessCommand(internalCommand));

                // If all retries failed, record the error in the DB so the command
                // is not retried indefinitely. The error message helps with debugging.
                if (result.Outcome == OutcomeType.Failure)
                {
                    await connection.ExecuteScalarAsync(
                        """
                        UPDATE [meetings].[InternalCommands] 
                        SET ProcessedDate = @NowDate, Error = @Error 
                        WHERE [Id] = @Id
                        """,
                        new
                        {
                            NowDate = DateTime.UtcNow,
                            Error = result.FinalException.ToString(),
                            internalCommand.Id
                        });
                }
            }
        }

        private async Task ProcessCommand(InternalCommandDto internalCommand)
        {
            // Resolve the command's .NET type from its fully qualified name.
            // This is why CommandsScheduler stores Type = command.GetType().FullName.
            Type type = Assemblies.Application.GetType(internalCommand.Type);

            // Deserialize the JSON payload back into the original command object.
            // dynamic is used because the type is only known at runtime.
            dynamic commandToProcess = JsonConvert.DeserializeObject(internalCommand.Data, type);

            // Execute through the same CommandsExecutor used by MeetingsModule.
            // This means the full decorator pipeline runs again:
            // ValidationDecorator → LoggingDecorator → UnitOfWorkDecorator → real handler
            await CommandsExecutor.Execute(commandToProcess);
        }

        // DTO used only for reading from the DB — not a domain object.
        private class InternalCommandDto
        {
            public Guid Id { get; set; }

            // Fully qualified type name (e.g. "...AcceptMeetingGroupProposalCommand")
            public string Type { get; set; }

            // JSON-serialized command payload
            public string Data { get; set; }
        }
    }
}
