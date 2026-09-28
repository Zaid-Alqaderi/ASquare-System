using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Projects.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Projects.Persistence;

public sealed class ProjectsModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureProjects(modelBuilder.Entity<Project>());
        ConfigureMembers(modelBuilder.Entity<ProjectMember>());
        ConfigureBoards(modelBuilder.Entity<ProjectBoard>());
        ConfigureBoardColumns(modelBuilder.Entity<ProjectBoardColumn>());
        ConfigureDocs(modelBuilder.Entity<ProjectDoc>());
    }

    private static void ConfigureProjects(EntityTypeBuilder<Project> entity)
    {
        entity.ToTable("projects", table =>
        {
            table.HasCheckConstraint(
                "ck_projects_name_nonempty",
                "length(btrim(name)) > 0");
            table.HasCheckConstraint(
                "ck_projects_description_nonempty_when_present",
                "description IS NULL OR length(btrim(description)) > 0");
            table.HasCheckConstraint(
                "ck_projects_status",
                "status IN ('Planning', 'Active', 'OnHold', 'Completed', 'Cancelled')");
            table.HasCheckConstraint(
                "ck_projects_date_range",
                "start_date IS NULL OR end_date IS NULL OR end_date >= start_date");
        });

        entity.HasKey(project => project.Id).HasName("pk_projects");
        entity.Property(project => project.Name).HasMaxLength(255).IsRequired();
        entity.Property(project => project.Description).HasMaxLength(4000);
        entity.Property(project => project.Status).HasMaxLength(16).IsRequired();
        entity.Property(project => project.OwnerId).IsRequired();
        entity.Property(project => project.CreatedBy).IsRequired();
        entity.Property(project => project.DepartmentId);
        entity.Property(project => project.StartDate).HasColumnType("date");
        entity.Property(project => project.EndDate).HasColumnType("date");
        entity.Property(project => project.CreatedAt).IsRequired();
        entity.Property(project => project.ArchivedAt);
        entity.Property(project => project.RowVersion).IsConcurrencyToken().IsRequired();
        entity.Ignore(project => project.IsArchived);

        entity.HasIndex(project => new { project.OwnerId, project.Status })
            .HasDatabaseName("ix_projects_owner_status");
        entity.HasIndex(project => project.Status)
            .HasDatabaseName("ix_projects_status");
        entity.HasIndex(project => project.CreatedBy)
            .HasDatabaseName("ix_projects_created_by");
        entity.HasIndex(project => project.DepartmentId)
            .HasDatabaseName("ix_projects_department_id");
        entity.HasIndex(project => project.ArchivedAt)
            .HasDatabaseName("ix_projects_archived_at");
    }

    private static void ConfigureMembers(EntityTypeBuilder<ProjectMember> entity)
    {
        entity.ToTable("project_members", table =>
        {
            table.HasCheckConstraint(
                "ck_project_members_role",
                "role IN ('Manager', 'Member', 'Viewer')");
        });

        entity.HasKey(member => new { member.ProjectId, member.EmployeeId }).HasName("pk_project_members");
        entity.Property(member => member.Role).HasMaxLength(16).IsRequired();
        entity.Property(member => member.RemovedAt);
        entity.Ignore(member => member.IsActive);

        // Removal is a soft delete (removed_at). The filter is global on purpose so no read path can forget it;
        // use IgnoreQueryFilters() only to reinstate or audit removed members.
        entity.HasQueryFilter(member => member.RemovedAt == null);

        entity.HasOne<Project>()
            .WithMany()
            .HasForeignKey(member => member.ProjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_members_project");

        entity.HasIndex(member => member.EmployeeId)
            .HasDatabaseName("ix_project_members_employee_id");
        entity.HasIndex(member => new { member.ProjectId, member.EmployeeId })
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_project_members_active");
    }

    private static void ConfigureBoards(EntityTypeBuilder<ProjectBoard> entity)
    {
        entity.ToTable("project_boards");

        entity.HasKey(board => board.Id).HasName("pk_project_boards");
        entity.Property(board => board.ProjectId).IsRequired();

        entity.HasOne<Project>()
            .WithMany()
            .HasForeignKey(board => board.ProjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_boards_project");

        entity.HasIndex(board => board.ProjectId)
            .IsUnique()
            .HasDatabaseName("ux_project_boards_project_id");
    }

    private static void ConfigureBoardColumns(EntityTypeBuilder<ProjectBoardColumn> entity)
    {
        entity.ToTable("project_board_columns", table =>
        {
            table.HasCheckConstraint(
                "ck_project_board_columns_name_nonempty",
                "length(btrim(name)) > 0");
            table.HasCheckConstraint(
                "ck_project_board_columns_sort_order",
                "sort_order >= 0");
        });

        entity.HasKey(column => column.Id).HasName("pk_project_board_columns");
        entity.Property(column => column.BoardId).IsRequired();
        entity.Property(column => column.Name).HasMaxLength(100).IsRequired();
        entity.Property(column => column.Order).HasColumnName("sort_order").IsRequired();
        entity.Property(column => column.RowVersion).IsConcurrencyToken().IsRequired();
        entity.Property(column => column.RemovedAt);
        entity.Ignore(column => column.IsActive);

        // Deletion is a soft delete (removed_at), mirroring ProjectMember - AGENTS.md §5 forbids hard deletes. The
        // filter is global on purpose so no read path can forget it; use IgnoreQueryFilters() only to audit a
        // deleted column (there is no reinstate path for a column today, unlike ProjectMember.Reinstate).
        entity.HasQueryFilter(column => column.RemovedAt == null);

        // Cross-table rule that no CHECK can express: tasks.column_id must belong to the board of tasks.project_id.
        // The referencing FK (fk_tasks_column) is defined in CrossModuleRelationshipConfiguration. The guard is
        // application-layer only and lives in Phase 2's MoveTaskAsync, which rejects a move when
        // column.Board.ProjectId != task.ProjectId. Do not drop it.
        entity.HasOne<ProjectBoard>()
            .WithMany()
            .HasForeignKey(column => column.BoardId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_board_columns_board");

        entity.HasIndex(column => new { column.BoardId, column.Order })
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_project_board_columns_active_sort_order");
    }

    private static void ConfigureDocs(EntityTypeBuilder<ProjectDoc> entity)
    {
        entity.ToTable("project_docs", table =>
        {
            table.HasCheckConstraint(
                "ck_project_docs_title_nonempty",
                "length(btrim(title)) > 0");
        });

        entity.HasKey(doc => doc.Id).HasName("pk_project_docs");
        entity.Property(doc => doc.ProjectId).IsRequired();
        entity.Property(doc => doc.Title).HasMaxLength(255).IsRequired();
        entity.Property(doc => doc.ContentMd).HasColumnType("text").IsRequired();
        entity.Property(doc => doc.CreatedBy).IsRequired();
        entity.Property(doc => doc.UpdatedAt).IsRequired();
        entity.Property(doc => doc.RowVersion).IsConcurrencyToken().IsRequired();

        entity.HasOne<Project>()
            .WithMany()
            .HasForeignKey(doc => doc.ProjectId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_project_docs_project");

        entity.HasIndex(doc => new { doc.ProjectId, doc.UpdatedAt })
            .HasDatabaseName("ix_project_docs_project_updated_at");
    }
}
