using Microsoft.EntityFrameworkCore;
using SqlTools.EFCore.Configurations;
using SqlTools.EFCore.Models;
using SqlTools.EFCore.Services;

namespace SqlTools.EFCore.Tests;

/// <summary>
/// Test DbContext for in-memory testing of QueryBreakdown entities.
/// </summary>
public class TestDbContext : DbContext
{
    public DbSet<QueryBreakdownEntity> QueryBreakdowns { get; set; } = null!;
    public DbSet<QueryParameterEntity> QueryParameters { get; set; } = null!;
    public DbSet<WithClauseEntity> WithClauses { get; set; } = null!;

    public TestDbContext(DbContextOptions options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigureQueryBreakdownEntities();
    }
}
