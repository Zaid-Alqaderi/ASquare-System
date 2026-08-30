using System.Globalization;
using System.Text;

namespace A.Square.PublicApi.Persistence.ContentBaseline;

/// <summary>
/// Transactional Migration B SQL. Content is dollar-quoted; identifiers are fixed schema names.
/// Failures raise dedicated SQLSTATE codes without echoing content bodies.
/// </summary>
public static class ApplyRedesignedContentBaselineSql
{
    /// <summary>
    /// Full baseline body plus marker. Used only for idempotent manual re-application tests;
    /// EF Migration B invokes <see cref="BuildBaselineBody"/> and <see cref="BuildMarkerInsert"/> separately
    /// with transitional constraint finalization between them.
    /// </summary>
    public static string Build() => BuildBaselineBody() + BuildMarkerInsert();

    /// <summary>
    /// Steps 2–10 of Migration B: preflight through completeness validation. Does not finalize
    /// transitional NOT NULL/CHECK constraints and does not insert the baseline marker.
    /// </summary>
    public static string BuildBaselineBody()
    {
        var checksum = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        var sql = new StringBuilder();
        sql.AppendLine("DO $wp14d$");
        sql.AppendLine("BEGIN");
        AppendExistingMarkerGuard(sql, checksum);
        AppendPreflight(sql);
        AppendEmptyNewRootsGuard(sql);
        AppendRootInserts(sql);
        AppendRevisionsAndChildren(sql, checksum);
        AppendPublicationEvents(sql, checksum);
        AppendPointerUpdates(sql);
        AppendValidation(sql, checksum);
        sql.AppendLine("END");
        sql.AppendLine("$wp14d$;");
        return sql.ToString();
    }

    /// <summary>
    /// Step 12 of Migration B: insert the baseline marker after transitional constraints are finalized.
    /// </summary>
    public static string BuildMarkerInsert()
    {
        var checksum = RedesignedContentBaselineManifest.ComputeContentChecksumHex();
        var sql = new StringBuilder();
        sql.AppendLine("DO $wp14d_marker$");
        sql.AppendLine("BEGIN");
        AppendExistingMarkerGuard(sql, checksum);
        AppendPreMarkerConstraintGuard(sql);
        AppendMarker(sql, checksum);
        sql.AppendLine("END");
        sql.AppendLine("$wp14d_marker$;");
        return sql.ToString();
    }

