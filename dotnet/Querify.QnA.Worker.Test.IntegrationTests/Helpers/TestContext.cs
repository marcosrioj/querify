using Querify.Common.Architecture.Test.IntegrationTests.Shared.Database;
using Querify.Common.Architecture.Test.IntegrationTests.Shared.Session;
using Querify.QnA.Common.Persistence.QnADb.DbContext;

namespace Querify.QnA.Worker.Test.IntegrationTests.Helpers;

public sealed class TestContext : IDisposable
{
    private readonly SqliteInMemoryDatabase _database;

    private TestContext(QnADbContext dbContext, IntegrationTestSessionService session, SqliteInMemoryDatabase database)
    {
        DbContext = dbContext;
        SessionService = session;
        _database = database;
    }

    public QnADbContext DbContext { get; }
    public IntegrationTestSessionService SessionService { get; }

    public static TestContext Create()
    {
        var database = new SqliteInMemoryDatabase();
        var session = new IntegrationTestSessionService(Guid.NewGuid(), Guid.Empty, "system:qna-worker");
        var db = SqliteInMemoryDbContextFactory.Create<QnADbContext>(
            database, options => new QnADbContext(options, session));

        return new TestContext(db, session, database);
    }

    public void Dispose()
    {
        DbContext.Dispose();
        _database.Dispose();
    }
}
