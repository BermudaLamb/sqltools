using Microsoft.EntityFrameworkCore;
using SqlTools.EFCore.Models;

namespace SqlTools.EFCore.Services;

/// <summary>
/// Extension methods for DbContext to support QueryBreakdown entities.
/// </summary>
public static class DbContextExtensions
{
    /// <summary>
    /// Adds an entity configuration to the ModelBuilder for QueryBreakdown-related entities.
    /// Call this in your DbContext.OnModelCreating method.
    /// </summary>
    /// <param name="modelBuilder">The ModelBuilder instance.</param>
    /// <returns>The ModelBuilder instance for fluent chaining.</returns>
    public static ModelBuilder ConfigureQueryBreakdownEntities(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new Configurations.QueryBreakdownEntityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.QueryParameterEntityConfiguration());
        modelBuilder.ApplyConfiguration(new Configurations.WithClauseEntityConfiguration());

        return modelBuilder;
    }

    /// <summary>
    /// Gets a queryable set of QueryBreakdownEntity instances from the DbContext.
    /// </summary>
    /// <param name="context">The DbContext instance.</param>
    /// <returns>An IQueryable of QueryBreakdownEntity.</returns>
    public static IQueryable<QueryBreakdownEntity> GetQueryBreakdowns(this DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Set<QueryBreakdownEntity>();
    }

    /// <summary>
    /// Gets a queryable set of QueryParameterEntity instances from the DbContext.
    /// </summary>
    /// <param name="context">The DbContext instance.</param>
    /// <returns>An IQueryable of QueryParameterEntity.</returns>
    public static IQueryable<QueryParameterEntity> GetQueryParameters(this DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Set<QueryParameterEntity>();
    }

    /// <summary>
    /// Gets a queryable set of WithClauseEntity instances from the DbContext.
    /// </summary>
    /// <param name="context">The DbContext instance.</param>
    /// <returns>An IQueryable of WithClauseEntity.</returns>
    public static IQueryable<WithClauseEntity> GetWithClauses(this DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Set<WithClauseEntity>();
    }

    /// <summary>
    /// Includes query breakdown related data and returns a single QueryBreakdownEntity by ID.
    /// </summary>
    /// <param name="context">The DbContext instance.</param>
    /// <param name="id">The ID of the QueryBreakdownEntity to retrieve.</param>
    /// <param name="cancellationToken">The token to cancel the operation.</param>
    /// <returns>The QueryBreakdownEntity with related entities included, or null if not found.</returns>
    public static Task<QueryBreakdownEntity?> GetQueryBreakdownWithRelatedDataAsync(this DbContext context, int id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        return GetQueryBreakdownWithRelatedDataCoreAsync(context, id, cancellationToken);
    }

    private static async Task<QueryBreakdownEntity?> GetQueryBreakdownWithRelatedDataCoreAsync(DbContext context, int id, CancellationToken cancellationToken)
    {
        return await context.Set<QueryBreakdownEntity>()
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);
    }
}
