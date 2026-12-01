using System.Net;
using System.Text.RegularExpressions;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;

namespace Clinica.Api.IntegrationTests.Plataforma;

/// <summary>
/// Varredura da matriz perfil × recurso (TDD §13.2): percorre todos os endpoints de <c>/api/v1</c> e confronta
/// o comportamento real com a tabela abaixo (RNF-01, DT-30).
/// </summary>
[TestClass]
public sealed partial class MatrizAutorizacaoTests
{
    private const string Anonimo = "anonimo";

    /// <summary>Qualquer usuário autenticado.</summary>
    private const string Autenticado = "AMRP";

    private const string Administrador = "A";
    private const string AdministradorOuRecepcao = "AR";
    private const string Interno = "AMR";
    private const string Medico = "M";
    private const string Paciente = "P";

    /// <summary>Letras dos perfis: A = Administrador, M = Médico, R = Recepção, P = Paciente.</summary>
    private static readonly (char Letra, string Perfil)[] Perfis =
        [('A', "Administrador"), ('M', "Medico"), ('R', "Recepcao"), ('P', "Paciente")];

    /// <summary>Cópia da matriz do TDD §13.2, por rota: perfis permitidos (ou <see cref="Anonimo"/>).</summary>
    private static readonly Dictionary<string, string> Matriz = new()
    {
        ["POST /api/v1/auth/login"] = Anonimo,
        ["GET /api/v1/auth/sessao"] = Anonimo,
        ["POST /api/v1/auth/esqueci-senha"] = Anonimo,
        ["POST /api/v1/auth/redefinir-senha"] = Anonimo,
        ["POST /api/v1/auth/logout"] = Autenticado,

        ["POST /api/v1/portal/cadastro"] = Anonimo,
        ["POST /api/v1/portal/cadastro/confirmar"] = Anonimo,
        ["POST /api/v1/portal/meu-cadastro"] = Paciente,
        ["GET /api/v1/portal/turnos"] = Paciente,
        ["GET /api/v1/portal/tipos-atendimento"] = Paciente,
        ["POST /api/v1/portal/turnos"] = Paciente,
        ["PUT /api/v1/portal/turnos/{id:guid}/reprogramar"] = Paciente,
        ["POST /api/v1/portal/turnos/{id:guid}/cancelar"] = Paciente,

        ["GET /api/v1/usuarios"] = Administrador,
        ["POST /api/v1/usuarios"] = Administrador,
        ["PUT /api/v1/usuarios/{id:guid}"] = Administrador,
        ["POST /api/v1/usuarios/{id:guid}/desativar"] = Administrador,

        ["GET /api/v1/medicos"] = Autenticado,
        ["POST /api/v1/medicos"] = Administrador,
        ["PUT /api/v1/medicos/{id:guid}"] = Administrador,
        ["GET /api/v1/medicos/{id:guid}/agenda"] = AdministradorOuRecepcao,
        ["PUT /api/v1/medicos/{id:guid}/agenda"] = Administrador,
        ["GET /api/v1/medicos/{id:guid}/horarios-livres"] = "ARP",

        ["GET /api/v1/tipos-atendimento"] = Interno,
        ["POST /api/v1/tipos-atendimento"] = Administrador,
        ["PUT /api/v1/tipos-atendimento/{id:guid}"] = Administrador,

        ["GET /api/v1/parametros"] = Interno,
        ["PUT /api/v1/parametros"] = Administrador,

        ["GET /api/v1/pacientes"] = Interno,
        ["GET /api/v1/pacientes/{id:guid}"] = Interno,
        ["POST /api/v1/pacientes"] = AdministradorOuRecepcao,
        ["PUT /api/v1/pacientes/{id:guid}"] = AdministradorOuRecepcao,

        ["GET /api/v1/pacientes/{id:guid}/evolucoes"] = Medico,
        ["POST /api/v1/pacientes/{id:guid}/evolucoes"] = Medico,
        ["PUT /api/v1/evolucoes/{id:guid}"] = Medico,

        ["GET /api/v1/turnos"] = Interno,
        ["POST /api/v1/turnos"] = AdministradorOuRecepcao,
        ["PUT /api/v1/turnos/{id:guid}/reprogramar"] = AdministradorOuRecepcao,
        ["POST /api/v1/turnos/{id:guid}/cancelar"] = AdministradorOuRecepcao,

        ["GET /api/v1/controles"] = Interno,
        ["GET /api/v1/controles/lista-trabalho"] = AdministradorOuRecepcao,
        ["GET /api/v1/controles/indicadores"] = AdministradorOuRecepcao,
        ["GET /api/v1/controles/{id:guid}/tentativas-contato"] = AdministradorOuRecepcao,
        ["POST /api/v1/controles/{id:guid}/tentativas-contato"] = AdministradorOuRecepcao,
        ["POST /api/v1/controles/{id:guid}/cancelar"] = Interno,

        ["GET /api/v1/cobrancas/previa"] = AdministradorOuRecepcao,
        ["GET /api/v1/cobrancas"] = AdministradorOuRecepcao,
        ["POST /api/v1/cobrancas"] = AdministradorOuRecepcao,
        ["POST /api/v1/cobrancas/{id:guid}/estornar"] = AdministradorOuRecepcao,
        ["POST /api/v1/caixa/fechamentos"] = AdministradorOuRecepcao,
        ["GET /api/v1/caixa/fechamentos/{data}"] = AdministradorOuRecepcao,

        ["GET /api/v1/relatorios/faturamento"] = Administrador,
        ["GET /api/v1/relatorios/faturamento/exportar"] = Administrador,
    };

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametro();

