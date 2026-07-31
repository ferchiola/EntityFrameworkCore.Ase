using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EntityFrameworkCore.Ase.Infrastructure.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     Mismo patrón que <c>SqlServerSingletonOptions</c>: <see cref="AseTypeMappingSource" /> es
///     Singleton y no puede tomar <see cref="IDbContextOptions" /> por constructor de forma directa
///     (no es un servicio resoluble así en el árbol de EF Core) — <see cref="ISingletonOptions" /> es
///     el mecanismo real por el que EF Core inicializa un servicio singleton con la config de un
///     <see cref="DbContext" /> concreto, llamando <see cref="Initialize" /> después de construirlo.
/// </remarks>
public class AseSingletonOptions : IAseSingletonOptions
{
    public virtual (string DeclaredCharset, string ActualCharset)? MisdetectedCharsetFix { get; private set; }

    public virtual void Initialize(IDbContextOptions options)
    {
        var aseOptions = options.FindExtension<AseOptionsExtension>();
        if (aseOptions != null)
        {
            MisdetectedCharsetFix = aseOptions.MisdetectedCharsetFix;
        }
    }

    public virtual void Validate(IDbContextOptions options)
    {
        var aseOptions = options.FindExtension<AseOptionsExtension>();

        if (aseOptions != null && MisdetectedCharsetFix != aseOptions.MisdetectedCharsetFix)
        {
            throw new InvalidOperationException(
                $"The '{nameof(AseDbContextOptionsBuilder.FixMisdetectedCharset)}' option cannot be "
                + $"changed on a {nameof(DbContext)} that uses {nameof(DbContextOptionsBuilder.UseInternalServiceProvider)} "
                + "with a service provider that was already built with a different value for this option.");
        }
    }
}
