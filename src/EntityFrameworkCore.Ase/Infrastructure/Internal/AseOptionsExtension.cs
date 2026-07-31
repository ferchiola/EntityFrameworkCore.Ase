using System.Collections.Generic;
using EntityFrameworkCore.Ase.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EntityFrameworkCore.Ase.Infrastructure.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class AseOptionsExtension : RelationalOptionsExtension
{
    private DbContextOptionsExtensionInfo? _info;

    public AseOptionsExtension()
    {
    }

    // NB: When adding new options, make sure to update the copy ctor below.
    protected AseOptionsExtension(AseOptionsExtension copyFrom)
        : base(copyFrom)
    {
        MisdetectedCharsetFix = copyFrom.MisdetectedCharsetFix;
    }

    /// <summary>
    ///     Ver <see cref="AseDbContextOptionsBuilder.FixMisdetectedCharset(string, string)" />.
    /// </summary>
    public virtual (string DeclaredCharset, string ActualCharset)? MisdetectedCharsetFix { get; private set; }

    public virtual AseOptionsExtension WithMisdetectedCharsetFix(string declaredCharset, string actualCharset)
    {
        var clone = (AseOptionsExtension)Clone();
        clone.MisdetectedCharsetFix = (declaredCharset, actualCharset);
        return clone;
    }

    public override DbContextOptionsExtensionInfo Info
        => _info ??= new ExtensionInfo(this);

    protected override RelationalOptionsExtension Clone()
        => new AseOptionsExtension(this);

    public override void ApplyServices(IServiceCollection services)
        => services.AddEntityFrameworkAse();

    /// <summary>
    ///     <see cref="IDbContextOptionsExtension.ApplyDefaults" /> es un default interface method — sin este
    ///     passthrough explícito no queda visible al llamarlo sobre una referencia tipada
    ///     <see cref="AseOptionsExtension" /> (como hace <c>AseDbContextOptionsBuilderExtensions</c>). Ase
    ///     todavía no tiene defaults dinámicos que aplicar, así que por ahora es un no-op.
    /// </summary>
    public virtual IDbContextOptionsExtension ApplyDefaults(IDbContextOptions options)
        => this;

    // GetServiceProviderHashCode se hereda de RelationalExtensionInfo tal cual (solo afecta el
    // bucketing interno del cache de service providers, no la corrección — ShouldUseSameServiceProvider
    // de abajo es la comparación real, mismo criterio que usa SqlServerOptionsExtension.ExtensionInfo
    // para sus propias opciones, ej. SqlServerCompatibilityLevel).
    private sealed class ExtensionInfo : RelationalExtensionInfo
    {
        public ExtensionInfo(IDbContextOptionsExtension extension)
            : base(extension)
        {
        }

        private new AseOptionsExtension Extension
            => (AseOptionsExtension)base.Extension;

        /// <remarks>
        ///     <see cref="EntityFrameworkCore.Ase.Storage.Internal.AseTypeMappingSource" /> es Singleton y
        ///     lee <see cref="MisdetectedCharsetFix" />
        ///     en su constructor — sin este override, dos <see cref="DbContext" /> con distinto valor de
        ///     esa opción podrían terminar compartiendo el mismo service provider interno (y por lo tanto
        ///     la misma instancia de <see cref="AseTypeMappingSource" />, con la config de uno "filtrando"
        ///     al otro) — mismo patrón que usa <c>SqlServerOptionsExtension.ExtensionInfo</c> para sus
        ///     propias opciones que afectan servicios singleton (ej. <c>SqlServerCompatibilityLevel</c>).
        /// </remarks>
        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other)
            => other is ExtensionInfo otherInfo
                && Extension.MisdetectedCharsetFix == otherInfo.Extension.MisdetectedCharsetFix;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
            => debugInfo["Ase"] = "1";
    }
}
