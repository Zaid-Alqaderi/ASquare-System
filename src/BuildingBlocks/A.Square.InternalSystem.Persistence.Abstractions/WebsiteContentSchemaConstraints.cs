namespace A.Square.InternalSystem.Persistence.Abstractions;

public static class WebsiteContentSchemaConstraints
{
    public const string DisplayOrderBounds = "display_order >= 0 AND display_order < 1000000";

    public const string SchemaVersionAtLeastOne = "schema_version >= 1";

    public const string PublishedPointersPaired =
        "(published_revision_id IS NULL) = (published_event_id IS NULL)";

    public const string Sha256LowercaseHex =
        "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'";

    public const string ContentChecksumSha256LowercaseHex =
        "content_checksum ~ '^[0-9a-f]{64}$'";

    public const string TypedPublicationActor =
        """
        (
          (
            actor_kind = 'Human'
            AND entra_tenant_id IS NOT NULL
            AND actor_object_id IS NOT NULL
            AND system_actor_code IS NULL
            AND baseline_id IS NULL
            AND baseline_payload_sha256 IS NULL
            AND correlation_id IS NOT NULL
          )
          OR
          (
            actor_kind = 'SystemBaseline'
            AND entra_tenant_id IS NULL
            AND actor_object_id IS NULL
            AND system_actor_code = 'wp14-baseline-migration'
            AND baseline_id IS NOT NULL
            AND baseline_payload_sha256 IS NOT NULL
            AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'
            AND correlation_id IS NOT NULL
          )
        )
        """;

    public const string ImmutableHistorySqlState = "ASQ01";

    public const string ForbidImmutableHistoryFunction = "asq_forbid_mutation_of_immutable_history";
}
