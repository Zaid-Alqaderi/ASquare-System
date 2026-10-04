using A.Square.InternalSystem.Notes.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Notes.Persistence;

public sealed class NotesModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        var notes = modelBuilder.Entity<PersonalNote>();
        notes.ToTable("personal_notes", table =>
        {
            table.HasCheckConstraint("ck_personal_notes_title", "title = btrim(title, E' \\t\\n\\r') AND char_length(title) BETWEEN 1 AND 255");
            table.HasCheckConstraint("ck_personal_notes_body", "body = btrim(body, E' \\t\\n\\r') AND char_length(body) BETWEEN 1 AND 20000");
            table.HasCheckConstraint("ck_personal_notes_chronology", "updated_at >= created_at AND (archived_at IS NULL OR archived_at >= created_at)");
        });
        notes.HasKey(x => x.Id).HasName("pk_personal_notes");
        notes.Property(x => x.Title).HasMaxLength(255).IsRequired();
        notes.Property(x => x.Body).HasMaxLength(20000).IsRequired();
        notes.Property(x => x.RowVersion).IsConcurrencyToken();
        notes.Ignore(x => x.IsArchived);
        notes.HasIndex(x => new { x.OwnerEmployeeId, x.ArchivedAt, x.UpdatedAt }).HasDatabaseName("ix_personal_notes_owner_archived_updated_at");
    }
}
