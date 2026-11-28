using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class TestCaseConfiguration : IEntityTypeConfiguration<TestCase>
{
    public void Configure(EntityTypeBuilder<TestCase> builder)
    {
        builder.ToTable("test_case");
        builder.HasKey(testCase => testCase.Id).HasName("test_case_pkey");
        builder.Property(testCase => testCase.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(testCase => testCase.RuleSetId).HasColumnName("rule_set_id");
        builder.Property(testCase => testCase.Name).HasColumnName("name");
        builder.Property(testCase => testCase.Context)
            .HasColumnName("context")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.ElementConverter, JsonColumns.ElementComparer);
        builder.Property(testCase => testCase.ExpectedDecision).HasColumnName("expected_decision");
        builder.Property(testCase => testCase.UpdatedAt).HasColumnName("updated_at");
        builder.Property(testCase => testCase.UpdatedBy).HasColumnName("updated_by");

        // A unique index, because an EF alternate key would make the name read-only. The initial migration turns it
        // into the unique constraint of the spec.
        builder.HasIndex(testCase => new { testCase.RuleSetId, testCase.Name })
            .IsUnique()
            .HasDatabaseName("test_case_rule_set_id_name_key");

        builder.HasOne<RuleSet>()
            .WithMany()
            .HasForeignKey(testCase => testCase.RuleSetId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("test_case_rule_set_id_fkey");
    }
}
