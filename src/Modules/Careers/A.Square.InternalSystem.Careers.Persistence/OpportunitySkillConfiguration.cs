using A.Square.InternalSystem.Careers.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Careers.Persistence;

public sealed class OpportunitySkillConfiguration : IEntityTypeConfiguration<OpportunitySkill>
{
    public void Configure(EntityTypeBuilder<OpportunitySkill> builder)
    {
        builder.ToTable("opportunity_skills", "internal");

        builder.HasKey(skill => skill.Id);

        builder.Property(skill => skill.Id)
            .HasColumnName("id");

        builder.Property(skill => skill.OpportunityId)
            .HasColumnName("opportunity_id")
            .IsRequired();

        builder.Property(skill => skill.SkillName)
            .HasColumnName("skill_name")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(skill => skill.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<CareerOpportunity>()
            .WithMany()
            .HasForeignKey(skill => skill.OpportunityId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(skill => new
        {
            skill.OpportunityId,
            skill.DisplayOrder,
        })
            .HasDatabaseName("ix_opportunity_skills_opportunity_id_display_order");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_opportunity_skills_display_order_nonnegative",
                "display_order >= 0"));
    }
}
