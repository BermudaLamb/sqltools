using SqlTools.Breakdowns.Oracle;

namespace SqlTools.Oracle.Tests;

/// <summary>
/// #170: Oracle INSERT, UPDATE and DELETE breakdowns.
/// </summary>
[TestFixture]
public class DmlBreakdownTests
{
    private static string Lines(string sql) => sql.ReplaceLineEndings("\n");

    [Test]
    public void Insert_Parse_KeepsQuotedNamesAndBracketsInValues()
    {
        var insert = InsertBreakdown.Parse(
            "INSERT INTO hr.\"Employees\" (id, \"Full Name\", hired) VALUES (:id, 'O''Brien, Pat', TO_DATE('2024-01-31', 'YYYY-MM-DD'));");

        Assert.Multiple(() =>
        {
            Assert.That(insert.TableName.Clause, Is.EqualTo("hr.\"Employees\""));
            Assert.That(insert.InsertIntoClause.Clause, Is.EqualTo("id, \"Full Name\", hired"));
            Assert.That(insert.ValuesClause.Clause, Is.EqualTo(":id, 'O''Brien, Pat', TO_DATE('2024-01-31', 'YYYY-MM-DD')"));
            Assert.That(Lines(insert.GetSql()), Does.Contain("VALUES (:id, 'O''Brien, Pat', TO_DATE('2024-01-31', 'YYYY-MM-DD'))"));
        });
    }

    [Test]
    public void Insert_TryParse_WithoutAColumnList_Fails()
    {
        var parsed = InsertBreakdown.TryParse("INSERT INTO t VALUES (1)", out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(error, Does.Contain("INSERT INTO table (columns) VALUES (values)"));
        });
    }

    [Test]
    public void Update_Parse_KeepsTheAlias_AndKeywordsInStringsAndSubqueries()
    {
        var update = UpdateBreakdown.Parse(
            "UPDATE employees e SET e.salary = e.salary * 1.1, e.note = 'SET WHERE' "
            + "WHERE e.dept_id = :dept AND e.id IN (SELECT id FROM bonus WHERE year = 2024)");

        Assert.Multiple(() =>
        {
            Assert.That(update.TableName.Clause, Is.EqualTo("employees e"));
            Assert.That(update.SetClause.Clause, Is.EqualTo("e.salary = e.salary * 1.1, e.note = 'SET WHERE'"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("e.dept_id = :dept AND e.id IN (SELECT id FROM bonus WHERE year = 2024)"));
            Assert.That(update.IsUsingFromClause, Is.False);
        });
    }

    [Test]
    public void Update_Parse_ReadsAQuoteDelimitedStringWhole()
    {
        var update = UpdateBreakdown.Parse("UPDATE employees SET note = q'[it's WHERE (x]', bonus = 1 WHERE id = :id");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(update.SetClause.Clause, Is.EqualTo("note = q'[it's WHERE (x]', bonus = 1"));
            Assert.That(update.WhereClause.Clause, Is.EqualTo("id = :id"));
        }
    }

    [Test]
    public void Update_GetSql_WritesUpdateSetWhere()
    {
        var update = UpdateBreakdown.Parse("UPDATE employees SET bonus = 100 WHERE dept_id = :dept;");

        Assert.That(
            Lines(update.GetSql()),
            Does.Contain("UPDATE \n     employees\nSET \n     bonus = 100\nWHERE \n     dept_id = :dept\n"));
    }

    [TestCase("DELETE FROM employees WHERE id = :id", "employees", "id = :id")]
    [TestCase("DELETE employees e WHERE e.id = :id;", "employees e", "e.id = :id")]
    [TestCase("delete from \"Audit Log\"", "\"Audit Log\"", "")]
    public void Delete_Parse_FromIsOptional(string sql, string table, string where)
    {
        var delete = DeleteBreakdown.Parse(sql);

        Assert.Multiple(() =>
        {
            Assert.That(delete.FromClause.Clause, Is.EqualTo(table));
            Assert.That(delete.WhereClause.Clause, Is.EqualTo(where));
        });
    }

    [Test]
    public void Delete_GetSql_WritesDeleteFrom()
    {
        var delete = DeleteBreakdown.Parse("DELETE employees WHERE id = :id");

        Assert.That(
            Lines(delete.GetSql()),
            Does.Contain("DELETE FROM \n     employees\nWHERE \n     id = :id\n"));
    }
}
