using Clinica.Application.Cadastros;
using Clinica.Application.Usuarios;
using MediatR;

namespace Clinica.Api.Endpoints;

/// <summary>Corpo de API-08.</summary>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Email">E-mail único.</param>
/// <param name="Perfil">Administrador, Medico ou Recepcao.</param>
/// <param name="Senha">Senha inicial.</param>
public sealed record CriarUsuarioRequisicao(string Nome, string Email, string Perfil, string Senha);

/// <summary>Corpo de API-09.</summary>
/// <param name="Nome">Nome de exibição.</param>
/// <param name="Email">E-mail único.</param>
/// <param name="Perfil">Administrador, Medico ou Recepcao.</param>
public sealed record EditarUsuarioRequisicao(string Nome, string Email, string Perfil);

/// <summary>Corpo de API-24.</summary>
/// <param name="UsuarioId">Usuário de perfil Médico.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Especialidade">Especialidade.</param>
/// <param name="RegistroProfissional">CRM/UF.</param>
public sealed record CriarMedicoRequisicao(Guid UsuarioId, string Nome, string Especialidade, string RegistroProfissional);

/// <summary>Corpo de API-25.</summary>
/// <param name="Nome">Nome.</param>
/// <param name="Especialidade">Especialidade.</param>
/// <param name="RegistroProfissional">CRM/UF.</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record EditarMedicoRequisicao(string Nome, string Especialidade, string RegistroProfissional, bool Ativo, uint Versao);

/// <summary>Corpo de API-27.</summary>
/// <param name="Faixas">Agenda semanal completa.</param>
public sealed record SubstituirAgendaRequisicao(IReadOnlyList<FaixaAgendaDto>? Faixas);

/// <summary>Corpo de API-37 POST.</summary>
/// <param name="Nome">Nome único.</param>
/// <param name="TarifaVigente">Tarifa (≥ 0).</param>
public sealed record CriarTipoRequisicao(string Nome, decimal TarifaVigente);

/// <summary>Corpo de API-37 PUT.</summary>
/// <param name="Nome">Nome único.</param>
/// <param name="TarifaVigente">Tarifa (≥ 0).</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record EditarTipoRequisicao(string Nome, decimal TarifaVigente, bool Ativo, uint Versao);

/// <summary>API-07 a API-10, API-23 a API-27, API-37 e API-45 (incremento 1a).</summary>
public static class CadastrosEndpoints
{
    /// <summary>Mapeia usuários, médicos, tipos de atendimento e parâmetros no grupo da API.</summary>
    public static RouteGroupBuilder MapCadastros(this RouteGroupBuilder api)
    {
        var usuarios = api.MapGroup("/usuarios").WithTags("Usuários").RequireAuthorization(ConfiguracaoApi.Policies.Administrador);
        usuarios.MapGet("", (ISender m, string? perfil, bool? ativo, int? page, int? pageSize, CancellationToken ct) =>
            m.Send(new ListarUsuariosQuery(perfil, ativo, page ?? 1, pageSize ?? 20), ct));
        usuarios.MapPost("", async (CriarUsuarioRequisicao c, ISender m, CancellationToken ct) =>
        {
            var criado = await m.Send(new CriarUsuarioCommand(c.Nome, c.Email, c.Perfil, c.Senha), ct);
            return Results.Created($"/api/v1/usuarios/{criado.Id}", criado);
        });
        usuarios.MapPut("/{id:guid}", (Guid id, EditarUsuarioRequisicao c, ISender m, CancellationToken ct) =>
            m.Send(new EditarUsuarioCommand(id, c.Nome, c.Email, c.Perfil), ct));
        usuarios.MapPost("/{id:guid}/desativar", async (Guid id, ISender m, CancellationToken ct) =>
        {
            await m.Send(new DesativarUsuarioCommand(id), ct);
            return Results.NoContent();
        });

        var medicos = api.MapGroup("/medicos").WithTags("Médicos");
        medicos.MapGet("", (ISender m, bool? incluirInativos, CancellationToken ct) =>
            m.Send(new ListarMedicosQuery(incluirInativos ?? false), ct)).RequireAuthorization();
        medicos.MapPost("", async (CriarMedicoRequisicao c, ISender m, CancellationToken ct) =>
        {
            var criado = await m.Send(new CriarMedicoCommand(c.UsuarioId, c.Nome, c.Especialidade, c.RegistroProfissional), ct);
            return Results.Created($"/api/v1/medicos/{criado.Id}", criado);
        }).RequireAuthorization(ConfiguracaoApi.Policies.Administrador);
        medicos.MapPut("/{id:guid}", (Guid id, EditarMedicoRequisicao c, ISender m, CancellationToken ct) =>
            m.Send(new EditarMedicoCommand(id, c.Nome, c.Especialidade, c.RegistroProfissional, c.Ativo, c.Versao), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Administrador);
        medicos.MapGet("/{id:guid}/agenda", (Guid id, ISender m, CancellationToken ct) => m.Send(new ObterAgendaQuery(id), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.AdministradorOuRecepcao);
        medicos.MapPut("/{id:guid}/agenda", (Guid id, SubstituirAgendaRequisicao c, ISender m, CancellationToken ct) =>
            m.Send(new SubstituirAgendaCommand(id, c.Faixas ?? []), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Administrador);

        var tipos = api.MapGroup("/tipos-atendimento").WithTags("Tipos de atendimento");
        tipos.MapGet("", (ISender m, bool? incluirInativos, CancellationToken ct) =>
            m.Send(new ListarTiposAtendimentoQuery(incluirInativos ?? false), ct)).RequireAuthorization(ConfiguracaoApi.Policies.Interno);
        tipos.MapPost("", async (CriarTipoRequisicao c, ISender m, CancellationToken ct) =>
        {
            var criado = await m.Send(new CriarTipoAtendimentoCommand(c.Nome, c.TarifaVigente), ct);
            return Results.Created($"/api/v1/tipos-atendimento/{criado.Id}", criado);
        }).RequireAuthorization(ConfiguracaoApi.Policies.Administrador);
        tipos.MapPut("/{id:guid}", (Guid id, EditarTipoRequisicao c, ISender m, CancellationToken ct) =>
            m.Send(new EditarTipoAtendimentoCommand(id, c.Nome, c.TarifaVigente, c.Ativo, c.Versao), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Administrador);

        var parametros = api.MapGroup("/parametros").WithTags("Parâmetros");
        parametros.MapGet("", (ISender m, CancellationToken ct) => m.Send(new ObterParametrosQuery(), ct))
            .RequireAuthorization(ConfiguracaoApi.Policies.Interno);
        parametros.MapPut("", (ParametrosClinica valores, ISender m, CancellationToken ct) =>
            m.Send(new AlterarParametrosCommand(valores), ct)).RequireAuthorization(ConfiguracaoApi.Policies.Administrador);

        return api;
    }
}
