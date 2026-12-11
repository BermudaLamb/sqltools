using System.Data.Common;
using SqlTools.SqlBreakdown.Utilities;

namespace SqlTools.SqlBreakdown.Tests.Utilities;

/// <summary>
/// <see cref="SqlUtils.GetSqlConnectionString"/> (#118): each name stays one value, whatever it holds.
/// </summary>
[TestFixture]
public class ConnectionStringTests
{
    private static DbConnectionStringBuilder Read(string connectionString) => new() { ConnectionString = connectionString };

    [Test]
    public void Names_the_server_and_database_with_integrated_security()
    {
        var read = Read(SqlUtils.GetSqlConnectionString("sql01", "Sales"));

        Assert.Multiple(() =>
        {
            Assert.That(read["Data Source"], Is.EqualTo("sql01"));
            Assert.That(read["Initial Catalog"], Is.EqualTo("Sales"));
            Assert.That(read["Integrated Security"], Is.EqualTo("SSPI"));
        });
    }

    [Test]
    public void A_name_with_a_semicolon_cannot_add_a_setting()
    {
        var read = Read(SqlUtils.GetSqlConnectionString("sql01", "Sales;User ID=sa;Password=x"));

        Assert.Multiple(() =>
        {
            Assert.That(read["Initial Catalog"], Is.EqualTo("Sales;User ID=sa;Password=x"));
            Assert.That(read.ContainsKey("User ID"), Is.False);
            Assert.That(read.ContainsKey("Password"), Is.False);
        });
    }
}
