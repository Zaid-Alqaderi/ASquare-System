using A.Square.InternalSystem.Leave.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Leave.Persistence;

public sealed class LeaveModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureLeaveRequests(modelBuilder.Entity<LeaveRequest>());
        ConfigureApprovalSteps(modelBuilder.Entity<LeaveApprovalStep>());
    }

    private static void ConfigureLeaveRequests(EntityTypeBuilder<LeaveRequest> entity)
    {
        entity.ToTable("leave_requests", table =>
        {
            table.HasCheckConstraint(
                "ck_leave_requests_leave_type",
                "leave_type IN ('Annual', 'Sick', 'Unpaid', 'Other')");
            table.HasCheckConstraint(
                "ck_leave_requests_status",
                "status IN ('PendingHod', 'PendingAdministration', 'PendingCeo', 'Approved', 'Rejected', 'ChangesRequested', 'Cancelled')");
            table.HasCheckConstraint(
                "ck_leave_requests_date_range",
                "end_date >= start_date");
            table.HasCheckConstraint(
                "ck_leave_requests_cancel_pair",
                """
                (cancelled_at IS NULL AND cancelled_by_employee_id IS NULL)
                OR
                (cancelled_at IS NOT NULL AND cancelled_by_employee_id IS NOT NULL)
                """);
        });
        entity.HasKey(request => request.Id).HasName("pk_leave_requests");
        entity.Property(request => request.EmployeeId).IsRequired();
        entity.Property(request => request.LeaveType).HasMaxLength(32).IsRequired();
        entity.Property(request => request.Reason).HasMaxLength(2000);
        entity.Property(request => request.Status).HasMaxLength(32).IsRequired();
        entity.Property(request => request.RowVersion).IsConcurrencyToken();
        entity.Ignore(request => request.IsApproved);
        entity.Ignore(request => request.CurrentStep);
        entity.HasIndex(request => new { request.EmployeeId, request.Status })
            .HasDatabaseName("ix_leave_requests_employee_id_status");
        entity.HasIndex(request => new { request.DepartmentId, request.Status })
            .HasDatabaseName("ix_leave_requests_department_id_status");
        entity.HasIndex(request => new { request.EmployeeId, request.StartDate, request.EndDate })
            .HasDatabaseName("ix_leave_requests_employee_id_date_range");
        entity.HasMany(request => request.ApprovalSteps)
            .WithOne(step => step.LeaveRequest)
            .HasForeignKey(step => step.LeaveRequestId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_leave_approval_steps_leave_request");
    }

    private static void ConfigureApprovalSteps(EntityTypeBuilder<LeaveApprovalStep> entity)
    {
        entity.ToTable("leave_approval_steps", table =>
        {
            table.HasCheckConstraint(
                "ck_leave_approval_steps_stage",
                "stage IN ('HOD', 'Administration', 'CEO')");
            table.HasCheckConstraint(
                "ck_leave_approval_steps_decision",
                "decision IN ('Pending', 'Approved', 'Rejected', 'ChangesRequested', 'Skipped')");
        });
        entity.HasKey(step => step.Id).HasName("pk_leave_approval_steps");
        entity.Property(step => step.Stage).HasMaxLength(32).IsRequired();
        entity.Property(step => step.Decision).HasMaxLength(32).IsRequired();
        entity.Property(step => step.Comment).HasMaxLength(2000);
        entity.HasIndex(step => new { step.LeaveRequestId, step.StageOrder })
            .IsUnique()
            .HasDatabaseName("ux_leave_approval_steps_request_id_stage_order");
    }
}
