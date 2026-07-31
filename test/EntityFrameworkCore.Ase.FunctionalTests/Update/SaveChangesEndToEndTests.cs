using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EntityFrameworkCore.Ase.FunctionalTests.Update;

/// <summary>
///     Tests de punta a punta contra una instancia real de SAP ASE (no mocks) para el pipeline de
///     escritura (<c>SaveChanges()</c>) — <see cref="EntityFrameworkCore.Ase.Update.Internal.AseUpdateSqlGenerator" />
///     y <see cref="EntityFrameworkCore.Ase.Update.Internal.AseModificationCommandBatchFactory" />,
///     que hasta ahora solo se habían probado con Fase 4 (lectura) / Fase 5 (migraciones vía SQL
///     crudo), nunca a través del pipeline normal de INSERT/UPDATE/DELETE de EF Core.
/// </summary>
/// <remarks>
///     ASE no soporta <c>RETURNING</c> ni <c>OUTPUT</c> — <see cref="EntityFrameworkCore.Ase.Update.Internal.AseUpdateSqlGenerator" />
///     usa el patrón INSERT/UPDATE/DELETE + SELECT separado (<c>@@identity</c> / <c>@@rowcount</c>,
///     ver DECISIONS.md). Estos tests confirman que ese patrón funciona de punta a punta contra ASE
///     real, no solo que compile.
/// </remarks>
public class SaveChangesEndToEndTests : IDisposable
{
    private static readonly string ConnectionString =
        $"Data Source={TestServer.Host};Port=5000;Database=master;Uid=sa;Pwd=Password;";

    private readonly GadgetContext _context;

    public SaveChangesEndToEndTests()
    {
        _context = new GadgetContext();
        _context.Database.ExecuteSqlRaw("IF OBJECT_ID('AseProviderTestGadgets') IS NOT NULL DROP TABLE AseProviderTestGadgets");
        _context.Database.ExecuteSqlRaw(
            "CREATE TABLE AseProviderTestGadgets (Id int IDENTITY PRIMARY KEY, Name varchar(50) NOT NULL, Price decimal(18,2) NOT NULL)");
    }

    public void Dispose()
    {
        _context.Database.ExecuteSqlRaw("IF OBJECT_ID('AseProviderTestGadgets') IS NOT NULL DROP TABLE AseProviderTestGadgets");
        _context.Dispose();
    }

    [Fact]
    public void Insert_reads_back_the_generated_identity_value()
    {
        var gadget = new Gadget { Name = "Widget-o-matic", Price = 12.5m };

        _context.Gadgets.Add(gadget);
        _context.SaveChanges();

        Assert.True(gadget.Id > 0);

        using var verifyContext = new GadgetContext();
        var stored = verifyContext.Gadgets.Single(g => g.Id == gadget.Id);
        Assert.Equal("Widget-o-matic", stored.Name);
        Assert.Equal(12.5m, stored.Price);
    }

    [Fact]
    public void Insert_multiple_rows_reads_back_distinct_identity_values()
    {
        var first = new Gadget { Name = "First", Price = 1m };
        var second = new Gadget { Name = "Second", Price = 2m };

        _context.Gadgets.AddRange(first, second);
        _context.SaveChanges();

        Assert.True(first.Id > 0);
        Assert.True(second.Id > 0);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Update_persists_changes()
    {
        var gadget = new Gadget { Name = "Original", Price = 1m };
        _context.Gadgets.Add(gadget);
        _context.SaveChanges();

        gadget.Name = "Renamed";
        gadget.Price = 99.99m;
        _context.SaveChanges();

        using var verifyContext = new GadgetContext();
        var stored = verifyContext.Gadgets.Single(g => g.Id == gadget.Id);
        Assert.Equal("Renamed", stored.Name);
        Assert.Equal(99.99m, stored.Price);
    }

    [Fact]
    public void Delete_removes_the_row()
    {
        var gadget = new Gadget { Name = "Ephemeral", Price = 1m };
        _context.Gadgets.Add(gadget);
        _context.SaveChanges();
        var id = gadget.Id;

        _context.Gadgets.Remove(gadget);
        _context.SaveChanges();

        using var verifyContext = new GadgetContext();
        Assert.False(verifyContext.Gadgets.Any(g => g.Id == id));
    }

    [Fact]
    public void Insert_update_delete_in_a_single_SaveChanges_call()
    {
        var toUpdate = new Gadget { Name = "ToUpdate", Price = 1m };
        var toDelete = new Gadget { Name = "ToDelete", Price = 1m };
        _context.Gadgets.AddRange(toUpdate, toDelete);
        _context.SaveChanges();

        var toInsert = new Gadget { Name = "ToInsert", Price = 1m };
        toUpdate.Name = "Updated";
        _context.Gadgets.Add(toInsert);
        _context.Gadgets.Remove(toDelete);
        _context.SaveChanges();

        Assert.True(toInsert.Id > 0);

        using var verifyContext = new GadgetContext();
        Assert.Equal("Updated", verifyContext.Gadgets.Single(g => g.Id == toUpdate.Id).Name);
        Assert.False(verifyContext.Gadgets.Any(g => g.Id == toDelete.Id));
        Assert.True(verifyContext.Gadgets.Any(g => g.Id == toInsert.Id));
    }

    private class GadgetContext : DbContext
    {
        public DbSet<Gadget> Gadgets => Set<Gadget>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseAse(ConnectionString);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Gadget>().ToTable("AseProviderTestGadgets");
    }

    private class Gadget
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
    }
}
