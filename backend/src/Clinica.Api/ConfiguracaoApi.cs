using System.Security.Claims;
using System.Threading.RateLimiting;
using Clinica.Application.Auth;
using Clinica.Application.Common;
using Clinica.Domain.Shared;
using Clinica.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clinica.Api;

/// <summary>Registro dos serviços específicos da API.</summary>
public static class ConfiguracaoApi
{
    /// <summary>Política de limite por IP dos endpoints anônimos de acesso (DT-22): login, cadastro, confirmação e senha.</summary>
    public const string PoliticaLimiteAcesso = "acesso";

    /// <summary>Perfis e policies de autorização (TDD §10.1).</summary>
    public static class Policies
    {
        /// <summary>Apenas Administrador.</summary>
        public const string Administrador = "Administrador";

        /// <summary>Apenas Recepção.</summary>
        public const string Recepcao = "Recepcao";

        /// <summary>Apenas Médico.</summary>
        public const string Medico = "Medico";

        /// <summary>Apenas Paciente (portal).</summary>
        public const string Paciente = "Paciente";

        /// <summary>Administrador ou Recepção.</summary>
        public const string AdministradorOuRecepcao = "AdministradorOuRecepcao";

        /// <summary>Administrador, Recepção ou Paciente (horários livres, API-28).</summary>
        public const string HorariosLivres = "HorariosLivres";

        /// <summary>Administrador, Médico ou Recepção.</summary>
        public const string Interno = "Interno";

        /// <summary>Conteúdo clínico: apenas Médico.</summary>
        public const string ConteudoClinico = "ConteudoClinico";
    }

    /// <summary>Registra ProblemDetails, anti-CSRF, autorização, OpenAPI e health checks.</summary>
    public static IServiceCollection AddApi(this IServiceCollection servicos)
    {
        servicos.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
        {
            c.ProblemDetails.Extensions["traceId"] = c.HttpContext.TraceIdentifier;
            c.ProblemDetails.Extensions.TryAdd("code", $"http.{c.ProblemDetails.Status}");
        });
        servicos.AddExceptionHandler<TratadorDeExcecoes>();

        servicos.AddAntiforgery(o =>
        {
            o.HeaderName = ValidacaoAntiforgeryFilter.NomeCabecalho;
            o.Cookie.Name = "__Host-clinica-antiforgery";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.Path = "/";
        });

        servicos.AddAuthorizationBuilder()
            .AddPolicy(Policies.Administrador, p => p.RequireRole("Administrador"))
            .AddPolicy(Policies.Medico, p => p.RequireRole("Medico"))
            .AddPolicy(Policies.Recepcao, p => p.RequireRole("Recepcao"))
            .AddPolicy(Policies.Paciente, p => p.RequireRole("Paciente"))
            .AddPolicy(Policies.AdministradorOuRecepcao, p => p.RequireRole("Administrador", "Recepcao"))
            .AddPolicy(Policies.HorariosLivres, p => p.RequireRole("Administrador", "Recepcao", "Paciente"))
            .AddPolicy(Policies.Interno, p => p.RequireRole("Administrador", "Medico", "Recepcao"))
            .AddPolicy(Policies.ConteudoClinico, p => p.RequireRole("Medico"));

        servicos.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(PoliticaLimiteAcesso, http =>
            {
                // Lido quando o limiter do IP é criado; os testes ajustam o limite pela configuração do host.
                var config = http.RequestServices.GetRequiredService<IConfiguration>().GetSection("Seguranca:LimiteAcesso");
                var ip = http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
                return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = config.GetValue("Permitidas", 10),
                    Window = TimeSpan.FromSeconds(config.GetValue("JanelaSegundos", 60)),
                    QueueLimit = 0,
                });
            });
            o.OnRejected = async (contexto, ct) =>
            {
                var resposta = contexto.HttpContext.Response;
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    resposta.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                resposta.StatusCode = StatusCodes.Status429TooManyRequests;
                await resposta.WriteAsJsonAsync(
                    new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Muitas tentativas",
                        Detail = "Muitas tentativas em pouco tempo. Aguarde um instante e tente novamente.",
                        Extensions = { ["code"] = "seguranca.limite_excedido", ["traceId"] = contexto.HttpContext.TraceIdentifier },
                    },
                    options: null, contentType: "application/problem+json", cancellationToken: ct);
            };
        });

        servicos.AddScoped<IUsuarioAtual, UsuarioAtualHttp>();
        servicos.AddOpenApi();
        servicos.AddHealthChecks().AddDbContextCheck<ClinicaDbContext>("postgres", tags: ["ready"]);
        return servicos;
    }
}

