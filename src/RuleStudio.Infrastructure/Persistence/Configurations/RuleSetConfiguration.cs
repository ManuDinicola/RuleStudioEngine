using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class RuleSetConfiguration : IEntityTypeConfiguration<RuleSet>
{
    public void Configure(EntityTypeBuilder<RuleSet> builder)
    {
        builder.ToTable("rule_set", table => table.HasCheckConstraint("rule_set_id_check", SlugCheck.Id));
        builder.HasKey(ruleSet => ruleSet.Id).HasName("rule_set_pkey");
        builder.Property(ruleSet => ruleSet.Id).HasColumnName("id");
        builder.Property(ruleSet => ruleSet.Name).HasColumnName("name");
        builder.Property(ruleSet => ruleSet.Description).HasColumnName("description");
        builder.Property(ruleSet => ruleSet.ContextSchema).HasColumnName("context_schema");
        builder.Property(ruleSet => ruleSet.CreatedAt).HasColumnName("created_at");
        builder.Property(ruleSet => ruleSet.CreatedBy).HasColumnName("created_by");
        builder.Property(ruleSet => ruleSet.ArchivedAt).HasColumnName("archived_at");
        builder.Property(ruleSet => ruleSet.ArchivedBy).HasColumnName("archived_by");
    }
}
