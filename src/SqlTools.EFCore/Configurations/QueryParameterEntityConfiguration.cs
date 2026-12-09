using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SqlTools.EFCore.Models;

namespace SqlTools.EFCore.Configurations;

/// <summary>
/// Entity Framework Core configuration for the QueryParameterEntity.
/// </summary>
public class QueryParameterEntityConfiguration : IEntityTypeConfiguration<QueryParameterEntity>
{
    /// <summary>
    /// Configures the QueryParameterEntity for Entity Framework Core.
    /// </summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<QueryParameterEntity> builder)
    {
        builder.ToTable("QueryParameters");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.QueryBreakdownEntityId)
            .IsRequired();

        builder.Property(e => e.ParameterName)
            .HasColumnType("nvarchar(256)")
            .IsRequired();

        builder.Property(e => e.ParameterValue)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(e => e.ParameterTypeName)
            .HasColumnType("nvarchar(256)")
            .IsRequired(false);

        // Create index for faster lookups
        builder.HasIndex(e => new { e.QueryBreakdownEntityId, e.ParameterName })
            .IsUnique();
    }
}
