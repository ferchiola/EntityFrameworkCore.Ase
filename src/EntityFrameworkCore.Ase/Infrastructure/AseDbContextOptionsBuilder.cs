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
    ///     Corrige columnas <c>string</c> cuyos bytes reales en disco fueron escritos con un charset
    ///     distinto del que el servidor ASE declara como propio (ej. datos cargados por una aplicación
    ///     que nunca negoció el charset correctamente, mientras el servidor sigue declarando su default
    ///     histórico).
    /// </summary>
    /// <param name="actualCharset">
    ///     El charset con el que los bytes fueron realmente escritos (nombre reconocido por
    ///     <see cref="System.Text.Encoding.GetEncoding(string)" />, ej. <c>"windows-1252"</c>).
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
    ///         Implementado a nivel driver (<c>Chiola.AseClient</c> ≥ 9.0.1, keyword de connection
    ///         string <c>ActualCharset</c>) desde 2026-07-31 en vez de a nivel EF Core — este método es
    ///         ahora solo un atajo que le agrega <c>ActualCharset=&lt;actualCharset&gt;</c> al connection
    ///         string, para no tener que editarlo a mano. Ver <c>DECISIONS.md</c> de este proyecto y de
    ///         <c>AseClient</c> para el porqué del cambio de lugar (una sola decodificación directa en
    ///         vez de deshacer una mala, aplica a cualquier consumidor del driver, y es bidireccional —
    ///         a diferencia de la versión anterior de este método, que solo corregía lecturas).
    ///     </para>
    ///     <para>
    ///         <b>No combinar con un <c>ActualCharset</c> ya presente en el connection string</b> — este
    ///         método simplemente lo agrega, sin deduplicar.
    ///     </para>
    /// </remarks>
    public virtual AseDbContextOptionsBuilder FixMisdetectedCharset(string actualCharset)
        => WithOption(e => (AseOptionsExtension)e.WithConnectionString(AppendActualCharset(e.ConnectionString, actualCharset)));

    private static string AppendActualCharset(string? connectionString, string actualCharset)
        => $"{connectionString};ActualCharset={actualCharset};";
}
