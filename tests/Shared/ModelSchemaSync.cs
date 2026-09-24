using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.InternalSystem;

/// <summary>
/// Phase 1 test-harness bridge (removed when Track M regenerates the migrations, D-033). Tracks F and I change the
/// EF model but must not create, edit or delete migrations. A freshly migrated scratch database is therefore brought
/// up to the current model by applying exactly the operations a pending migration would contain (snapshot to model
/// diff), so tests exercise the new model without a committed migration. Set <c>ASQ_TEST_SCHEMA_SYNC_MODEL=0</c> to
/// test the committed migrations alone.
/// </summary>
internal static class ModelSchemaSync
{
    public const string EnvironmentVariable = "ASQ_TEST_SCHEMA_SYNC_MODEL";

    public static bool Enabled => Environment.GetEnvironmentVariable(EnvironmentVariable) != "0";

    /// <summary>The migrator refuses to run while the model differs from the snapshot; the sync step is what closes that gap.</summary>
    public static DbContextOptionsBuilder<TContext> AllowPendingModelChanges<TContext>(DbContextOptionsBuilder<TContext> builder)
        where TContext : DbContext =>
        Enabled
            ? builder.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
            : builder;

    public static async Task ApplyPendingModelChangesAsync(DbContext context, CancellationToken cancellationToken)
    {
        var services = ((IInfrastructure<IServiceProvider>)context).Instance;
        var migrationsAssembly = (IMigrationsAssembly)services.GetService(typeof(IMigrationsAssembly))!;
        var differ = (IMigrationsModelDiffer)services.GetService(typeof(IMigrationsModelDiffer))!;
        var generator = (IMigrationsSqlGenerator)services.GetService(typeof(IMigrationsSqlGenerator))!;
        var executor = (IMigrationCommandExecutor)services.GetService(typeof(IMigrationCommandExecutor))!;
        var connection = (IRelationalConnection)services.GetService(typeof(IRelationalConnection))!;
        var initializer = (IModelRuntimeInitializer)services.GetService(typeof(IModelRuntimeInitializer))!;
        var designTimeModel = (IDesignTimeModel)services.GetService(typeof(IDesignTimeModel))!;

        var snapshot = migrationsAssembly.ModelSnapshot?.Model;
        if (snapshot is IMutableModel mutable)
        {
            snapshot = mutable.FinalizeModel();
        }

        if (snapshot is not null)
        {
            snapshot = initializer.Initialize(snapshot);
        }

        var target = designTimeModel.Model;
        var operations = differ.GetDifferences(snapshot?.GetRelationalModel(), target.GetRelationalModel());
        if (operations.Count == 0)
        {
            return;
        }

        var commands = generator.Generate(operations, target.GetRelationalModel().Model);
        await executor.ExecuteNonQueryAsync(commands, connection, cancellationToken);
    }
}
