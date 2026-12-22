using Ascenso.Desembolsos.Application.Auditoria;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Auditoria;

public sealed class ObtenerComprobanteDeAuditoriaHandlerTests
{
    private readonly IComprobanteDeAuditoriaQueries _queries = Substitute.For<IComprobanteDeAuditoriaQueries>();

    private ObtenerComprobanteDeAuditoriaHandler Handler() => new(_queries);

    [Fact]
    public async Task Handle_DocumentoExistente_DevuelveArchivoPdfYMetadatos()
    {
        var documentoId = Guid.NewGuid();
        var archivo = new ArchivoDeAuditoriaDto(
            [1, 2, 3, 4],
            $"comprobante-desembolso-{documentoId:D}.pdf",
            "application/pdf");
        _queries.ObtenerAsync(documentoId, Arg.Any<CancellationToken>()).Returns(archivo);

        var resultado = await Handler().Handle(
            new ObtenerComprobanteDeAuditoria(documentoId), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().BeSameAs(archivo);
        resultado.Valor.Contenido.Should().Equal(1, 2, 3, 4);
        resultado.Valor.NombreArchivo.Should().Be($"comprobante-desembolso-{documentoId:D}.pdf");
        resultado.Valor.ContentType.Should().Be("application/pdf");
        await _queries.Received(1).ObtenerAsync(documentoId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DocumentoAusente_DevuelveErrorNoEncontrado()
    {
        var documentoId = Guid.NewGuid();
        _queries.ObtenerAsync(documentoId, Arg.Any<CancellationToken>())
            .Returns((ArchivoDeAuditoriaDto?)null);

        var resultado = await Handler().Handle(
            new ObtenerComprobanteDeAuditoria(documentoId), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().EndWith("NoEncontrado");
        await _queries.Received(1).ObtenerAsync(documentoId, Arg.Any<CancellationToken>());
    }
}
