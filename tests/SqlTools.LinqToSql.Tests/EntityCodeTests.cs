using SqlTools.Breakdowns.LinqToSql;
using SqlServerQuery = SqlTools.Breakdowns.SqlServer.QueryBreakdown;

namespace SqlTools.LinqToSql.Tests;

/// <summary>#79: the tables a query uses, written as EF Core entities and (#116) a DbContext.</summary>
[TestFixture]
public class EntityCodeTests
{
    private static string Entities(string sql) => SqlServerQuery.Parse(sql).ToEntityCode();

    private static string Context(string sql) => SqlServerQuery.Parse(sql).ToDbContextCode();

    private const string JoinsExample = """
        SELECT c.CustomerId, c.Name, COUNT(o.OrderId) AS OrderCount, SUM(o.Total) AS Revenue
        FROM dbo.Customers c
        INNER JOIN dbo.Orders o ON o.CustomerId = c.CustomerId
        WHERE o.OrderDate >= @since
        GROUP BY c.CustomerId, c.Name
        HAVING SUM(o.Total) > 1000
        ORDER BY Revenue DESC
        """;

    [Test]
    public void Writes_the_joins_example_as_entities()
    {
        var code = Entities(JoinsExample);

        Assert.That(code, Is.EqualTo("""
            using System.ComponentModel.DataAnnotations;
            using System.ComponentModel.DataAnnotations.Schema;

            // The tables the query uses, as EF Core entities, with the columns it uses.
            // Each class is partial, so your own file can add the rest. Types are guessed.

            [Table("Customers", Schema = "dbo")]
            public partial class Customer
            {
                [Key]
                public int CustomerId { get; set; } // guessed: joined to o.CustomerId
                public string Name { get; set; } = ""; // guessed: nothing says otherwise

                [InverseProperty(nameof(Order.Customer))]
                public List<Order> Orders { get; set; } = []; // guessed: Order.CustomerId is joined to CustomerId
            }

            [Table("Orders", Schema = "dbo")]
            public partial class Order
            {
                [Key]
                public int OrderId { get; set; } // guessed: from its name
                public int CustomerId { get; set; } // guessed: joined to c.CustomerId
                public decimal Total { get; set; } // guessed: summed
                public DateTime OrderDate { get; set; } // guessed: compared to @since, a DateTime

                [ForeignKey(nameof(CustomerId))]
                public Customer Customer { get; set; } = null!; // guessed: CustomerId is joined to Customer.CustomerId
            }
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void Writes_the_joins_example_as_a_DbContext()
    {
        var code = Context(JoinsExample);

        Assert.That(code, Is.EqualTo("""
            using Microsoft.EntityFrameworkCore;

            // db in the LINQ is this context, with a DbSet for each of the query's entities.
            public partial class AppDbContext : DbContext
            {
                public DbSet<Customer> Customers => Set<Customer>();
                public DbSet<Order> Orders => Set<Order>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                    // The relationships the joins suggest; the entities' navigations say the same.
                    modelBuilder.Entity<Order>()
                        .HasOne(o => o.Customer)
                        .WithMany(c => c.Orders)
                        .HasForeignKey(o => o.CustomerId);
                }
            }
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void A_chain_of_joins_gives_each_table_its_relationships()
    {
        var code = Entities("""
            SELECT c.CustomerId, o.OrderId, s.ShipmentId
            FROM Customers c
            JOIN Orders o ON o.CustomerId = c.CustomerId
            JOIN Shipments s ON s.OrderId = o.OrderId
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    public List<Order> Orders { get; set; } = [];"));
            Assert.That(code, Does.Contain("    [ForeignKey(nameof(CustomerId))]\n    public Customer Customer { get; set; } = null!;"));
            Assert.That(code, Does.Contain("    [InverseProperty(nameof(Shipment.Order))]\n    public List<Shipment> Shipments { get; set; } = [];"));
            Assert.That(code, Does.Contain("    [ForeignKey(nameof(OrderId))]\n    public Order Order { get; set; } = null!;"));
        });
    }

    [Test]
    public void A_foreign_key_tested_for_NULL_gives_a_nullable_reference()
    {
        const string sql = """
            SELECT c.CustomerId
            FROM Customers c
            LEFT JOIN Orders o ON o.CustomerId = c.CustomerId
            WHERE o.CustomerId IS NULL
            """;
        var code = Entities(sql);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    public Customer? Customer { get; set; } // guessed: CustomerId is joined to Customer.CustomerId"));
            Assert.That(Context(sql), Does.Contain("            .HasForeignKey(o => o.CustomerId)\n            .IsRequired(false);"));
        });
    }

    [Test]
    public void The_DbContext_maps_each_relationship_in_join_order()
    {
        var code = Context("""
            SELECT c.CustomerId, o.OrderId, s.ShipmentId, e.EmployeeId
            FROM Customers c
            JOIN Orders o ON o.CustomerId = c.CustomerId
            JOIN Shipments s ON s.OrderId = o.OrderId
            JOIN Employees e ON e.EmployeeId = o.EmployeeId
            JOIN Employees m ON e.ManagerId = m.EmployeeId
            """);

        Assert.That(code, Does.Contain("""
                    modelBuilder.Entity<Order>()
                        .HasOne(o => o.Customer)
                        .WithMany(c => c.Orders)
                        .HasForeignKey(o => o.CustomerId);

                    modelBuilder.Entity<Shipment>()
                        .HasOne(s => s.Order)
                        .WithMany(o => o.Shipments)
                        .HasForeignKey(s => s.OrderId);

                    modelBuilder.Entity<Order>()
                        .HasOne(o => o.Employee)
                        .WithMany(e => e.Orders)
                        .HasForeignKey(o => o.EmployeeId);

                    modelBuilder.Entity<Employee>()
                        .HasOne(e => e.Manager)
                        .WithMany(e => e.ManagerEmployees)
                        .HasForeignKey(e => e.ManagerId);
                }
            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void No_relationships_means_no_OnModelCreating() =>
        Assert.That(Context("SELECT p.Id, p.Name FROM Products p"), Does.Not.Contain("OnModelCreating"));

    [Test]
    public void Two_keys_to_one_table_are_two_relationships()
    {
        var code = Entities("""
            SELECT o.OrderId, b.CustomerId
            FROM Orders o
            JOIN Customers b ON o.BillToCustomerId = b.CustomerId
            JOIN Customers s ON o.ShipToCustomerId = s.CustomerId
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    [ForeignKey(nameof(BillToCustomerId))]\n    public Customer BillToCustomer { get; set; } = null!;"));
            Assert.That(code, Does.Contain("    [ForeignKey(nameof(ShipToCustomerId))]\n    public Customer ShipToCustomer { get; set; } = null!;"));
            Assert.That(code, Does.Contain("    [InverseProperty(nameof(Order.BillToCustomer))]\n    public List<Order> BillToCustomerOrders { get; set; } = [];"));
            Assert.That(code, Does.Contain("    [InverseProperty(nameof(Order.ShipToCustomer))]\n    public List<Order> ShipToCustomerOrders { get; set; } = [];"));
        });
    }

    [Test]
    public void A_self_join_relates_the_table_to_itself()
    {
        var code = Entities("""
            SELECT e.EmployeeId, m.EmployeeId AS ManagerEmployeeId
            FROM Employees e
            JOIN Employees m ON e.ManagerId = m.EmployeeId
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    [ForeignKey(nameof(ManagerId))]\n    public Employee Manager { get; set; } = null!;"));
            Assert.That(code, Does.Contain("    [InverseProperty(nameof(Employee.Manager))]\n    public List<Employee> ManagerEmployees { get; set; } = [];"));
        });
    }

    [Test]
    public void Says_when_a_join_is_key_to_key_or_on_no_key()
    {
        var code = Entities("""
            SELECT u.UserId, p.Bio, a.Code, r.Code AS RateCode
            FROM Users u
            JOIN Profiles p ON p.Id = u.UserId
            JOIN Accounts a ON a.Code = u.Region
            JOIN Rates r ON r.Code = a.Code
            """);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("    // UserId is joined to Profile.Id: both keys, so perhaps one-to-one; add the navigation you want."));
            Assert.That(code, Does.Contain("    // Id is joined to User.UserId: both keys, so perhaps one-to-one; add the navigation you want."));
            Assert.That(code, Does.Contain("    // Code is joined to User.Region: neither is a key, so no navigation is guessed."));
            Assert.That(code, Does.Not.Contain("ForeignKey"));
        });
    }

    [TestCase("Orders", "Order")]
    [TestCase("Categories", "Category")]
    [TestCase("Days", "Day")]
    [TestCase("Addresses", "Address")]
    [TestCase("Boxes", "Box")]
    [TestCase("Branches", "Branch")]
    public void Names_each_collection_in_the_plural(string table, string name)
    {
        var code = Entities($"SELECT t.Id, p.Id AS ParentKey FROM {table} t JOIN Parents p ON t.ParentId = p.Id");

        Assert.That(code, Does.Contain($"    public List<{name}> {table} {{ get; set; }} = [];"));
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
            Assert.That(Context($"SELECT t.Id FROM {table} t"), Does.Contain($"public DbSet<{name}> {table} => Set<{name}>();"));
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
        var query = SqlTools.Breakdowns.PostgreSql.QueryBreakdown.Parse("SELECT u.id, u.email FROM public.users u WHERE u.status = 'active'");
        var code = query.ToEntityCode();

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Contain("[Table(\"users\", Schema = \"public\")]\npublic partial class User\n"));
            Assert.That(code, Does.Contain("    [Key]\n    public int id { get; set; }"));
            Assert.That(query.ToDbContextCode(), Does.Contain("public DbSet<User> users => Set<User>();"));
        });
    }

    [Test]
    public void Throws_for_no_query() =>
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => QueryCSharp.ToEntityCode(null!));
            Assert.Throws<ArgumentNullException>(() => QueryCSharp.ToDbContextCode(null!));
        });

    [Test]
    public void A_query_with_no_tables_says_so_in_both()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Entities("SELECT 1 AS One"), Is.EqualTo("// The query reads no tables, so there are no entities to write."));
            Assert.That(Context("SELECT 1 AS One"), Is.EqualTo("// The query reads no tables, so the context has no DbSets to write."));
        });
    }
}
