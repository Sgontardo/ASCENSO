using Ascenso.Desembolsos.Application.Abstracciones;
using Microsoft.AspNetCore.DataProtection;

namespace Ascenso.Desembolsos.Infrastructure.Seguridad;

public sealed class ProtectorDeDatos : IProtectorDeDatos
{
    public const string Proposito = "Ascenso.Desembolsos.DatosDePago";

    private readonly IDataProtector _protector;

    public ProtectorDeDatos(IDataProtectionProvider proveedor) =>
        _protector = proveedor.CreateProtector(Proposito);

    public string Proteger(string textoPlano) => _protector.Protect(textoPlano);

    public string Desproteger(string textoCifrado) => _protector.Unprotect(textoCifrado);
}
