using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public static class TypedPublicationEventMapping
{
    public static void MapCommonColumns<T>(
        EntityTypeBuilder<T> builder,
        string tableName,
        Action<EntityTypeBuilder<T>> configureRootAndRevision)
        where T : class
    {
        builder.ToTable(tableName, "internal");
        builder.HasKey("Id");
        builder.Property<Guid>("Id").HasColumnName("id");
        configureRootAndRevision(builder);

        builder.Property<string>("ActorKind")
            .HasColumnName("actor_kind")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property<Guid?>("EntraTenantId")
            .HasColumnName("entra_tenant_id")
            .IsRequired(false);

        builder.Property<Guid?>("ActorObjectId")
            .HasColumnName("actor_object_id")
            .IsRequired(false);

        builder.Property<string?>("SystemActorCode")
            .HasColumnName("system_actor_code")
            .HasMaxLength(64)
            .IsRequired(false);

        builder.Property<string?>("BaselineId")
            .HasColumnName("baseline_id")
            .HasMaxLength(64)
            .IsRequired(false);

        builder.Property<string?>("BaselinePayloadSha256")
            .HasColumnName("baseline_payload_sha256")
            .HasMaxLength(64)
            .IsRequired(false);

        builder.Property<Guid>("CorrelationId")
            .HasColumnName("correlation_id")
            .IsRequired();

        builder.Property<DateTimeOffset>("PublishedAt")
            .HasColumnName("published_at")
            .IsRequired();

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                $"ck_{tableName}_actor_kind",
                "actor_kind IN ('Human', 'SystemBaseline')");
            table.HasCheckConstraint(
                $"ck_{tableName}_actor",
                WebsiteContentSchemaConstraints.TypedPublicationActor);
            table.HasCheckConstraint(
                $"ck_{tableName}_sha256",
                WebsiteContentSchemaConstraints.Sha256LowercaseHex);
        });
    }
}
