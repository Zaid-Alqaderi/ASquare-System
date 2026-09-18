using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class MeetingTypesPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Meeting_types_are_seeded_including_service_and_booking_fk_exists()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = _testDatabase.CreateDbContext();

        var types = await db.Set<MeetingType>()
            .AsNoTracking()
            .OrderBy(type => type.Code)
            .ToListAsync(cancellationToken);

        Assert.Equal(
            [
                MeetingBookingMeetingTypes.General,
                MeetingBookingMeetingTypes.Partnership,
                MeetingBookingMeetingTypes.Project,
                MeetingBookingMeetingTypes.Service,
            ],
            types.Select(type => type.Code).ToArray());
        Assert.Contains(types, type => type.Id == MeetingTypeSeedIds.Service && type.IsActive);

        await using var connection = new NpgsqlConnection(_testDatabase.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(*)::int
            FROM information_schema.columns
            WHERE table_schema = 'internal'
              AND table_name = 'meeting_bookings'
              AND column_name IN ('meeting_type_id', 'service_request_id');
            """;
        Assert.Equal(2, await command.ExecuteScalarAsync(cancellationToken));

        await using var legacy = connection.CreateCommand();
        legacy.CommandText =
            """
            SELECT COUNT(*)::int
            FROM information_schema.columns
            WHERE table_schema = 'internal'
              AND table_name = 'meeting_bookings'
              AND column_name = 'meeting_type';
            """;
        Assert.Equal(0, await legacy.ExecuteScalarAsync(cancellationToken));
    }
}
