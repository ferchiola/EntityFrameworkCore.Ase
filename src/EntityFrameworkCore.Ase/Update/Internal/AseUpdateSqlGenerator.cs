using System.Text;
using Microsoft.EntityFrameworkCore.Update;

namespace EntityFrameworkCore.Ase.Update.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     El <see cref="UpdateSqlGenerator" /> base de EF Core 9 genera por defecto una cláusula
///     <c>RETURNING</c> (estilo Postgres/SQLite moderno) para leer valores generados por la base
///     (IDENTITY) o para chequeo de concurrencia. ASE no soporta <c>RETURNING</c> ni el <c>OUTPUT</c>
///     de SQL Server — no hay ninguna forma de leer el valor insertado en el mismo statement. Por eso
///     se hereda de <see cref="UpdateAndSelectSqlGenerator" /> (el mismo patrón que usa este provider
///     de MySQL/Pomelo, y que usaba SQLite antes de la versión 3.35): INSERT/UPDATE/DELETE seguido de
///     un SELECT separado (mismo batch, sin round-trip adicional) que lee el valor generado o confirma
///     las filas afectadas.
/// </remarks>
public class AseUpdateSqlGenerator : UpdateAndSelectSqlGenerator
{
    public AseUpdateSqlGenerator(UpdateSqlGeneratorDependencies dependencies)
        : base(dependencies)
    {
    }

    /// <remarks>
    ///     ASE no tiene un equivalente a <c>SCOPE_IDENTITY()</c> (ver DECISIONS.md, Fase 0) — la
    ///     variable global de sesión <c>@@identity</c> es la única forma documentada de leer el último
    ///     valor IDENTITY generado. Verificado contra ASE real (ver DECISIONS.md).
    /// </remarks>
    protected override void AppendIdentityWhereCondition(
        StringBuilder commandStringBuilder,
        IColumnModification columnModification)
    {
        SqlGenerationHelper.DelimitIdentifier(commandStringBuilder, columnModification.ColumnName);
        commandStringBuilder.Append(" = ").Append("@@identity");
    }

    /// <remarks>
    ///     <c>@@rowcount</c> es la variable global de sesión que expone la cantidad de filas afectadas
    ///     por el statement anterior — heredada de Sybase, existe también en SQL Server. Verificado
    ///     contra ASE real que retiene su valor entre el INSERT/UPDATE/DELETE y el SELECT que se
    ///     ejecuta a continuación en el mismo batch (ver DECISIONS.md).
    /// </remarks>
    protected override ResultSetMapping AppendSelectAffectedCountCommand(
        StringBuilder commandStringBuilder,
        string name,
        string? schema,
        int commandPosition)
    {
        commandStringBuilder
            .Append("SELECT @@rowcount")
            .AppendLine(SqlGenerationHelper.StatementTerminator)
            .AppendLine();

        return ResultSetMapping.LastInResultSet | ResultSetMapping.ResultSetWithRowsAffectedOnly;
    }

    protected override void AppendRowsAffectedWhereCondition(
        StringBuilder commandStringBuilder,
        int expectedRowsAffected)
        => commandStringBuilder.Append("@@rowcount = ").Append(expectedRowsAffected);
}