    /// <summary>Rotas de <c>/api/v1</c> registradas, com seus metadados de autorização.</summary>
    private static List<(string Chave, string Url, bool Anonimo, bool Protegido)> RotasRegistradas(ApiFactory fabrica)
    {
        using var cliente = fabrica.CreateClient(); // força a construção do host
        var fonte = fabrica.Services.GetRequiredService<EndpointDataSource>();
        var id = Guid.Empty.ToString();
        return [.. fonte.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/v1", StringComparison.Ordinal))
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(metodo => (e, metodo)))
            .Select(x =>
            {
                var texto = x.e.RoutePattern.RawText!.TrimEnd('/'); // grupos com rota vazia terminam em "/"
                var url = Parametro().Replace(texto, m => m.Value.Contains("guid") ? id : "2026-11-18");
                return ($"{x.metodo} {texto}", url,
                    x.e.Metadata.GetMetadata<IAllowAnonymous>() is not null,
                    x.e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0);
            })];
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage r)
    {
        var corpo = await r.Content.ReadAsStringAsync();
        return corpo.Length == 0 ? "http.403" : System.Text.Json.JsonDocument.Parse(corpo).RootElement.GetProperty("code").GetString();
    }

    [TestMethod]
    public async Task Toda_rota_declara_policy_ou_AllowAnonymous_e_a_tabela_cobre_todas()
    {
        await using var c = await Cenario.IniciarAsync();
        var rotas = RotasRegistradas(c.Fabrica);

        rotas.Count.ShouldBeGreaterThanOrEqualTo(45, "a varredura não pode passar vazia");
        rotas.Where(r => !r.Anonimo && !r.Protegido).Select(r => r.Chave)
            .ShouldBeEmpty("rotas sem policy nem AllowAnonymous");
        rotas.Select(r => r.Chave).Order().ToArray().ShouldBe(Matriz.Keys.Order().ToArray(), customMessage: "a tabela da matriz deve cobrir exatamente as rotas");
    }

    [TestMethod]
    public async Task Cada_rota_responde_401_sem_sessao_e_403_ou_liberada_conforme_o_perfil()
    {
        await using var c = await Cenario.IniciarAsync();
        var navegadores = new Dictionary<char, Navegador>
        {
            ['A'] = c.Admin,
            ['M'] = await c.EntrarComoAsync("Medico"),
            ['R'] = await c.EntrarComoAsync("Recepcao"),
            ['P'] = await c.EntrarComoAsync("Paciente"),
        };
        var anonimo = c.Fabrica.NovoNavegador();
        // O logout encerra a sessão; vai por último em cada perfil.
        var rotas = RotasRegistradas(c.Fabrica).OrderBy(r => r.Url.EndsWith("/logout", StringComparison.Ordinal)).ToList();
        var falhas = new List<string>();

        foreach (var (chave, url, _, _) in rotas)
        {
            var permitidos = Matriz[chave];
            var metodo = new HttpMethod(chave.Split(' ')[0]);

            using (var semSessao = await anonimo.EnviarAsync(metodo, url))
            {
                var esperado401 = permitidos != Anonimo;
                if ((semSessao.StatusCode == HttpStatusCode.Unauthorized) != esperado401)
                {
                    falhas.Add($"{chave} sem sessão: {(int)semSessao.StatusCode}");
                }

                if (semSessao.StatusCode == HttpStatusCode.Forbidden)
                {
                    falhas.Add($"{chave} sem sessão devolveu 403");
                }
            }

            if (permitidos == Anonimo)
            {
                continue;
            }

            foreach (var (letra, perfil) in Perfis)
            {
                using var r = await navegadores[letra].EnviarAsync(metodo, url);
                var liberado = permitidos.Contains(letra);
                // 403 da policy vem do UseStatusCodePages (http.403); 403 de regra de negócio (ex.: cadastro pendente) tem outro código.
                var bloqueado = r.StatusCode == HttpStatusCode.Unauthorized
                    || (r.StatusCode == HttpStatusCode.Forbidden && await CodigoAsync(r) == "http.403");
                if (!liberado && r.StatusCode != HttpStatusCode.Forbidden)
                {
                    falhas.Add($"{chave} como {perfil}: esperado 403, veio {(int)r.StatusCode}");
                }
                else if (liberado && bloqueado)
                {
                    falhas.Add($"{chave} como {perfil}: liberado pela matriz, veio {(int)r.StatusCode}");
                }
            }
        }

        falhas.ShouldBeEmpty(string.Join(Environment.NewLine, falhas));
    }
}
