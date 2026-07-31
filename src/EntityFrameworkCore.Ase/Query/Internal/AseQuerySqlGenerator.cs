using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace EntityFrameworkCore.Ase.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     Paginación verificada contra una instancia real de ASE 16.1.0 (ver DECISIONS.md, Fase 4):
///     <list type="bullet">
///         <item><c>ORDER BY ... ROWS OFFSET {offset} LIMIT {limit}</c> — ni la sintaxis de SQL Server
///             (<c>OFFSET n ROWS FETCH NEXT m ROWS ONLY</c>) ni la de MySQL/Postgres
///             (<c>LIMIT n OFFSET m</c>) funcionan en ASE.</item>
///         <item>Skip-only: <c>ROWS OFFSET {offset}</c> sin <c>LIMIT</c> — funciona.</item>
///         <item>A diferencia de SQL Server, ASE <b>no exige</b> un <c>ORDER BY</c> para usar
///             <c>ROWS OFFSET</c>/<c>LIMIT</c> — no hace falta inyectar un "ORDER BY (SELECT 1)" de
///             relleno como hace <c>SqlServerQuerySqlGenerator</c>.</item>
///         <item>
///             <b><c>TOP</c> NO se usa</b>, a pesar de que ASE lo soporta (sin paréntesis, a diferencia
///             de SQL Server moderno) — se probó y confirmó que <b>ASE no acepta un parámetro en
///             <c>TOP</c></b> (<c>TOP @n</c> y <c>TOP (@n)</c> fallan con "Incorrect syntax"; solo
///             literales constantes funcionan). Como EF Core parametriza <c>Take(n)</c> por defecto
///             (para cachear el plan de query), <c>TOP</c> sería inutilizable en la práctica. En cambio,
///             el caso "solo Take, sin Skip" se resuelve con <c>ROWS OFFSET 0 LIMIT {limit}</c>, que sí
///             acepta parámetros en ambos lugares (confirmado contra la instancia real).
///         </item>
///     </list>
/// </remarks>
public class AseQuerySqlGenerator : QuerySqlGenerator
{
    public AseQuerySqlGenerator(QuerySqlGeneratorDependencies dependencies)
        : base(dependencies)
    {
    }

    // No se usa TOP — ver nota en el XML doc de la clase. GenerateLimitOffset cubre todos los casos.
    protected override void GenerateTop(SelectExpression selectExpression)
    {
    }

    protected override void GenerateLimitOffset(SelectExpression selectExpression)
    {
        if (selectExpression.Offset == null && selectExpression.Limit == null)
        {
            return;
        }

        Sql.AppendLine()
            .Append("ROWS OFFSET ");

        if (selectExpression.Offset != null)
        {
            Visit(selectExpression.Offset);
        }
        else
        {
            // Take-only (sin Skip): ROWS OFFSET no es opcional en esta sintaxis, se fuerza a 0.
            Sql.Append("0");
        }

        if (selectExpression.Limit != null)
        {
            Sql.Append(" LIMIT ");
            Visit(selectExpression.Limit);
        }
    }

    // true mientras se está generando la lista de proyección (SELECT <acá>) de CUALQUIER SelectExpression
    // (incluidas subqueries anidadas — ver GenerateProjection). false en cualquier otro lugar (WHERE,
    // HAVING, ON de un JOIN, etc.), que son posiciones de predicado.
    private bool _withinProjection;

    /// <remarks>
    ///     Verificado contra ASE real (probando <c>SELECT EXISTS(...)</c> vs.
    ///     <c>SELECT CASE WHEN EXISTS(...) THEN 1 ELSE 0 END</c> directo con <c>AseConnection</c>): a
    ///     diferencia de Postgres/SQLite moderno (que sí soportan <c>EXISTS</c> como valor escalar en la
    ///     lista de un <c>SELECT</c>, el default del <see cref="QuerySqlGenerator" /> base de EF Core 9),
    ///     ASE solo acepta <c>EXISTS</c>/<c>NOT EXISTS</c> en posición de predicado (<c>WHERE</c>,
    ///     <c>HAVING</c>, <c>ON</c>) — como valor tira "Incorrect syntax near the keyword 'EXISTS'". Esto
    ///     rompía cualquier <c>.Any()</c> usado como resultado final de una query (ej.
    ///     <c>context.Set&lt;T&gt;().Any(...)</c>), que EF Core traduce a un <c>SELECT</c> cuya única
    ///     proyección es el <see cref="ExistsExpression" />. En posición de predicado (dentro de un
    ///     <c>WHERE</c>, ej. un <c>.Any()</c> correlacionado dentro de un <c>.Where()</c>) el <c>EXISTS</c>
    ///     plano sí funciona y no hace falta envolverlo — confirmado también contra ASE real.
    /// </remarks>
    protected override void GenerateProjection(SelectExpression selectExpression)
    {
        var wasWithinProjection = _withinProjection;
        _withinProjection = true;
        try
        {
            base.GenerateProjection(selectExpression);
        }
        finally
        {
            _withinProjection = wasWithinProjection;
        }
    }

    protected override void GenerateExists(ExistsExpression existsExpression, bool negated)
    {
        if (!_withinProjection)
        {
            base.GenerateExists(existsExpression, negated);
            return;
        }

        Sql.Append("CASE WHEN ");
        base.GenerateExists(existsExpression, negated);
        Sql.Append(" THEN 1 ELSE 0 END");
    }
}