    private static void AppendExistingMarkerGuard(StringBuilder sql, string checksum)
    {
        sql.AppendLine("  IF EXISTS (");
        sql.AppendLine("    SELECT 1 FROM content_baseline_applications");
        sql.AppendLine($"    WHERE baseline_id = {Q(RedesignedContentBaselineManifest.BaselineId)}");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    IF NOT EXISTS (");
        sql.AppendLine("      SELECT 1 FROM content_baseline_applications");
        sql.AppendLine($"      WHERE baseline_id = {Q(RedesignedContentBaselineManifest.BaselineId)}");
        sql.AppendLine($"        AND content_checksum = {Q(checksum)}");
        sql.AppendLine($"        AND system_actor_code = {Q(RedesignedContentBaselineManifest.SystemActorCode)}");
        sql.AppendLine($"        AND migration_correlation_id = {U(RedesignedContentBaselineManifest.CorrelationId)}");
        sql.AppendLine("    ) THEN");
        sql.AppendLine("      RAISE EXCEPTION 'WP14D marker: inconsistent-marker' USING ERRCODE = 'ASQ70';");
        sql.AppendLine("    END IF;");
        AppendAppliedBaselineStateGuard(sql);
        sql.AppendLine("    RETURN;");
        sql.AppendLine("  END IF;");
    }

    private static void AppendAppliedBaselineStateGuard(StringBuilder sql)
    {
        sql.AppendLine("  IF (SELECT COUNT(*) FROM contact_channels) <> 2");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_catalogs) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_catalogs) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_catalogs) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM company_profile_revisions) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_revisions) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_revisions) <> 18");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM company_profile_publication_events) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM company_profile WHERE published_revision_id IS NULL) <> 0");
        sql.AppendLine("  THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D marker: inconsistent-baseline-state' USING ERRCODE = 'ASQ71';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendPreMarkerConstraintGuard(StringBuilder sql)
    {
        sql.AppendLine("  IF EXISTS (");
        sql.AppendLine("    SELECT 1 FROM information_schema.columns");
        sql.AppendLine("    WHERE table_schema = 'public'");
        sql.AppendLine("      AND table_name = 'departments'");
        sql.AppendLine("      AND column_name = 'public_route_key'");
        sql.AppendLine("      AND is_nullable = 'YES'");
        sql.AppendLine("  ) OR EXISTS (");
        sql.AppendLine("    SELECT 1 FROM information_schema.columns");
        sql.AppendLine("    WHERE table_schema = 'public'");
        sql.AppendLine("      AND table_name = 'department_revisions'");
        sql.AppendLine("      AND column_name = 'leadership_paragraph'");
        sql.AppendLine("      AND is_nullable = 'YES'");
        sql.AppendLine("  ) OR EXISTS (");
        sql.AppendLine("    SELECT 1 FROM information_schema.columns");
        sql.AppendLine("    WHERE table_schema = 'public'");
        sql.AppendLine("      AND table_name = 'contact_channels'");
        sql.AppendLine("      AND column_name = 'canonical_channel_key'");
        sql.AppendLine("      AND is_nullable = 'YES'");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D marker: constraints-not-finalized' USING ERRCODE = 'ASQ72';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF NOT EXISTS (");
        sql.AppendLine("    SELECT 1 FROM pg_constraint");
        sql.AppendLine("    WHERE conname = 'ck_departments_public_route_key'");
        sql.AppendLine("      AND pg_get_constraintdef(oid) NOT LIKE '%IS NULL%'");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D marker: route-key-check-not-finalized' USING ERRCODE = 'ASQ73';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendPreflight(StringBuilder sql)
    {
        sql.AppendLine("  IF NOT EXISTS (SELECT 1 FROM company_profile WHERE id = " + U(RedesignedContentBaselineManifest.CompanyProfileId) + ") THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: company-profile-missing' USING ERRCODE = 'ASQ20';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF (SELECT COUNT(*) FROM company_profile) <> 1 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: company-profile-unexpected' USING ERRCODE = 'ASQ22';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF NOT EXISTS (");
        sql.AppendLine("    SELECT 1 FROM company_profile");
        sql.AppendLine("    WHERE id = " + U(RedesignedContentBaselineManifest.CompanyProfileId));
        sql.AppendLine("      AND name = " + Q(RedesignedContentBaselineManifest.CompanyName));
        sql.AppendLine("      AND tagline = " + Q(RedesignedContentBaselineManifest.CompanyTagline));
        sql.AppendLine("      AND definition = " + Q(RedesignedContentBaselineManifest.CompanyDefinition));
        sql.AppendLine("      AND story = " + Q(RedesignedContentBaselineManifest.CompanyStory));
        sql.AppendLine("      AND mission = " + Q(RedesignedContentBaselineManifest.LegacyMission));
        sql.AppendLine("      AND vision = " + Q(RedesignedContentBaselineManifest.CompanyVision));
        sql.AppendLine("      AND values_json = " + Q(RedesignedContentBaselineManifest.LegacyValuesJson) + "::jsonb");
        sql.AppendLine("      AND is_published = TRUE");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: company-profile-changed' USING ERRCODE = 'ASQ21';");
        sql.AppendLine("  END IF;");

        AppendDepartmentFingerprint(
            sql,
            RedesignedContentBaselineManifest.ItDepartmentId,
            "IT Solutions",
            "it-solutions",
            "Technology solutions that help organizations plan, build, and operate digital products.",
            "IT Solutions delivers software, infrastructure, and digital product capabilities for A Square clients.",
            1);
        AppendDepartmentFingerprint(
            sql,
            RedesignedContentBaselineManifest.EventsDepartmentId,
            "Event Coordination",
            "event-coordination",
            "End-to-end coordination for campus and professional events with clear delivery ownership.",
            "Event Coordination plans and executes events with reliable logistics, staffing, and client communication.",
            2);
        AppendDepartmentFingerprint(
            sql,
            RedesignedContentBaselineManifest.MarketingDepartmentId,
            "Marketing",
            "marketing",
            "Brand, content, and campaign support that communicates A Square capabilities clearly.",
            "Marketing produces approved public messaging, campaigns, and content that support client discovery.",
            3);
        sql.AppendLine("  IF (SELECT COUNT(*) FROM departments) <> 3 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: department-unexpected' USING ERRCODE = 'ASQ32';");
        sql.AppendLine("  END IF;");

        foreach (var service in RedesignedContentBaselineManifest.Services)
        {
            var legacyOrder = service.CatalogOrder + 1;
            sql.AppendLine("  IF NOT EXISTS (SELECT 1 FROM services WHERE id = " + U(service.Id) + ") THEN");
            sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: service-missing' USING ERRCODE = 'ASQ40';");
            sql.AppendLine("  END IF;");
            sql.AppendLine("  IF NOT EXISTS (");
            sql.AppendLine("    SELECT 1 FROM services WHERE id = " + U(service.Id));
            sql.AppendLine("      AND department_id = " + U(service.DepartmentId));
            sql.AppendLine("      AND slug = " + Q(service.Slug));
            sql.AppendLine("      AND title = " + Q(service.Title));
            sql.AppendLine("      AND description = " + Q(service.Description));
            sql.AppendLine("      AND display_order = " + legacyOrder.ToString(CultureInfo.InvariantCulture));
            sql.AppendLine("      AND is_published = TRUE");
            sql.AppendLine("  ) THEN");
            sql.AppendLine("    IF EXISTS (SELECT 1 FROM services WHERE id = " + U(service.Id) + " AND department_id <> " + U(service.DepartmentId) + ") THEN");
            sql.AppendLine("      RAISE EXCEPTION 'WP14D preflight: service-relationship' USING ERRCODE = 'ASQ42';");
            sql.AppendLine("    ELSE");
            sql.AppendLine("      RAISE EXCEPTION 'WP14D preflight: service-changed' USING ERRCODE = 'ASQ41';");
            sql.AppendLine("    END IF;");
            sql.AppendLine("  END IF;");
        }

        sql.AppendLine("  IF (SELECT COUNT(*) FROM services) <> 18 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: service-unexpected' USING ERRCODE = 'ASQ43';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendDepartmentFingerprint(
        StringBuilder sql,
        Guid id,
        string name,
        string slug,
        string summary,
        string description,
        int displayOrder)
    {
        sql.AppendLine("  IF NOT EXISTS (SELECT 1 FROM departments WHERE id = " + U(id) + ") THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: department-missing' USING ERRCODE = 'ASQ30';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF NOT EXISTS (");
        sql.AppendLine("    SELECT 1 FROM departments WHERE id = " + U(id));
        sql.AppendLine("      AND name = " + Q(name));
        sql.AppendLine("      AND slug = " + Q(slug));
        sql.AppendLine("      AND summary = " + Q(summary));
        sql.AppendLine("      AND description = " + Q(description));
        sql.AppendLine("      AND display_order = " + displayOrder.ToString(CultureInfo.InvariantCulture));
        sql.AppendLine("      AND is_published = TRUE");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: department-changed' USING ERRCODE = 'ASQ31';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendEmptyNewRootsGuard(StringBuilder sql)
    {
        sql.AppendLine("  IF (SELECT COUNT(*) FROM contact_channels) <> 0");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_catalogs) <> 0");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_catalogs) <> 0");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_catalogs) <> 0 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D preflight: unexpected-new-root' USING ERRCODE = 'ASQ50';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendRootInserts(StringBuilder sql)
    {
        var ts = Ts();
        sql.AppendLine("  INSERT INTO contact_channels (");
        sql.AppendLine("    id, company_profile_id, canonical_channel_key, channel_type, label, value, url,");
        sql.AppendLine("    is_published, display_order, is_archived, row_version, created_at, updated_at)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.EmailContactChannelId) + ", "
            + U(RedesignedContentBaselineManifest.CompanyProfileId) + ", " + Q("email") + ", " + Q("email") + ", "
            + Q("Email") + ", " + Q(RedesignedContentBaselineManifest.OfficialEmail) + ", "
            + Q(RedesignedContentBaselineManifest.OfficialEmailMailto) + ", TRUE, 0, FALSE, 0, " + ts + ", " + ts + "), (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.InstagramContactChannelId) + ", "
            + U(RedesignedContentBaselineManifest.CompanyProfileId) + ", " + Q("instagram") + ", " + Q("social") + ", "
            + Q("Instagram") + ", " + Q(RedesignedContentBaselineManifest.InstagramHandle) + ", "
            + Q(RedesignedContentBaselineManifest.InstagramUrl) + ", TRUE, 1, FALSE, 0, " + ts + ", " + ts + ");");

        sql.AppendLine("  INSERT INTO department_catalogs (id, singleton_key, is_archived, row_version, created_at, updated_at)");
        sql.AppendLine("  VALUES (" + U(RedesignedContentBaselineManifest.DepartmentCatalogId) + ", 1, FALSE, 0, " + ts + ", " + ts + ");");

        sql.AppendLine("  INSERT INTO service_catalogs (id, department_id, is_archived, row_version, created_at, updated_at)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.ItServiceCatalogId) + ", " + U(RedesignedContentBaselineManifest.ItDepartmentId) + ", FALSE, 0, " + ts + ", " + ts + "),");
        sql.AppendLine("    (" + U(RedesignedContentBaselineManifest.EventsServiceCatalogId) + ", " + U(RedesignedContentBaselineManifest.EventsDepartmentId) + ", FALSE, 0, " + ts + ", " + ts + "),");
        sql.AppendLine("    (" + U(RedesignedContentBaselineManifest.MarketingServiceCatalogId) + ", " + U(RedesignedContentBaselineManifest.MarketingDepartmentId) + ", FALSE, 0, " + ts + ", " + ts + ");");

        sql.AppendLine("  INSERT INTO contact_catalogs (id, company_profile_id, is_archived, row_version, created_at, updated_at)");
        sql.AppendLine("  VALUES (" + U(RedesignedContentBaselineManifest.ContactCatalogId) + ", "
            + U(RedesignedContentBaselineManifest.CompanyProfileId) + ", FALSE, 0, " + ts + ", " + ts + ");");
    }

    private static void AppendRevisionsAndChildren(StringBuilder sql, string payloadChecksum)
    {
        var ts = Ts();
        var companyChecksum = RedesignedContentBaselineManifest.CompanyProfileRevisionChecksum;
        sql.AppendLine("  INSERT INTO company_profile_revisions (");
        sql.AppendLine("    id, company_profile_id, schema_version, content_checksum, name, tagline, definition, story, vision,");
        sql.AppendLine("    home_hero_headline, home_hero_body, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.CompanyProfileRevisionId) + ", "
            + U(RedesignedContentBaselineManifest.CompanyProfileId) + ", 1, " + Q(companyChecksum) + ", "
            + Q(RedesignedContentBaselineManifest.CompanyName) + ", " + Q(RedesignedContentBaselineManifest.CompanyTagline) + ", "
            + Q(RedesignedContentBaselineManifest.CompanyDefinition) + ", " + Q(RedesignedContentBaselineManifest.CompanyStory) + ", "
            + Q(RedesignedContentBaselineManifest.CompanyVision) + ", NULL, NULL, " + ts + ", NULL, NULL);");

        sql.AppendLine("  INSERT INTO home_content_block_revisions (id, company_profile_revision_id, block_kind, title, description, display_order)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.HomeBlocks.Select(block =>
            "    (" + U(block.Id) + ", " + U(RedesignedContentBaselineManifest.CompanyProfileRevisionId) + ", "
            + Q(block.Kind) + ", " + Q(block.Title) + ", " + Q(block.Description) + ", "
            + block.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
        sql.AppendLine("  ;");

        sql.AppendLine("  INSERT INTO company_value_revisions (id, company_profile_revision_id, title, description, display_order)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.Values.Select(value =>
            "    (" + U(value.Id) + ", " + U(RedesignedContentBaselineManifest.CompanyProfileRevisionId) + ", "
            + Q(value.Title) + ", " + Q(value.Description) + ", "
            + value.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
        sql.AppendLine("  ;");

        foreach (var department in RedesignedContentBaselineManifest.Departments)
        {
            var checksum = RedesignedContentBaselineManifest.Sha256Hex(
                department.Name,
                department.Summary,
                department.Description,
                department.Tagline,
                department.ShortDescription,
                department.ListingTitle,
                department.ListingBody,
                RedesignedContentBaselineManifest.LeadershipParagraph);
            sql.AppendLine("  INSERT INTO department_revisions (");
            sql.AppendLine("    id, department_id, schema_version, content_checksum, name, summary, description, tagline,");
            sql.AppendLine("    short_description, listing_title, listing_body, leadership_paragraph, created_at,");
            sql.AppendLine("    created_by_tenant_id, created_by_object_id)");
            sql.AppendLine("  VALUES (");
            sql.AppendLine("    " + U(department.RevisionId) + ", " + U(department.Id) + ", 1, " + Q(checksum) + ", "
                + Q(department.Name) + ", " + Q(department.Summary) + ", " + Q(department.Description) + ", "
                + Q(department.Tagline) + ", " + Q(department.ShortDescription) + ", " + Q(department.ListingTitle) + ", "
                + Q(department.ListingBody) + ", " + Q(RedesignedContentBaselineManifest.LeadershipParagraph) + ", "
                + ts + ", NULL, NULL);");
            sql.AppendLine("  INSERT INTO department_feature_revisions (id, department_revision_id, title, description, display_order)");
            sql.AppendLine("  VALUES");
            sql.AppendLine(string.Join(",\n", department.Features.Select(feature =>
                "    (" + U(feature.Id) + ", " + U(department.RevisionId) + ", " + Q(feature.Title) + ", "
                + "NULL, " + feature.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
            sql.AppendLine("  ;");
        }

        sql.AppendLine("  INSERT INTO service_revisions (id, service_id, schema_version, content_checksum, title, description, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.Services.Select(service =>
        {
            var checksum = RedesignedContentBaselineManifest.Sha256Hex(service.Title, service.Description);
            return "    (" + U(service.RevisionId) + ", " + U(service.Id) + ", 1, " + Q(checksum) + ", "
                + Q(service.Title) + ", " + Q(service.Description) + ", " + ts + ", NULL, NULL)";
        })));
        sql.AppendLine("  ;");

        sql.AppendLine("  INSERT INTO contact_channel_revisions (id, contact_channel_id, schema_version, content_checksum, channel_type, label, value, url, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.EmailRevisionId) + ", "
            + U(RedesignedContentBaselineManifest.EmailContactChannelId) + ", 1, "
            + Q(RedesignedContentBaselineManifest.Sha256Hex("email", "Email", RedesignedContentBaselineManifest.OfficialEmail, RedesignedContentBaselineManifest.OfficialEmailMailto))
            + ", " + Q("email") + ", " + Q("Email") + ", " + Q(RedesignedContentBaselineManifest.OfficialEmail) + ", "
            + Q(RedesignedContentBaselineManifest.OfficialEmailMailto) + ", " + ts + ", NULL, NULL), (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.InstagramRevisionId) + ", "
            + U(RedesignedContentBaselineManifest.InstagramContactChannelId) + ", 1, "
            + Q(RedesignedContentBaselineManifest.Sha256Hex("social", "Instagram", RedesignedContentBaselineManifest.InstagramHandle, RedesignedContentBaselineManifest.InstagramUrl))
            + ", " + Q("social") + ", " + Q("Instagram") + ", " + Q(RedesignedContentBaselineManifest.InstagramHandle) + ", "
            + Q(RedesignedContentBaselineManifest.InstagramUrl) + ", " + ts + ", NULL, NULL);");

        sql.AppendLine("  INSERT INTO department_catalog_revisions (id, department_catalog_id, schema_version, content_checksum, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES (" + U(RedesignedContentBaselineManifest.DepartmentCatalogRevisionId) + ", "
            + U(RedesignedContentBaselineManifest.DepartmentCatalogId) + ", 1, " + Q(payloadChecksum) + ", " + ts + ", NULL, NULL);");
        sql.AppendLine("  INSERT INTO department_catalog_entries (id, department_catalog_revision_id, department_id, display_order)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.DepartmentCatalogEntries.Select(entry =>
            "    (" + U(entry.Id) + ", " + U(RedesignedContentBaselineManifest.DepartmentCatalogRevisionId) + ", "
            + U(entry.TargetId) + ", " + entry.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
        sql.AppendLine("  ;");

        AppendServiceCatalogRevision(
            sql,
            RedesignedContentBaselineManifest.ItServiceCatalogId,
            RedesignedContentBaselineManifest.ItServiceCatalogRevisionId,
            RedesignedContentBaselineManifest.ItDepartmentId,
            payloadChecksum,
            ts);
        AppendServiceCatalogRevision(
            sql,
            RedesignedContentBaselineManifest.EventsServiceCatalogId,
            RedesignedContentBaselineManifest.EventsServiceCatalogRevisionId,
            RedesignedContentBaselineManifest.EventsDepartmentId,
            payloadChecksum,
            ts);
        AppendServiceCatalogRevision(
            sql,
            RedesignedContentBaselineManifest.MarketingServiceCatalogId,
            RedesignedContentBaselineManifest.MarketingServiceCatalogRevisionId,
            RedesignedContentBaselineManifest.MarketingDepartmentId,
            payloadChecksum,
            ts);

        sql.AppendLine("  INSERT INTO service_catalog_entries (id, service_catalog_revision_id, department_id, service_id, display_order)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.ServiceCatalogEntries.Select(entry =>
            "    (" + U(entry.Id) + ", " + U(entry.RevisionId) + ", " + U(entry.DepartmentId) + ", "
            + U(entry.ServiceId) + ", " + entry.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
        sql.AppendLine("  ;");

        sql.AppendLine("  INSERT INTO contact_catalog_revisions (id, contact_catalog_id, schema_version, content_checksum, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES (" + U(RedesignedContentBaselineManifest.ContactCatalogRevisionId) + ", "
            + U(RedesignedContentBaselineManifest.ContactCatalogId) + ", 1, " + Q(payloadChecksum) + ", " + ts + ", NULL, NULL);");
        sql.AppendLine("  INSERT INTO contact_catalog_entries (id, contact_catalog_revision_id, contact_channel_id, display_order)");
        sql.AppendLine("  VALUES");
        sql.AppendLine(string.Join(",\n", RedesignedContentBaselineManifest.ContactCatalogEntries.Select(entry =>
            "    (" + U(entry.Id) + ", " + U(RedesignedContentBaselineManifest.ContactCatalogRevisionId) + ", "
            + U(entry.TargetId) + ", " + entry.DisplayOrder.ToString(CultureInfo.InvariantCulture) + ")")));
        sql.AppendLine("  ;");
    }

    private static void AppendServiceCatalogRevision(
        StringBuilder sql,
        Guid catalogId,
        Guid revisionId,
        Guid departmentId,
        string checksum,
        string ts)
    {
        sql.AppendLine("  INSERT INTO service_catalog_revisions (id, service_catalog_id, department_id, schema_version, content_checksum, created_at, created_by_tenant_id, created_by_object_id)");
        sql.AppendLine("  VALUES (" + U(revisionId) + ", " + U(catalogId) + ", " + U(departmentId) + ", 1, " + Q(checksum) + ", " + ts + ", NULL, NULL);");
    }

    private static void AppendPublicationEvents(StringBuilder sql, string checksum)
    {
        var ts = Ts();
        AppendEvent(sql, "company_profile_publication_events", "company_profile_id", "company_profile_revision_id",
            RedesignedContentBaselineManifest.CompanyProfileEventId, RedesignedContentBaselineManifest.CompanyProfileId,
            RedesignedContentBaselineManifest.CompanyProfileRevisionId, checksum, ts);
        foreach (var department in RedesignedContentBaselineManifest.Departments)
        {
            AppendEvent(sql, "department_publication_events", "department_id", "department_revision_id",
                department.EventId, department.Id, department.RevisionId, checksum, ts);
        }

        foreach (var service in RedesignedContentBaselineManifest.Services)
        {
            AppendEvent(sql, "service_publication_events", "service_id", "service_revision_id",
                service.EventId, service.Id, service.RevisionId, checksum, ts);
        }

        AppendEvent(sql, "contact_channel_publication_events", "contact_channel_id", "contact_channel_revision_id",
            RedesignedContentBaselineManifest.EmailEventId, RedesignedContentBaselineManifest.EmailContactChannelId,
            RedesignedContentBaselineManifest.EmailRevisionId, checksum, ts);
        AppendEvent(sql, "contact_channel_publication_events", "contact_channel_id", "contact_channel_revision_id",
            RedesignedContentBaselineManifest.InstagramEventId, RedesignedContentBaselineManifest.InstagramContactChannelId,
            RedesignedContentBaselineManifest.InstagramRevisionId, checksum, ts);
        AppendEvent(sql, "department_catalog_publication_events", "department_catalog_id", "department_catalog_revision_id",
            RedesignedContentBaselineManifest.DepartmentCatalogEventId, RedesignedContentBaselineManifest.DepartmentCatalogId,
            RedesignedContentBaselineManifest.DepartmentCatalogRevisionId, checksum, ts);
        AppendEvent(sql, "service_catalog_publication_events", "service_catalog_id", "service_catalog_revision_id",
            RedesignedContentBaselineManifest.ItServiceCatalogEventId, RedesignedContentBaselineManifest.ItServiceCatalogId,
            RedesignedContentBaselineManifest.ItServiceCatalogRevisionId, checksum, ts);
        AppendEvent(sql, "service_catalog_publication_events", "service_catalog_id", "service_catalog_revision_id",
            RedesignedContentBaselineManifest.EventsServiceCatalogEventId, RedesignedContentBaselineManifest.EventsServiceCatalogId,
            RedesignedContentBaselineManifest.EventsServiceCatalogRevisionId, checksum, ts);
        AppendEvent(sql, "service_catalog_publication_events", "service_catalog_id", "service_catalog_revision_id",
            RedesignedContentBaselineManifest.MarketingServiceCatalogEventId, RedesignedContentBaselineManifest.MarketingServiceCatalogId,
            RedesignedContentBaselineManifest.MarketingServiceCatalogRevisionId, checksum, ts);
        AppendEvent(sql, "contact_catalog_publication_events", "contact_catalog_id", "contact_catalog_revision_id",
            RedesignedContentBaselineManifest.ContactCatalogEventId, RedesignedContentBaselineManifest.ContactCatalogId,
            RedesignedContentBaselineManifest.ContactCatalogRevisionId, checksum, ts);
    }

    private static void AppendEvent(
        StringBuilder sql,
        string table,
        string rootColumn,
        string revisionColumn,
        Guid eventId,
        Guid rootId,
        Guid revisionId,
        string checksum,
        string ts)
    {
        sql.AppendLine("  INSERT INTO " + table + " (");
        sql.AppendLine("    id, " + rootColumn + ", " + revisionColumn + ", actor_kind, entra_tenant_id, actor_object_id,");
        sql.AppendLine("    system_actor_code, baseline_id, baseline_payload_sha256, correlation_id, published_at)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(eventId) + ", " + U(rootId) + ", " + U(revisionId) + ", " + Q("SystemBaseline")
            + ", NULL, NULL, " + Q(RedesignedContentBaselineManifest.SystemActorCode) + ", "
            + Q(RedesignedContentBaselineManifest.BaselineId) + ", " + Q(checksum) + ", "
            + U(RedesignedContentBaselineManifest.CorrelationId) + ", " + ts + ");");
    }

    private static void AppendPointerUpdates(StringBuilder sql)
    {
        var ts = Ts();
        sql.AppendLine("  UPDATE company_profile SET");
        sql.AppendLine("    active_draft_revision_id = " + U(RedesignedContentBaselineManifest.CompanyProfileRevisionId) + ",");
        sql.AppendLine("    published_revision_id = " + U(RedesignedContentBaselineManifest.CompanyProfileRevisionId) + ",");
        sql.AppendLine("    published_event_id = " + U(RedesignedContentBaselineManifest.CompanyProfileEventId) + ",");
        sql.AppendLine("    row_version = 1,");
        sql.AppendLine("    updated_at = " + ts);
        sql.AppendLine("  WHERE id = " + U(RedesignedContentBaselineManifest.CompanyProfileId) + ";");

        foreach (var department in RedesignedContentBaselineManifest.Departments)
        {
            sql.AppendLine("  UPDATE departments SET");
            sql.AppendLine("    public_route_key = " + Q(department.PublicRouteKey) + ",");
            sql.AppendLine("    active_draft_revision_id = " + U(department.RevisionId) + ",");
            sql.AppendLine("    published_revision_id = " + U(department.RevisionId) + ",");
            sql.AppendLine("    published_event_id = " + U(department.EventId) + ",");
            sql.AppendLine("    row_version = 1,");
            sql.AppendLine("    updated_at = " + ts);
            sql.AppendLine("  WHERE id = " + U(department.Id) + ";");
        }

        foreach (var service in RedesignedContentBaselineManifest.Services)
        {
            sql.AppendLine("  UPDATE services SET");
            sql.AppendLine("    active_draft_revision_id = " + U(service.RevisionId) + ",");
            sql.AppendLine("    published_revision_id = " + U(service.RevisionId) + ",");
            sql.AppendLine("    published_event_id = " + U(service.EventId) + ",");
            sql.AppendLine("    row_version = 1,");
            sql.AppendLine("    updated_at = " + ts);
            sql.AppendLine("  WHERE id = " + U(service.Id) + ";");
        }

        AppendRootPointers(sql, "contact_channels", RedesignedContentBaselineManifest.EmailContactChannelId,
            RedesignedContentBaselineManifest.EmailRevisionId, RedesignedContentBaselineManifest.EmailEventId, ts);
        AppendRootPointers(sql, "contact_channels", RedesignedContentBaselineManifest.InstagramContactChannelId,
            RedesignedContentBaselineManifest.InstagramRevisionId, RedesignedContentBaselineManifest.InstagramEventId, ts);
        AppendRootPointers(sql, "department_catalogs", RedesignedContentBaselineManifest.DepartmentCatalogId,
            RedesignedContentBaselineManifest.DepartmentCatalogRevisionId, RedesignedContentBaselineManifest.DepartmentCatalogEventId, ts);
        AppendRootPointers(sql, "service_catalogs", RedesignedContentBaselineManifest.ItServiceCatalogId,
            RedesignedContentBaselineManifest.ItServiceCatalogRevisionId, RedesignedContentBaselineManifest.ItServiceCatalogEventId, ts);
        AppendRootPointers(sql, "service_catalogs", RedesignedContentBaselineManifest.EventsServiceCatalogId,
            RedesignedContentBaselineManifest.EventsServiceCatalogRevisionId, RedesignedContentBaselineManifest.EventsServiceCatalogEventId, ts);
        AppendRootPointers(sql, "service_catalogs", RedesignedContentBaselineManifest.MarketingServiceCatalogId,
            RedesignedContentBaselineManifest.MarketingServiceCatalogRevisionId, RedesignedContentBaselineManifest.MarketingServiceCatalogEventId, ts);
        AppendRootPointers(sql, "contact_catalogs", RedesignedContentBaselineManifest.ContactCatalogId,
            RedesignedContentBaselineManifest.ContactCatalogRevisionId, RedesignedContentBaselineManifest.ContactCatalogEventId, ts);
    }

    private static void AppendRootPointers(
        StringBuilder sql,
        string table,
        Guid id,
        Guid revisionId,
        Guid eventId,
        string ts)
    {
        sql.AppendLine("  UPDATE " + table + " SET");
        sql.AppendLine("    active_draft_revision_id = " + U(revisionId) + ",");
        sql.AppendLine("    published_revision_id = " + U(revisionId) + ",");
        sql.AppendLine("    published_event_id = " + U(eventId) + ",");
        sql.AppendLine("    row_version = 1,");
        sql.AppendLine("    updated_at = " + ts);
        sql.AppendLine("  WHERE id = " + U(id) + ";");
    }

    private static void AppendValidation(StringBuilder sql, string checksum)
    {
        sql.AppendLine("  IF (SELECT COUNT(*) FROM contact_channels) <> 2");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_catalogs) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_catalogs) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_catalogs) <> 1 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: root-count' USING ERRCODE = 'ASQ60';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF (SELECT COUNT(*) FROM home_content_block_revisions) <> 4");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM company_value_revisions) <> 6");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_revisions) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_revisions) <> 18");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_catalog_entries) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_catalog_entries) <> 18");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_catalog_entries) <> 2");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM career_opportunities) <> 0 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: child-count' USING ERRCODE = 'ASQ61';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF (SELECT COUNT(*) FROM company_profile_publication_events) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_publication_events) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_publication_events) <> 18");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_channel_publication_events) <> 2");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM department_catalog_publication_events) <> 1");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM service_catalog_publication_events) <> 3");
        sql.AppendLine("     OR (SELECT COUNT(*) FROM contact_catalog_publication_events) <> 1 THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: event-count' USING ERRCODE = 'ASQ62';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF EXISTS (");
        sql.AppendLine("    SELECT 1 FROM departments WHERE public_route_key IS NULL");
        sql.AppendLine("       OR public_route_key NOT IN ('it', 'marketing', 'event-planning')");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: route-key' USING ERRCODE = 'ASQ63';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF EXISTS (");
        sql.AppendLine("    SELECT 1 FROM home_content_block_revisions");
        sql.AppendLine("    WHERE block_kind = 'CallToAction'");
        sql.AppendLine("      AND (title <> " + Q(RedesignedContentBaselineManifest.CallToActionTitle));
        sql.AppendLine("           OR description <> " + Q(RedesignedContentBaselineManifest.CallToActionBody) + ")");
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: cta-copy' USING ERRCODE = 'ASQ64';");
        sql.AppendLine("  END IF;");
        sql.AppendLine("  IF EXISTS (");
        sql.AppendLine("    SELECT 1 FROM company_profile_publication_events");
        sql.AppendLine("    WHERE baseline_payload_sha256 IS DISTINCT FROM " + Q(checksum));
        sql.AppendLine("  ) THEN");
        sql.AppendLine("    RAISE EXCEPTION 'WP14D validation: checksum' USING ERRCODE = 'ASQ65';");
        sql.AppendLine("  END IF;");
    }

    private static void AppendMarker(StringBuilder sql, string checksum)
    {
        sql.AppendLine("  INSERT INTO content_baseline_applications (");
        sql.AppendLine("    id, baseline_id, content_checksum, applied_at, system_actor_code, migration_correlation_id)");
        sql.AppendLine("  VALUES (");
        sql.AppendLine("    " + U(RedesignedContentBaselineManifest.MarkerId) + ", "
            + Q(RedesignedContentBaselineManifest.BaselineId) + ", " + Q(checksum) + ", " + Ts() + ", "
            + Q(RedesignedContentBaselineManifest.SystemActorCode) + ", "
            + U(RedesignedContentBaselineManifest.CorrelationId) + ");");
    }

    private static string Q(string value) => "$asq$" + value + "$asq$";

    private static string U(Guid value) => "'" + RedesignedContentBaselineManifest.Format(value) + "'::uuid";

    private static string Ts() => "TIMESTAMPTZ '2026-01-01 00:00:00+00'";
}
