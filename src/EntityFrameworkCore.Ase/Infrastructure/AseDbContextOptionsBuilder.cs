using EntityFrameworkCore.Ase.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Permite configuración específica de Ase sobre <see cref="DbContextOptions" />.
/// </summary>
/// <remarks>
///     Las instancias de esta clase se obtienen a través de <see cref="AseDbContextOptionsExtensions.UseAse(DbContextOptionsBuilder, string?, System.Action{AseDbContextOptionsBuilder}?)" />
///     — no está pensada para construirse directamente.
/// </remarks>
public class AseDbContextOptionsBuilder
    : RelationalDbContextOptionsBuilder<AseDbContextOptionsBuilder, AseOptionsExtension>
{
    public AseDbContextOptionsBuilder(DbContextOptionsBuilder optionsBuilder)
        : base(optionsBuilder)
    {
    }

    /// <summary>
    ///     Corrige, al leer, columnas <c>string</c> cuyos bytes reales en disco fueron escritos con un
    ///     charset distinto del que el servidor ASE declara como propio (ej. datos cargados por una
    ///     aplicación que nunca negoció el charset correctamente, mientras el servidor sigue declarando
    ///     su default histórico).
    /// </summary>
    /// <param name="actualCharset">
    ///     El charset con el que los bytes fueron realmente escritos (nombre reconocido por
    ///     <see cref="System.Text.Encoding.GetEncoding(string)" />, ej. <c>"windows-1252"</c>).
    /// </param>
    /// <param name="declaredCharset">
    ///     El charset que el servidor ASE declara/negocia (lo que <c>AdoNetCore.AseClient</c> usa hoy
    ///     para decodificar) — por defecto <c>"cp850"</c>, el default histórico típico de instalaciones
    ///     ASE en Windows (ver DECISIONS.md).
    /// </param>
    /// <remarks>
    ///     <para>
    ///         <b>Diagnóstico verificado</b>: un byte <c>0xED</c> es <c>í</c> en <c>windows-1252</c> pero
    ///         <c>Ý</c> en <c>cp850</c> — si columnas con acentos vuelven con letras cambiadas (ej.
    ///         "Martín" → "MartÝn"), es exactamente este patrón: los datos en disco son bytes de otro
    ///         charset (comúnmente <c>windows-1252</c>, el default de aplicaciones Windows) nunca
    ///         convertidos realmente a lo que el servidor cree tener, y ahora se decodifican con la
    ///         tabla equivocada.
    ///     </para>
    ///     <para>
    ///         El fix re-codifica el string ya (mal) decodificado usando <paramref name="declaredCharset" />
    ///         — recuperando los bytes crudos originales — y lo vuelve a decodificar con
    ///         <paramref name="actualCharset" />.
    ///     </para>
    ///     <para>
    ///         <b>Solo aplica en lectura</b> (no al escribir) — a propósito. Escrituras nuevas hechas a
    ///         través de este mismo provider ya quedan correctamente codificadas por el driver (round-trip
    ///         verificado contra ASE real, ver DECISIONS.md), así que aplicar el mismo fix también al
    ///         escribir corrompería datos que nunca estuvieron mal. <b>Importante</b>: si este
    ///         <see cref="DbContext" /> además <i>escribe</i> filas nuevas y las volvés a leer en la
    ///         misma sesión/proceso, esas filas nuevas — correctamente codificadas — van a pasar
    ///         igual por este fix pensado para datos legacy, y el resultado puede salir mal. Pensado
    ///         para contextos de solo lectura sobre datos existentes con este problema puntual, no como
    ///         un fix general de charset bidireccional.
    ///     </para>
    /// </remarks>
    public virtual AseDbContextOptionsBuilder FixMisdetectedCharset(string actualCharset, string declaredCharset = "cp850")
        => WithOption(e => e.WithMisdetectedCharsetFix(declaredCharset, actualCharset));
}
