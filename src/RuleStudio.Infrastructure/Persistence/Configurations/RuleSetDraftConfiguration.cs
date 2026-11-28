using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class RuleSetDraftConfiguration : IEntityTypeConfiguration<RuleSetDraft>
{
    public void Configure(EntityTypeBuilder<RuleSetDraft> builder)
    {
        builder.ToTable("rule_set_draft");
        builder.HasKey(draft => draft.RuleSetId).HasName("rule_set_draft_pkey");
        builder.Property(draft => draft.RuleSetId).HasColumnName("rule_set_id");
        builder.Property(draft => draft.Graph)
            .HasColumnName("graph")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.GraphConverter, JsonColumns.GraphComparer);
        builder.Property(draft => draft.BasedOnVersion).HasColumnName("based_on_version");
        builder.Property(draft => draft.UpdatedAt).HasColumnName("updated_at");
        builder.Property(draft => draft.UpdatedBy).HasColumnName("updated_by");

        // For a uint row version, Npgsql uses the system column xmin: no column is created.
        builder.Property(draft => draft.Version).IsRowVersion();

        builder.HasOne<RuleSet>()
            .WithOne()
            .HasForeignKey<RuleSetDraft>(draft => draft.RuleSetId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("rule_set_draft_rule_set_id_fkey");
    }
}
