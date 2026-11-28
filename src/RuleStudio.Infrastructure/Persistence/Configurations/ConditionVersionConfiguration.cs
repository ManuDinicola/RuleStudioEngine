using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class ConditionVersionConfiguration : IEntityTypeConfiguration<ConditionVersion>
{
    public void Configure(EntityTypeBuilder<ConditionVersion> builder)
    {
        builder.ToTable(
            "condition_version",
            table => table.HasCheckConstraint("condition_version_version_check", "version > 0"));
        builder.HasKey(version => new { version.ConditionId, version.Version }).HasName("condition_version_pkey");
        builder.Property(version => version.ConditionId).HasColumnName("condition_id");
        builder.Property(version => version.Version).HasColumnName("version").ValueGeneratedNever();
        builder.Property(version => version.Definition)
            .HasColumnName("definition")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.ElementConverter, JsonColumns.ElementComparer);
        builder.Property(version => version.Comment).HasColumnName("comment");
        builder.Property(version => version.CreatedAt).HasColumnName("created_at");
        builder.Property(version => version.CreatedBy).HasColumnName("created_by");

        builder.HasOne<Condition>()
            .WithMany()
            .HasForeignKey(version => version.ConditionId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("condition_version_condition_id_fkey");
    }
}
