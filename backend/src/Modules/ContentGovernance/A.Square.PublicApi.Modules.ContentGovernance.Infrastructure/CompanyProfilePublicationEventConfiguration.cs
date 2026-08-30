using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;

internal sealed class CompanyProfilePublicationEventConfiguration
    : IEntityTypeConfiguration<CompanyProfilePublicationEvent>
{
    public void Configure(EntityTypeBuilder<CompanyProfilePublicationEvent> builder)
    {
        TypedPublicationEventMapping.MapCommonColumns(
            builder,
            "company_profile_publication_events",
            eventBuilder =>
            {
                eventBuilder.Property(evt => evt.CompanyProfileId)
                    .HasColumnName("company_profile_id")
                    .IsRequired();
                eventBuilder.Property(evt => evt.CompanyProfileRevisionId)
                    .HasColumnName("company_profile_revision_id")
                    .IsRequired();

                eventBuilder.HasOne<CompanyProfileRevision>()
                    .WithMany()
                    .HasForeignKey(evt => new { evt.CompanyProfileId, evt.CompanyProfileRevisionId })
                    .HasPrincipalKey(revision => new { revision.CompanyProfileId, revision.Id })
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_company_profile_publication_events_revision");

                eventBuilder.HasAlternateKey(evt => new
                {
                    evt.CompanyProfileId,
                    evt.CompanyProfileRevisionId,
                    evt.Id,
                })
                    .HasName("ak_company_profile_publication_events_root_revision_id");

                eventBuilder.HasIndex(evt => new { evt.CompanyProfileId, evt.BaselineId })
                    .IsUnique()
                    .HasFilter("actor_kind = 'SystemBaseline'")
                    .HasDatabaseName("ux_company_profile_publication_events_baseline");
            });
    }
}
