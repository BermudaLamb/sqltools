using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SqlTools.EFCore.Models;

namespace SqlTools.EFCore.Configurations;

/// <summary>
/// Entity Framework Core configuration for the WithClauseEntity.
/// </summary>
public class WithClauseEntityConfiguration : IEntityTypeConfiguration<WithClauseEntity>
{
    /// <summary>
    /// Configures the WithClauseEntity for Entity Framework Core.
    /// </summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<WithClauseEntity> builder)
    {
        builder.ToTable("WithClauses");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.QueryBreakdownEntityId)
            .IsRequired();

        builder.Property(e => e.CteName)
            .HasColumnType("nvarchar(256)")
            .IsRequired();

        builder.Property(e => e.ColumnList)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.CteDefinition)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(e => e.OrderIndex)
            .IsRequired();

        // Create index for ordering and lookups
        builder.HasIndex(e => new { e.QueryBreakdownEntityId, e.OrderIndex });
    }
}
