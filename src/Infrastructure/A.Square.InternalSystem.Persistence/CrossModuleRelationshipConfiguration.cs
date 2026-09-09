using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Central Persistence configures cross-module foreign keys after module contributors register entities.
/// </summary>
internal static class CrossModuleRelationshipConfiguration
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SharedAuditEvent>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.ActorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_shared_audit_events_actor_employee");

        modelBuilder.Entity<EmployeeProfile>()
            .HasOne<Employee>()
            .WithMany()
            .HasForeignKey(profile => profile.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_employee_profiles_employee");
    }
}
