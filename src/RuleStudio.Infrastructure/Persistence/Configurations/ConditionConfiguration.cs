using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class ConditionConfiguration : IEntityTypeConfiguration<Condition>
{
    public void Configure(EntityTypeBuilder<Condition> builder)
    {
        builder.ToTable("condition", table => table.HasCheckConstraint("condition_id_check", SlugCheck.Id));
        builder.HasKey(condition => condition.Id).HasName("condition_pkey");
        builder.Property(condition => condition.Id).HasColumnName("id");
        builder.Property(condition => condition.Name).HasColumnName("name");
        builder.Property(condition => condition.Description).HasColumnName("description");
        builder.Property(condition => condition.ContextSchema).HasColumnName("context_schema");
        builder.Property(condition => condition.CreatedAt).HasColumnName("created_at");
        builder.Property(condition => condition.CreatedBy).HasColumnName("created_by");
        builder.Property(condition => condition.ArchivedAt).HasColumnName("archived_at");
        builder.Property(condition => condition.ArchivedBy).HasColumnName("archived_by");
    }
}
