using Clinica.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clinica.Api.IntegrationTests.Plataforma;

[TestClass]
public sealed class TratadorDeExcecoesTests
{
    private sealed class ProblemasFalso : IProblemDetailsService
    {
        public ProblemDetailsContext? Escrito { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            Escrito = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Escrito = context;
            return ValueTask.FromResult(true);
        }
    }

    [TestMethod]
    public async Task Requisicao_invalida_vira_400_com_codigo_estavel()
    {
        var problemas = new ProblemasFalso();
        var tratador = new TratadorDeExcecoes(problemas, NullLogger<TratadorDeExcecoes>.Instance);
        var http = new DefaultHttpContext();

        var tratada = await tratador.TryHandleAsync(http, new RequisicaoInvalidaException("auth.link_invalido", "O link expirou."), CancellationToken.None);

        tratada.ShouldBeTrue();
        http.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problemas.Escrito.ShouldNotBeNull();
        problemas.Escrito.ProblemDetails.Extensions["code"].ShouldBe("auth.link_invalido");
        problemas.Escrito.ProblemDetails.Detail.ShouldBe("O link expirou.");
    }
}
