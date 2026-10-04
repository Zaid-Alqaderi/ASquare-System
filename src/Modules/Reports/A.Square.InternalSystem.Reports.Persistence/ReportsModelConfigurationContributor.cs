using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Reports.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Reports.Persistence;

public sealed class ReportsModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        var reports = modelBuilder.Entity<Report>();
        reports.ToTable("reports", table =>
        {
            table.HasCheckConstraint("ck_reports_title", "title = btrim(title, E' \\t\\n\\r') AND char_length(title) BETWEEN 1 AND 255");
            table.HasCheckConstraint("ck_reports_body", "body = btrim(body, E' \\t\\n\\r') AND char_length(body) BETWEEN 1 AND 20000");
            table.HasCheckConstraint("ck_reports_status", "status IN ('Draft', 'Submitted', 'Returned', 'Approved')");
            table.HasCheckConstraint("ck_reports_submission_number", "submission_number >= 0");
            table.HasCheckConstraint("ck_reports_lifecycle", "(status = 'Draft' AND submission_number = 0 AND submitted_at IS NULL AND completed_at IS NULL) OR (status = 'Submitted' AND submission_number > 0 AND submitted_at IS NOT NULL AND completed_at IS NULL) OR (status IN ('Returned', 'Approved') AND submission_number > 0 AND submitted_at IS NOT NULL AND completed_at IS NOT NULL)");
            table.HasCheckConstraint("ck_reports_chronology", "updated_at >= created_at AND (submitted_at IS NULL OR submitted_at >= created_at) AND (completed_at IS NULL OR completed_at >= created_at)");
        });
        reports.HasKey(x => x.Id).HasName("pk_reports");
        reports.Property(x => x.Title).HasMaxLength(255).IsRequired();
        reports.Property(x => x.Body).HasMaxLength(20000).IsRequired();
        reports.Property(x => x.Status).HasMaxLength(16).IsRequired();
        reports.Property(x => x.RowVersion).IsConcurrencyToken();
        reports.HasIndex(x => new { x.AuthorEmployeeId, x.UpdatedAt }).HasDatabaseName("ix_reports_author_updated_at");
        reports.HasIndex(x => new { x.Status, x.UpdatedAt }).HasDatabaseName("ix_reports_status_updated_at");

        var recipients = modelBuilder.Entity<ReportRecipient>();
        recipients.ToTable("report_recipients", table =>
        {
            table.HasCheckConstraint("ck_report_recipients_submission_number", "submission_number > 0");
            table.HasCheckConstraint("ck_report_recipients_kind", "recipient_kind IN ('DepartmentHead', 'Administration', 'CEO', 'Employee')");
            table.HasCheckConstraint("ck_report_recipients_decision", "decision IN ('Pending', 'Approved', 'Returned')");
            table.HasCheckConstraint("ck_report_recipients_review_pair", "(decision = 'Pending' AND reviewed_at IS NULL AND comment IS NULL) OR (decision = 'Approved' AND reviewed_at IS NOT NULL) OR (decision = 'Returned' AND reviewed_at IS NOT NULL AND comment IS NOT NULL)");
            table.HasCheckConstraint("ck_report_recipients_comment", "comment IS NULL OR (comment = btrim(comment, E' \\t\\n\\r') AND char_length(comment) BETWEEN 1 AND 4000)");
        });
        recipients.HasKey(x => x.Id).HasName("pk_report_recipients");
        recipients.Property(x => x.RecipientKind).HasMaxLength(24).IsRequired();
        recipients.Property(x => x.Decision).HasMaxLength(16).IsRequired();
        recipients.Property(x => x.Comment).HasMaxLength(4000);
        recipients.HasIndex(x => new { x.ReportId, x.SubmissionNumber, x.ReviewerEmployeeId }).IsUnique().HasDatabaseName("ux_report_recipients_submission_reviewer");
        recipients.HasIndex(x => new { x.ReviewerEmployeeId, x.Decision, x.AssignedAt }).HasDatabaseName("ix_report_recipients_reviewer_decision_assigned_at");
        recipients.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_report_recipients_report");

        var attachments = modelBuilder.Entity<ReportAttachment>();
        attachments.ToTable("report_attachments", table => table.HasCheckConstraint("ck_report_attachments_original_name", "length(btrim(original_file_name, E' \\t\\n\\r')) BETWEEN 1 AND 255"));
        attachments.HasKey(x => x.Id).HasName("pk_report_attachments");
        attachments.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        attachments.HasIndex(x => x.StoredFileObjectId).IsUnique().HasDatabaseName("ux_report_attachments_stored_object");
        attachments.HasIndex(x => new { x.ReportId, x.UploadedAt }).HasDatabaseName("ix_report_attachments_report_uploaded_at");
        attachments.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_report_attachments_report");
    }
}
