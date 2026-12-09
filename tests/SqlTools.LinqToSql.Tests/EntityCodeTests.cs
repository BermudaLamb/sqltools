using SqlTools.Breakdowns.LinqToSql;
using SqlServerQuery = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#79: the tables a query uses, written as EF Core entities and a DbContext.</summary>
[TestFixture]
public class EntityCodeTests
{
    private static string Entities(string sql) => SqlServerQuery.Parse(sql).ToEntityCode();

    [Test]
    public void Writes_the_joins_example_as_entities_and_DbSets()
    {
        var code = Entities("""
            SELECT c.CustomerId, c.Name, COUNT(o.OrderId) AS OrderCount, SUM(o.Total) AS Revenue
            FROM dbo.Customers c
            INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
            WHERE o.OrderDate >= @since
            GROUP BY c.CustomerId, c.Name
            HAVING SUM(o.Total) > 1000
            ORDER BY Revenue DESC
            """);

        Assert.That(code, Is.EqualTo("""
            using System.ComponentModel.DataAnnotations;
            using System.ComponentModel.DataAnnotations.Schema;
            using Microsoft.EntityFrameworkCore;

            // The tables the query uses, as EF Core entities, with the columns it uses.
            // Each class is partial, so your own file can add the rest. Types are guessed.

            [Table("Customers", Schema = "dbo")]
            public partial class Customer
            {
                [Key]
                public int CustomerId { get; set; } // guessed: joined to o.CustomerId
                public string Name { get; set; } = ""; // guessed: nothing says otherwise
            }

            [Table("Orders", Schema = "dbo")]
            public partial class Order
            {
                [Key]
                public int OrderId { get; set; } // guessed: from its name
                public int CustomerId { get; set; } // guessed: joined to c.CustomerId
                public decimal Total { get; set; } // guessed: summed
                public DateTime OrderDate { get; set; } // guessed: compared to @since, a DateTime
            }

            // db in the LINQ is this context.
            public partial class AppDbContext : DbContext
            {
                public DbSet<Customer> Customers => Set<Customer>();
                public DbSet<Order> Orders => Set<Order>();
            }
            """.ReplaceLineEndings("\n")));
    }

    [TestCase("Customers", "Customer")]
    [TestCase("Categories", "Category")]
    [TestCase("Addresses", "Address")]
    [TestCase("Boxes", "Box")]
    [TestCase("Status", "Status")]
    [TestCase("Staff", "Staff")]
    [TestCase("ORDERS", "ORDER")]
    public void Names_each_class_in_the_singular(string table, string name)
    {
        var code = Entities($"SELECT t.Id FROM {table} t");

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain($"public partial class {name}\n"));
            Assert.That(code, Does.Contain($"public DbSet<{name}> {table} => Set<{name}>();"));
        });
    }

    [Test]
    public void Guesses_types_from_how_each_column_is_used()
    {
        var code = Entities("""
            SELECT p.Id, UPPER(p.Title) AS Title
            FROM Products p
            WHERE p.Code LIKE 'A%'
              AND p.Price * 2 > 10
              AND p.Released > DATEADD(day, -30, GETDATE())
              AND p.Rating BETWEEN 1.5 AND 4.5
              AND p.Kind IN ('a', 'b')
              AND p.Discontinued IS NULL
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    [Key]\n    public int Id { get; set; }"));
            Assert.That(code, Does.Contain("public string Title { get; set; } = \"\"; // guessed: used in UPPER"));
            Assert.That(code, Does.Contain("public string Code { get; set; } = \"\"; // guessed: matched with LIKE"));
            Assert.That(code, Does.Contain("public decimal Price { get; set; } // guessed: used in arithmetic"));
            Assert.That(code, Does.Contain("public DateTime Released { get; set; } // guessed: compared to DATEADD()"));
            Assert.That(code, Does.Contain("public decimal Rating { get; set; } // guessed: between 1.5 and 4.5"));
            Assert.That(code, Does.Contain("public string Kind { get; set; } = \"\"; // guessed: listed with IN ('a', 'b')"));
            Assert.That(code, Does.Contain("public string? Discontinued { get; set; } // guessed: nothing says otherwise; tested for NULL"));
        });
    }

    [Test]
    public void Says_what_it_cannot_place_and_what_has_no_key()
    {
        var code = Entities("SELECT Name, l.Amount FROM Ledger l CROSS JOIN Rates r");

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("// Not placed, as the query doesn't say which table they're in: Name."));
            Assert.That(code, Does.Contain("// No key in the query: add one, or mark the class [Keyless]."));
            Assert.That(code, Does.Contain("[Table(\"Ledger\")]"));
        });
    }

    [Test]
    public void A_CTE_is_a_query_not_a_table()
    {
        var code = Entities("""
            WITH Recent AS (SELECT o.CustomerId FROM Orders o WHERE o.Total > 100)
            SELECT r.CustomerId FROM Recent r
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("public partial class Order\n"));
            Assert.That(code, Does.Not.Contain("class Recent"));
            Assert.That(code, Does.Contain("public int Total { get; set; } // guessed: compared to 100"));
        });
    }

    [Test]
    public void A_PostgreSQL_query_keeps_its_schema()
    {
        var code = SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse("SELECT u.id, u.email FROM public.users u WHERE u.status = 'active'").ToEntityCode();

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("[Table(\"users\", Schema = \"public\")]\npublic partial class User\n"));
            Assert.That(code, Does.Contain("    [Key]\n    public int id { get; set; }"));
            Assert.That(code, Does.Contain("public DbSet<User> users => Set<User>();"));
        });
    }

    [Test]
    public void Throws_for_no_query() =>
        Assert.Throws<ArgumentNullException>(() => QueryCSharp.ToEntityCode(null!));
}
