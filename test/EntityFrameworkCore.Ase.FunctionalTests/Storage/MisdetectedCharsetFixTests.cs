using System.Text;
using AdoNetCore.AseClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EntityFrameworkCore.Ase.FunctionalTests.Storage;

/// <summary>
///     Tests de punta a punta contra ASE real para <see cref="AseDbContextOptionsBuilder.FixMisdetectedCharset" />.
/// </summary>
/// <remarks>
///     Reproduce el escenario real reportado (2026-07-31): una tabla con datos cargados por otra
///     aplicación que nunca negoció el charset — los bytes en disco son <c>windows-1252</c> genuinos,
///     pero el servidor ASE de este entorno declara <c>cp850</c> como su charset, y
///     <c>AdoNetCore.AseClient</c> decodifica con esa tabla (confirmado: byte <c>0xED</c> es <c>í</c> en
///     windows-1252 pero <c>Ý</c> en cp850 — "Martín" se lee "MartÝn").
///
///     Para reproducir esto contra la instancia de test (que normalmente sí tiene datos consistentes,
///     porque este mismo provider escribe y lee con el mismo charset) se insertan los bytes crudos de
///     windows-1252 directamente vía un parámetro <c>binary</c> + <c>CONVERT</c> en SQL — bypaseando
///     por completo la codificación de string del driver, para simular fielmente "datos que otra
///     aplicación escribió mal".
///
///     Desde 2026-07-31 <c>FixMisdetectedCharset</c> es un atajo que agrega
///     <c>ActualCharset=&lt;charset&gt;</c> al connection string — el fix real vive en
///     <c>Chiola.AseClient</c> (ver su propio <c>DECISIONS.md</c>), no acá. A diferencia de la versión
///     anterior (un <c>ValueConverter</c> de solo lectura a nivel EF Core), ahora es bidireccional —
///     ver <see cref="With_the_fix_newly_written_data_also_round_trips_correctly" />.
/// </remarks>
public class MisdetectedCharsetFixTests : IDisposable
{
    static MisdetectedCharsetFixTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static readonly string ConnectionString =
        $"Data Source={TestServer.Host};Port=5000;Database=master;Uid=sa;Pwd=Password;";

    private const string TableName = "AseProviderTestMisdetectedCharset";

    public MisdetectedCharsetFixTests()
    {
        using var connection = new AseConnection(ConnectionString);
        connection.Open();

        Exec(connection, $"IF OBJECT_ID('{TableName}') IS NOT NULL DROP TABLE {TableName}");
        Exec(connection, $"CREATE TABLE {TableName} (Id int PRIMARY KEY, Name varchar(50) NOT NULL)");

        // Bytes crudos de "San Martín 730" en windows-1252 (í = 0xED). Insertados vía CONVERT desde un
        // parámetro binary, no un parámetro string — así el driver nunca aplica su propia codificación
        // (cp850) sobre este valor, simulando fielmente datos ya mal cargados por otra aplicación.
        var rawWindows1252Bytes = new byte[] { 0x53, 0x61, 0x6E, 0x20, 0x4D, 0x61, 0x72, 0x74, 0xED, 0x6E, 0x20, 0x37, 0x33, 0x30 };

        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"INSERT INTO {TableName} (Id, Name) VALUES (1, CONVERT(varchar(50), @raw))";
        cmd.Parameters.Add(new AseParameter("@raw", rawWindows1252Bytes));
        cmd.ExecuteNonQuery();
    }

    public void Dispose()
    {
        using var connection = new AseConnection(ConnectionString);
        connection.Open();
        Exec(connection, $"IF OBJECT_ID('{TableName}') IS NOT NULL DROP TABLE {TableName}");
    }

    private static void Exec(AseConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    [Fact]
    public void Without_the_fix_the_value_reads_corrupted()
    {
        using var context = new PlainContext();

        var name = context.Rows.Single(r => r.Id == 1).Name;

        Assert.Equal("San MartÝn 730", name);
    }

    [Fact]
    public void With_the_fix_the_value_reads_correctly()
    {
        using var context = new FixedContext();

        var name = context.Rows.Single(r => r.Id == 1).Name;

        Assert.Equal("San Martín 730", name);
    }

    [Fact]
    public void With_the_fix_newly_written_data_also_round_trips_correctly()
    {
        // Unlike the old read-only ValueConverter-based fix, ActualCharset (see Chiola.AseClient's own
        // DECISIONS.md) is bidirectional - a row written and read back through the same FixedContext
        // should round-trip correctly, not just legacy data.
        const string original = "Configuración - Año - Ñandú - áéíóú";

        using (var context = new FixedContext())
        {
            context.Rows.Add(new Row { Id = 2, Name = original });
            context.SaveChanges();
        }

        using (var context = new FixedContext())
        {
            var name = context.Rows.Single(r => r.Id == 2).Name;
            Assert.Equal(original, name);
        }
    }

    private class PlainContext : DbContext
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseAse(ConnectionString);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().ToTable(TableName);
    }

    private class FixedContext : DbContext
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseAse(ConnectionString, o => o.FixMisdetectedCharset("windows-1252"));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().ToTable(TableName);
    }

    private class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }
}
