namespace Querify.Common.Architecture.Test.IntegrationTests.Shared.Tenancy;

public static class IntegrationTestConnectionStrings
{
    public static string Tenant => CreateNamed("querify-tenant-tests");

    public static string QnA => CreateNamed("querify-qna-tests");

    public static string CreateNamed(string databaseName)
    {
        return $"Data Source=file:{databaseName}?mode=memory&cache=shared";
    }
}
