using ExpenseTracker.IntegrationTests.Support;
using Npgsql;

namespace ExpenseTracker.IntegrationTests.Auth;

/// <summary>database-design.md section 9 (I-10, I-14, I-15, I-18, I-19): the schema enforces the rules even for direct SQL (AC-23).</summary>
[Collection(PostgresCollection.Name)]
public class DatabaseIntegrityTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<PostgresException> Fails(string sql, params (string, object)[] args)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        return await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
    }

    private Task<long> Exec(string sql, params (string, object)[] args) => Scalar(sql + "; SELECT 1", args);

    private static (string, object)[] User(Guid id, string name = "Asha", string email = "a@x.com") =>
        [("id", id), ("n", name), ("e", email)];

    private const string InsertUser = "INSERT INTO users (id, full_name, email, password_hash) VALUES (@id, @n, @e, 'hash')";

    [Fact] // I-10
    public async Task Emails_are_unique_ignoring_case()
    {
        var suffix = Guid.NewGuid().ToString("N");
        await Exec(InsertUser, User(Guid.NewGuid(), email: $"A-{suffix}@x.com"));
        var ex = await Fails(InsertUser, User(Guid.NewGuid(), email: $"a-{suffix}@x.com"));
        Assert.Equal("23505", ex.SqlState);
        Assert.Equal("ux_users_email", ex.ConstraintName);
    }

    [Theory]
    [InlineData("  padded", "a@x.com", "ck_users_full_name")]
    [InlineData("", "a@x.com", "ck_users_full_name")]
    [InlineData("Ok", "a b@x.com", "ck_users_email")]
    [InlineData("Ok", " a@x.com", "ck_users_email")]
    public async Task User_check_constraints_reject_untrimmed_or_blank_values(string name, string email, string constraint)
    {
        var ex = await Fails(InsertUser, User(Guid.NewGuid(), name, email));
        Assert.Equal("23514", ex.SqlState);
        Assert.Equal(constraint, ex.ConstraintName);
    }

    [Fact]
    public async Task Over_long_name_or_email_is_rejected_by_the_column_type()
    {
        Assert.Equal("22001", (await Fails(InsertUser, User(Guid.NewGuid(), new string('n', 101)))).SqlState);
        Assert.Equal("22001", (await Fails(InsertUser, User(Guid.NewGuid(), "Ok", new string('e', 255)))).SqlState);
    }

    private async Task<Guid> NewUserRow()
    {
        var id = Guid.NewGuid();
        await Exec(InsertUser, User(id, email: $"{id:N}@x.com"));
        return id;
    }

    private const string InsertSession =
        @"INSERT INTO sessions (id, user_id, refresh_token_hash, previous_refresh_token_hash, rotated_at, created_at, last_refreshed_at, expires_at, absolute_expires_at)
          VALUES (@id, @u, @h, @ph, @ra, now(), now(), @exp, @abs)";

    private static (string, object)[] Session(Guid user, byte[]? hash = null, byte[]? prev = null, DateTime? rotated = null, int expDays = 7, int absDays = 30) =>
    [
        ("id", Guid.NewGuid()), ("u", user), ("h", hash ?? Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray()),
        ("ph", (object?)prev ?? DBNull.Value), ("ra", (object?)rotated ?? DBNull.Value),
        ("exp", DateTime.UtcNow.AddDays(expDays)), ("abs", DateTime.UtcNow.AddDays(absDays)),
    ];

    [Fact] // I-14
    public async Task Session_check_constraints()
    {
        var user = await NewUserRow();
        Assert.Equal("ck_sessions_hash_length", (await Fails(InsertSession, Session(user, hash: new byte[20]))).ConstraintName);
        Assert.Equal("ck_sessions_expiry", (await Fails(InsertSession, Session(user, expDays: 31, absDays: 30))).ConstraintName);
        Assert.Equal("ck_sessions_rotation_pair", (await Fails(InsertSession, Session(user, prev: new byte[32]))).ConstraintName);
        Assert.Equal("ck_sessions_rotation_pair", (await Fails(InsertSession, Session(user, rotated: DateTime.UtcNow))).ConstraintName);
        await Exec(InsertSession, Session(user)); // a valid one is accepted
    }

    [Fact] // I-15
    public async Task Two_sessions_cannot_share_a_refresh_hash()
    {
        var user = await NewUserRow();
        var hash = Enumerable.Repeat((byte)7, 32).ToArray();
        await Exec(InsertSession, Session(user, hash: hash));
        var ex = await Fails(InsertSession, Session(user, hash: hash));
        Assert.Equal("ux_sessions_refresh_hash", ex.ConstraintName);
    }

    [Fact] // sessions need a real user
    public async Task Session_for_a_missing_user_is_rejected()
    {
        Assert.Equal("fk_sessions_user", (await Fails(InsertSession, Session(Guid.NewGuid()))).ConstraintName);
    }

    [Fact] // I-18
    public async Task Deleting_a_user_removes_their_sessions()
    {
        var user = await NewUserRow();
        await Exec(InsertSession, Session(user)); await Exec(InsertSession, Session(user));
        Assert.Equal(2, await CountSessions(user));
        await Exec("DELETE FROM users WHERE id = @u", ("u", user));
        Assert.Equal(0, await CountSessions(user));
    }

    [Fact] // I-19 (database level)
    public async Task Concurrent_inserts_of_one_email_leave_exactly_one_row()
    {
        var email = $"race-{Guid.NewGuid():N}@x.com";
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            try { await Exec(InsertUser, User(Guid.NewGuid(), email: i % 2 == 0 ? email : email.ToUpperInvariant())); return true; }
            catch (PostgresException ex) when (ex.SqlState == "23505") { return false; }
        }));
        Assert.Equal(1, outcomes.Count(o => o));
        Assert.Equal(1, await CountUsers(email));
    }
}
