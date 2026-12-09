using SqlTools.Breakdowns.SqlServer;
using SqlTools.EFCore.Models;

namespace SqlTools.EFCore.Abstractions;

/// <summary>
/// Interface for converting between QueryBreakdown and QueryBreakdownEntity for Entity Framework Core integration.
/// </summary>
public interface IQueryBreakdownMapper
{
    /// <summary>
    /// Converts a QueryBreakdown (SQL Tools) to a QueryBreakdownEntity (EF Core).
    /// </summary>
    /// <param name="queryBreakdown">The QueryBreakdown to convert.</param>
    /// <returns>A QueryBreakdownEntity that can be persisted to the database.</returns>
    QueryBreakdownEntity MapToEntity(QueryBreakdown queryBreakdown);

    /// <summary>
    /// Converts a QueryBreakdownEntity (EF Core) back to a QueryBreakdown (SQL Tools).
    /// </summary>
    /// <param name="entity">The QueryBreakdownEntity to convert.</param>
    /// <returns>A QueryBreakdown instance with all clauses and parameters restored.</returns>
    QueryBreakdown MapToDomainModel(QueryBreakdownEntity entity);

    /// <summary>
    /// Converts a QueryBreakdown to a QueryBreakdownEntity with related entities (parameters and WITH clauses).
    /// </summary>
    /// <param name="queryBreakdown">The QueryBreakdown to convert.</param>
    /// <returns>A QueryBreakdownEntity with all related entities populated.</returns>
    (QueryBreakdownEntity Entity, List<QueryParameterEntity> Parameters, List<WithClauseEntity> WithClauses) MapToEntityWithRelations(QueryBreakdown queryBreakdown);

    /// <summary>
    /// Converts a QueryBreakdownEntity with related entities back to a QueryBreakdown.
    /// </summary>
    /// <param name="entity">The QueryBreakdownEntity with navigation properties loaded.</param>
    /// <returns>A fully reconstructed QueryBreakdown instance.</returns>
    QueryBreakdown MapToDomainModelWithRelations(QueryBreakdownEntity entity);
}

