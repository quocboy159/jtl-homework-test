using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Shipping.Infrastructure.Database;

public static class SchemaDiffCheck
{
    public static IReadOnlyList<MigrationOperation> Compare(DbContext before, DbContext after)
    {
        var differ = after.GetService<IMigrationsModelDiffer>();
        var source = before.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        var target = after.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        return differ.GetDifferences(source, target);
    }

    public static IReadOnlyList<MigrationOperation> CompareWithSnapshot(DbContext context)
    {
        var snapshotModel = context.GetService<IMigrationsAssembly>().ModelSnapshot?.Model
            ?? throw new InvalidOperationException("No model snapshot found in the migrations assembly");

        var initializer = context.GetService<IModelRuntimeInitializer>();
        var source = initializer.Initialize(snapshotModel, designTime: true).GetRelationalModel();
        var target = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        return context.GetService<IMigrationsModelDiffer>().GetDifferences(source, target);
    }
}
