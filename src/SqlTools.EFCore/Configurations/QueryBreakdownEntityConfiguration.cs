using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SqlTools.EFCore.Models;

namespace SqlTools.EFCore.Configurations;

/// <summary>
/// Entity Framework Core configuration for the QueryBreakdownEntity.
/// Defines the table structure, relationships, and constraints.
/// </summary>
public class QueryBreakdownEntityConfiguration : IEntityTypeConfiguration<QueryBreakdownEntity>
{
    /// <summary>
    /// Configures the QueryBreakdownEntity for Entity Framework Core.
    /// </summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<QueryBreakdownEntity> builder)
    {
        builder.ToTable("QueryBreakdowns");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Configure SELECT clause
        builder.Property(e => e.SelectClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.SelectClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure FROM clause
        builder.Property(e => e.FromClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.FromClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure WHERE clause
        builder.Property(e => e.WhereClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.WhereClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure GROUP BY clause
        builder.Property(e => e.GroupByClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.GroupByClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure HAVING clause
        builder.Property(e => e.HavingClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.HavingClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure ORDER BY clause
        builder.Property(e => e.OrderByClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.OrderByClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure OFFSET and FETCH clauses (#190, #191)
        builder.Property(e => e.OffsetClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.OffsetClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.FetchClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.FetchClauseComment)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure WITH clause (CTEs)
        builder.Property(e => e.WithClause)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure raw SQL
        builder.Property(e => e.RawSql)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure JSON properties
        builder.Property(e => e.SetupClausesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.FinishClausesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.ParametersJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.BreakdownType)
            .HasMaxLength(512)
            .IsRequired(false);

        builder.Property(e => e.DialectClausesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        // Configure timestamps
        builder.Property(e => e.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.UpdatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships
        builder.HasMany<QueryParameterEntity>()
            .WithOne(p => p.QueryBreakdownEntity)
            .HasForeignKey(p => p.QueryBreakdownEntityId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany<WithClauseEntity>()
            .WithOne(w => w.QueryBreakdownEntity)
            .HasForeignKey(w => w.QueryBreakdownEntityId)
            .OnDelete(DeleteBehavior.Cascade);

        // Create indexes for common queries
        builder.HasIndex(e => e.CreatedAt);
        builder.HasIndex(e => e.UpdatedAt);
    }
}
