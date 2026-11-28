using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class RuleSetVersionConfiguration : IEntityTypeConfiguration<RuleSetVersion>
{
    public void Configure(EntityTypeBuilder<RuleSetVersion> builder)
    {
        builder.ToTable("rule_set_version", table =>
        {
            table.HasCheckConstraint("rule_set_version_version_check", "version > 0");
            table.HasCheckConstraint(
                "rule_set_version_evaluation_mode_check", "evaluation_mode in ('ShortCircuit', 'Full')");
            table.HasCheckConstraint("rule_set_version_status_check", "status in ('Published', 'Retired')");
        });
        builder.HasKey(version => new { version.RuleSetId, version.Version }).HasName("rule_set_version_pkey");
        builder.Property(version => version.RuleSetId).HasColumnName("rule_set_id");
        builder.Property(version => version.Version).HasColumnName("version").ValueGeneratedNever();
        builder.Property(version => version.ContextSchema).HasColumnName("context_schema");
        builder.Property(version => version.EvaluationMode).HasColumnName("evaluation_mode");
        builder.Property(version => version.Expression)
            .HasColumnName("expression")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.ElementConverter, JsonColumns.ElementComparer);
        builder.Property(version => version.Graph)
            .HasColumnName("graph")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.GraphConverter, JsonColumns.GraphComparer);

        // The member name: the engine's query reads it.
        builder.Property(version => version.Status).HasColumnName("status").HasConversion<string>();
        builder.Property(version => version.Comment).HasColumnName("comment");
        builder.Property(version => version.PublishedAt).HasColumnName("published_at");
        builder.Property(version => version.PublishedBy).HasColumnName("published_by");
        builder.Property(version => version.RetiredAt).HasColumnName("retired_at");
        builder.Property(version => version.RetiredBy).HasColumnName("retired_by");

        builder.HasOne<RuleSet>()
            .WithMany()
            .HasForeignKey(version => version.RuleSetId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("rule_set_version_rule_set_id_fkey");
    }
}
