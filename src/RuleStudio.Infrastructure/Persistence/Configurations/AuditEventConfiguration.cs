using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RuleStudio.Domain;

namespace RuleStudio.Infrastructure.Persistence.Configurations;

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_event");
        builder.HasKey(audit => audit.Id).HasName("audit_event_pkey");
        builder.Property(audit => audit.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(audit => audit.OccurredAt).HasColumnName("occurred_at");
        builder.Property(audit => audit.Actor).HasColumnName("actor");
        builder.Property(audit => audit.Action).HasColumnName("action").HasConversion<string>();
        builder.Property(audit => audit.EntityType).HasColumnName("entity_type").HasConversion<string>();
        builder.Property(audit => audit.EntityId).HasColumnName("entity_id");
        builder.Property(audit => audit.EntityVersion).HasColumnName("entity_version");
        builder.Property(audit => audit.Details)
            .HasColumnName("details")
            .HasColumnType(JsonColumns.Type)
            .HasConversion(JsonColumns.ElementConverter, JsonColumns.ElementComparer);
        builder.HasIndex(audit => new { audit.EntityType, audit.EntityId, audit.OccurredAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("audit_event_entity_idx");
    }
}