/// <summary>Lê o usuário, o IP e a correlação da requisição corrente.</summary>
public sealed class UsuarioAtualHttp(IHttpContextAccessor http) : IUsuarioAtual
{
    private HttpContext? Contexto => http.HttpContext;

    /// <inheritdoc />
    public Guid? Id => Guid.TryParse(Contexto?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <inheritdoc />
    public string? Perfil => Contexto?.User.FindFirstValue(ClaimTypes.Role);

    /// <inheritdoc />
    public string? Ip
    {
        get
        {
            var ip = Contexto?.Connection.RemoteIpAddress;
            // Remove o escopo de IPv6 e o mapeamento IPv4, para caber na coluna inet.
            return ip is null ? null : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString().Split('%')[0];
        }
    }

    /// <inheritdoc />
    public string? CorrelationId => Contexto?.Items[CorrelacaoMiddleware.ChaveItem] as string ?? Contexto?.TraceIdentifier;
}

/// <summary>Propaga <c>X-Correlation-Id</c> (ou gera um novo) para logs, auditoria e resposta.</summary>
public sealed class CorrelacaoMiddleware(RequestDelegate proximo)
{
    /// <summary>Cabeçalho de correlação.</summary>
    public const string Cabecalho = "X-Correlation-Id";

    /// <summary>Chave em <c>HttpContext.Items</c>.</summary>
    public const string ChaveItem = "CorrelationId";

    /// <summary>Executa o middleware.</summary>
    public async Task InvokeAsync(HttpContext contexto)
    {
        var recebido = contexto.Request.Headers[Cabecalho].ToString();
        // Limita o tamanho e descarta valores vazios para não poluir logs nem estourar a coluna (varchar 64).
        var id = string.IsNullOrWhiteSpace(recebido) || recebido.Length > 64 ? Guid.CreateVersion7().ToString("N") : recebido;
        contexto.Items[ChaveItem] = id;
        contexto.Response.Headers[Cabecalho] = id;
        using (Serilog.Context.LogContext.PushProperty("CorrelationId", id))
        {
            await proximo(contexto);
        }
    }
}

/// <summary>
/// Acrescenta os cabeçalhos de segurança a toda resposta e <c>Cache-Control: no-store</c> às rotas de <c>/api</c>, inclusive nos erros
/// (DT-22, TDD §13.5). HSTS e a CSP da SPA ficam com o proxy (CloudFront/Nginx).
/// </summary>
public sealed class CabecalhosSegurancaMiddleware(RequestDelegate proximo)
{
    /// <summary>Executa o middleware.</summary>
    public Task InvokeAsync(HttpContext contexto)
    {
        // OnStarting roda logo antes do envio, então vale também para respostas geradas por tratadores de erro.
        contexto.Response.OnStarting(() =>
        {
            var cabecalhos = contexto.Response.Headers;
            cabecalhos["X-Content-Type-Options"] = "nosniff";
            cabecalhos["Referrer-Policy"] = "no-referrer";
            cabecalhos["X-Frame-Options"] = "DENY";
            if (contexto.Request.Path.StartsWithSegments("/api"))
            {
                cabecalhos.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });
        return proximo(contexto);
    }
}

/// <summary>Traduz exceções em ProblemDetails com <c>code</c> e <c>traceId</c> (DT-39).</summary>
public sealed class TratadorDeExcecoes(IProblemDetailsService problemas, ILogger<TratadorDeExcecoes> log) : IExceptionHandler
{
    // Violação de índice único sob concorrência: vira o mesmo 409 da checagem prévia (DT-14).
    private static string CodigoDeUnicidade(string? indice) => indice switch
    {
        not null when indice.Contains("pacientes", StringComparison.Ordinal) && indice.Contains("cpf", StringComparison.Ordinal) => "paciente.cpf_duplicado",
        not null when indice.Contains("pacientes", StringComparison.Ordinal) && indice.Contains("email", StringComparison.Ordinal) => "paciente.email_duplicado",
        not null when indice.Contains("turnos_medico_inicio", StringComparison.Ordinal) => "turno.horario_ocupado",
        not null when indice.Contains("cobrancas_turno_ativa", StringComparison.Ordinal) => "cobranca.turno_ja_cobrado",
        not null when indice.Contains("fechamentos_caixa_data", StringComparison.Ordinal) => "caixa.ja_fechado",
        _ => "concorrencia.conflito",
    };

