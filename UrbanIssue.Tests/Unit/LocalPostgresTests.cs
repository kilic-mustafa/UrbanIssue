using Npgsql;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Tests.Unit;

public class LocalPostgresTests
{
    [Theory]
    [InlineData("localhost", 5432, "urbanissue", true)]
    [InlineData("127.0.0.1", 5432, "urbanissue", true)]
    [InlineData("localhost", 55326, "urbanissue", false)]
    [InlineData("localhost", 5432, "urbanissue_test", false)]
    [InlineData("db.example.org", 5432, "urbanissue", false)]
    public void Starts_only_the_expected_local_cluster(string host, int port, string name, bool expected)
    {
        var settings = new NpgsqlConnectionStringBuilder { Host = host, Port = port, Database = name };
        Assert.Equal(expected, LocalPostgres.IsLocalDefault(settings));
    }
}
