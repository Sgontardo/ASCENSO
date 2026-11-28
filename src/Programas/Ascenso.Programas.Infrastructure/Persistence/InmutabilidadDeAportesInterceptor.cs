using Ascenso.Programas.Domain.Programas;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// HU-29 (CA-29.4, design decisión 6, tercer nivel): ningún guardado puede modificar ni borrar un
/// <see cref="Aporte"/> o un <see cref="AjusteDeAporte"/>. Las correcciones se registran como ajustes nuevos.
/// Cubre el código que intente saltarse el dominio (por ejemplo, cambiar valores con <c>Entry(...).Property</c>).
/// </summary>
public sealed class InmutabilidadDeAportesInterceptor : SaveChangesInterceptor
{
    public static readonly InmutabilidadDeAportesInterceptor Instancia = new();

    private InmutabilidadDeAportesInterceptor() { }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Verificar(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Verificar(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Verificar(DbContext? context)
    {
        if (context is null) return;

        var alterado = context.ChangeTracker.Entries()
            .FirstOrDefault(e => e.Entity is Aporte or AjusteDeAporte
                                 && e.State is EntityState.Modified or EntityState.Deleted);

        if (alterado is not null)
        {
            throw new InvalidOperationException(
                $"{alterado.Entity.GetType().Name} es inmutable: no se modifica ni se borra; registre un ajuste.");
        }
    }
}