    private static string MensagemDeUnicidade(string codigo) => codigo switch
    {
        "paciente.cpf_duplicado" => "Já existe um paciente com este CPF.",
        "paciente.email_duplicado" => "Já existe um paciente com este e-mail.",
        "turno.horario_ocupado" => "O horário já está ocupado para este médico.",
        "cobranca.turno_ja_cobrado" => "Este turno já tem uma cobrança ativa.",
        "caixa.ja_fechado" => "O caixa desta data já foi fechado.",
        _ => "O registro foi alterado por outra pessoa. Recarregue e tente novamente.",
    };

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        var (status, titulo, codigo) = excecao switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Dados inválidos", "validacao.invalida"),
            DomainException d => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio violada", d.Codigo),
            RequisicaoInvalidaException r => (StatusCodes.Status400BadRequest, "Requisição inválida", r.Codigo),
            NaoAutenticadoException n => (StatusCodes.Status401Unauthorized, "Não autenticado", n.Codigo),
            ProibidoException p => (StatusCodes.Status403Forbidden, "Proibido", p.Codigo),
            ConflitoException c => (StatusCodes.Status409Conflict, "Conflito", c.Codigo),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflito de concorrência", "concorrencia.conflito"),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } =>
                (StatusCodes.Status409Conflict, "Conflito", CodigoDeUnicidade(pg.ConstraintName)),
            NaoEncontradoException => (StatusCodes.Status404NotFound, "Não encontrado", "http.404"),
            _ => (StatusCodes.Status500InternalServerError, "Erro interno", "erro.interno"),
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            log.LogError(excecao, "Exceção não tratada em {Path}", contexto.Request.Path.Value);
        }

        var detalhe = status == StatusCodes.Status500InternalServerError ? "Ocorreu um erro inesperado."
            : excecao is DbUpdateConcurrencyException ? "O registro foi alterado por outra pessoa. Recarregue e tente novamente."
            : excecao is DbUpdateException ? MensagemDeUnicidade(codigo)
            : excecao.Message;
        var problema = new ProblemDetails { Status = status, Title = titulo, Detail = detalhe };
        problema.Extensions["code"] = codigo;
        if (excecao is ValidationException v)
        {
            problema.Detail = "Um ou mais campos são inválidos.";
            problema.Extensions["errors"] = v.Errors
                .GroupBy(e => char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..])
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        }

        if (excecao is ConflitoException { Dados: { } dados })
        {
            problema.Extensions["existente"] = dados;
        }

        contexto.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext { HttpContext = contexto, ProblemDetails = problema });
    }
}

/// <summary>
/// Exige <c>X-XSRF-TOKEN</c> válido em POST, PUT, PATCH e DELETE sob <c>/api/v1</c>, inclusive o login (DT-45).
/// </summary>
public sealed class ValidacaoAntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    /// <summary>Cabeçalho que leva o token de requisição.</summary>
    public const string NomeCabecalho = "X-XSRF-TOKEN";

    /// <summary>Cookie legível pela SPA com o token de requisição.</summary>
    public const string NomeCookieToken = "__Host-XSRF-TOKEN";

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        var http = contexto.HttpContext;
        if (HttpMethods.IsPost(http.Request.Method) || HttpMethods.IsPut(http.Request.Method)
            || HttpMethods.IsPatch(http.Request.Method) || HttpMethods.IsDelete(http.Request.Method))
        {
            try
            {
                await antiforgery.ValidateRequestAsync(http);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Token anti-CSRF ausente ou inválido",
                    detail: "Envie o cabeçalho X-XSRF-TOKEN com o valor do cookie __Host-XSRF-TOKEN.",
                    extensions: new Dictionary<string, object?> { ["code"] = "seguranca.antiforgery_invalido" });
            }
        }

        return await proximo(contexto);
    }

    /// <summary>Emite o cookie legível com um token novo, vinculado ao usuário corrente.</summary>
    public static void EmitirToken(HttpContext http, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        http.Response.Cookies.Append(NomeCookieToken, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, // a SPA precisa ler para devolver no cabeçalho
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true,
        });
    }
}
