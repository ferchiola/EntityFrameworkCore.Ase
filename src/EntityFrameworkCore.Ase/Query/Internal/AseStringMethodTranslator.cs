using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
///     Cubre lo mínimo verificado contra ASE real (ver DECISIONS.md, Fase 4): <c>UPPER</c>/<c>LOWER</c>/
///     <c>LTRIM</c>/<c>RTRIM</c> son sintaxis T-SQL idéntica, confirmado que existen en ASE.
///     <c>Substring</c> se agregó después (2026-11-30) traduciendo a <c>SUBSTRING(expr, start, length)</c>
///     — misma función y firma que T-SQL (3 argumentos siempre obligatorios en Sybase, a diferencia de
///     SQL Server donde el largo es opcional en la sintaxis; por eso acá también se calcula con
///     <c>LEN()</c> cuando el overload de un solo argumento no lo provee) y offset 1-based (.NET es
///     0-based, de ahí el <c>+1</c> al start). Sin verificar contra una instancia ASE real todavía (la
///     Trial local y la dedicada estaban las dos sin licencia válida en ese momento, ver DECISIONS.md) —
///     basado en documentación de Sybase/T-SQL, no en una corrida real. No cubre <c>Replace</c> ni
///     <c>IndexOf</c> — quedan para cuando haga falta.
/// </remarks>
public class AseStringMethodTranslator : IMethodCallTranslator
{
    private static readonly MethodInfo ToUpperMethodInfo = typeof(string).GetRuntimeMethod(nameof(string.ToUpper), [])!;
    private static readonly MethodInfo ToLowerMethodInfo = typeof(string).GetRuntimeMethod(nameof(string.ToLower), [])!;
    private static readonly MethodInfo TrimMethodInfo = typeof(string).GetRuntimeMethod(nameof(string.Trim), [])!;
    private static readonly MethodInfo TrimStartMethodInfo = typeof(string).GetRuntimeMethod(nameof(string.TrimStart), [])!;
    private static readonly MethodInfo TrimEndMethodInfo = typeof(string).GetRuntimeMethod(nameof(string.TrimEnd), [])!;
    private static readonly MethodInfo SubstringMethodInfoWithOneArg = typeof(string).GetRuntimeMethod(nameof(string.Substring), [typeof(int)])!;
    private static readonly MethodInfo SubstringMethodInfoWithTwoArgs = typeof(string).GetRuntimeMethod(nameof(string.Substring), [typeof(int), typeof(int)])!;

    private readonly ISqlExpressionFactory _sqlExpressionFactory;

    public AseStringMethodTranslator(ISqlExpressionFactory sqlExpressionFactory)
        => _sqlExpressionFactory = sqlExpressionFactory;

    public virtual SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if (instance is null)
        {
            return null;
        }

        string? function = null;

        if (method == ToUpperMethodInfo)
        {
            function = "UPPER";
        }
        else if (method == ToLowerMethodInfo)
        {
            function = "LOWER";
        }
        else if (method == TrimStartMethodInfo)
        {
            function = "LTRIM";
        }
        else if (method == TrimEndMethodInfo)
        {
            function = "RTRIM";
        }

        if (function is not null)
        {
            return _sqlExpressionFactory.Function(
                function,
                [instance],
                nullable: true,
                argumentsPropagateNullability: [true],
                typeof(string),
                instance.TypeMapping);
        }

        if (method == TrimMethodInfo)
        {
            return _sqlExpressionFactory.Function(
                "LTRIM",
                [
                    _sqlExpressionFactory.Function(
                        "RTRIM",
                        [instance],
                        nullable: true,
                        argumentsPropagateNullability: [true],
                        typeof(string),
                        instance.TypeMapping)
                ],
                nullable: true,
                argumentsPropagateNullability: [true],
                typeof(string),
                instance.TypeMapping);
        }

        if (method == SubstringMethodInfoWithOneArg || method == SubstringMethodInfoWithTwoArgs)
        {
            var startIndex = arguments[0];
            var oneBasedStart = _sqlExpressionFactory.Add(startIndex, _sqlExpressionFactory.Constant(1));

            var length = arguments.Count == 2
                ? arguments[1]
                : _sqlExpressionFactory.Subtract(
                    _sqlExpressionFactory.Function(
                        "LEN",
                        [instance],
                        nullable: true,
                        argumentsPropagateNullability: [true],
                        typeof(int)),
                    startIndex);

            return _sqlExpressionFactory.Function(
                "SUBSTRING",
                [instance, oneBasedStart, length],
                nullable: true,
                argumentsPropagateNullability: [true, true, true],
                typeof(string),
                instance.TypeMapping);
        }

        return null;
    }
}
