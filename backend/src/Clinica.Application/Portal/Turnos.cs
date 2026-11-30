using Clinica.Application.Agenda;
using Clinica.Application.Cadastros;
using Clinica.Application.Cobrancas;
using Clinica.Application.Common;
using Clinica.Application.Pacientes;
using Clinica.Domain.Agenda;
using Clinica.Domain.Pacientes;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Portal;

/// <summary>Tipo de atendimento oferecido ao paciente (API-49): só identificador e nome, sem tarifa.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nome">Nome.</param>
public sealed record TipoAtendimentoPortalDto(Guid Id, string Nome);

/// <summary>Resolução do paciente a partir da conta autenticada (nunca do corpo da requisição).</summary>
internal static class PacienteDaSessao
{
    /// <exception cref="ProibidoException"><c>portal.cadastro_pendente</c> quando a conta ainda não tem cadastro de paciente.</exception>
    internal static async Task<Paciente> ObterAsync(IPacientes pacientes, IUsuarioAtual atual, CancellationToken ct) =>
        (atual.Id is { } usuarioId ? await pacientes.ObterPorUsuarioAsync(usuarioId, ct) : null)
        ?? throw new ProibidoException("portal.cadastro_pendente", "Conclua seu cadastro para usar os turnos do portal.");

    /// <summary>Turno do paciente; o de outro paciente responde igual ao inexistente, para não revelar sua existência (RN-13).</summary>
    internal static async Task<Turno> ObterTurnoAsync(ITurnos turnos, Guid turnoId, Guid pacienteId, CancellationToken ct)
    {
        var turno = await turnos.ObterAsync(turnoId, ct);
        return turno is not null && turno.PacienteId == pacienteId ? turno : throw new NaoEncontradoException("Turno não encontrado.");
    }
}

/// <summary>API-33: turnos do paciente autenticado.</summary>
public sealed record ListarMeusTurnosQuery : IQuery<IReadOnlyList<TurnoPortalDto>>;

/// <summary>Lista os turnos do paciente da sessão e calcula <c>PodeAlterar</c> com a mesma regra do servidor.</summary>
public sealed class ListarMeusTurnosHandler(IPacientes pacientes, ITurnos turnos, IParametros parametros, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<ListarMeusTurnosQuery, IReadOnlyList<TurnoPortalDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TurnoPortalDto>> Handle(ListarMeusTurnosQuery r, CancellationToken ct)
    {
        var paciente = await PacienteDaSessao.ObterAsync(pacientes, atual, ct);
        var limite = TimeSpan.FromHours((await parametros.ObterAsync(ct)).AntecedenciaCancelamentoHoras);
        var agora = relogio.AgoraUtc;
        return [.. (await turnos.ListarPorPacienteAsync(paciente.Id, ct)).Select(t => t with
        {
            PodeAlterar = t.Status == nameof(StatusTurno.Agendado) && t.Inicio - agora >= limite,
            Inicio = RelogioClinica.ParaLocal(t.Inicio),
            Fim = RelogioClinica.ParaLocal(t.Fim),
        })];
    }
}

/// <summary>API-49: tipos de atendimento ativos, sem tarifa.</summary>
public sealed record ListarTiposPortalQuery : IQuery<IReadOnlyList<TipoAtendimentoPortalDto>>;

/// <summary>Lista os tipos ativos por nome, sem expor tarifa.</summary>
public sealed class ListarTiposPortalHandler(ITiposAtendimento tipos) : IRequestHandler<ListarTiposPortalQuery, IReadOnlyList<TipoAtendimentoPortalDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TipoAtendimentoPortalDto>> Handle(ListarTiposPortalQuery r, CancellationToken ct) =>
        [.. (await tipos.ListarAsync(incluirInativos: false, ct)).Select(t => new TipoAtendimentoPortalDto(t.Id, t.Nome))];
}

/// <summary>API-34: o paciente marca o próprio turno; o paciente do turno vem da sessão.</summary>
/// <param name="MedicoId">Médico.</param>
/// <param name="TipoAtendimentoId">Tipo de atendimento.</param>
/// <param name="Inicio">Início, com deslocamento (use o valor devolvido pela API-28).</param>
public sealed record MarcarTurnoPortalCommand(Guid MedicoId, Guid TipoAtendimentoId, DateTimeOffset Inicio) : ICommand<TurnoResumoDto>;

/// <summary>Valida o formato da marcação.</summary>
public sealed class MarcarTurnoPortalValidator : AbstractValidator<MarcarTurnoPortalCommand>
{
    /// <summary>Cria o validador.</summary>
    public MarcarTurnoPortalValidator()
    {
        RuleFor(x => x.MedicoId).NotEmpty();
        RuleFor(x => x.TipoAtendimentoId).NotEmpty();
        RuleFor(x => x.Inicio).NotEqual(default(DateTimeOffset));
    }
}

/// <summary>Aplica as regras de marcação da Recepção (via <see cref="ValidadorHorarioTurno"/>) com origem <see cref="OrigemTurno.Portal"/>.</summary>
public sealed class MarcarTurnoPortalHandler(
    IPacientes pacientes, IMedicos medicos, ITiposAtendimento tipos, ITurnos turnos, ValidadorHorarioTurno validador, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<MarcarTurnoPortalCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(MarcarTurnoPortalCommand r, CancellationToken ct)
    {
        var paciente = await PacienteDaSessao.ObterAsync(pacientes, atual, ct);
        var medico = await medicos.ObterAsync(r.MedicoId, comAgenda: true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        var tipo = await tipos.ObterAsync(r.TipoAtendimentoId, ct) ?? throw new NaoEncontradoException("Tipo de atendimento não encontrado.");
        if (!medico.Ativo)
        {
            throw new DomainException("turno.medico_inativo", "O médico está inativo.");
        }

        if (!tipo.Ativo)
        {
            throw new DomainException("turno.tipo_inativo", "O tipo de atendimento está inativo.");
        }

        var duracao = await validador.ValidarAsync(medico, r.Inicio, null, ct);
        var turno = new Turno(paciente.Id, r.MedicoId, r.TipoAtendimentoId, r.Inicio, duracao, OrigemTurno.Portal, relogio.AgoraUtc);
        turnos.Adicionar(turno);
        return TurnoResumoDto.De(turno);
    }
}

/// <summary>API-36: o paciente cancela o próprio turno respeitando a antecedência mínima (RN-08).</summary>
/// <param name="Id">Turno cancelado (vem da rota).</param>
public sealed record CancelarTurnoPortalCommand(Guid Id) : ICommand<TurnoResumoDto>;

/// <summary>Cancela o turno do paciente; turno alheio responde 404 e turno pago é recusado (ordem: 404 → situação → antecedência → cobrança).</summary>
public sealed class CancelarTurnoPortalHandler(
    IPacientes pacientes, ITurnos turnos, ICobrancas cobrancas, IParametros parametros, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<CancelarTurnoPortalCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(CancelarTurnoPortalCommand r, CancellationToken ct)
    {
        var paciente = await PacienteDaSessao.ObterAsync(pacientes, atual, ct);
        await turnos.BloquearAsync(r.Id, ct);
        var turno = await PacienteDaSessao.ObterTurnoAsync(turnos, r.Id, paciente.Id, ct);
        turno.ExigirAntecedencia(relogio.AgoraUtc, (await parametros.ObterAsync(ct)).AntecedenciaCancelamentoHoras);
        await TurnoPago.ExigirSemCobrancaAsync(cobrancas, turno.Id, ct);
        turno.Cancelar(null, relogio.AgoraUtc);
        return TurnoResumoDto.De(turno);
    }
}

/// <summary>API-35: o paciente reprograma o próprio turno para outro horário livre do mesmo médico.</summary>
/// <param name="Id">Turno reprogramado (vem da rota).</param>
/// <param name="Inicio">Novo início, com deslocamento.</param>
public sealed record ReprogramarTurnoPortalCommand(Guid Id, DateTimeOffset Inicio) : ICommand<TurnoResumoDto>;

/// <summary>Valida o formato da reprogramação.</summary>
public sealed class ReprogramarTurnoPortalValidator : AbstractValidator<ReprogramarTurnoPortalCommand>
{
    /// <summary>Cria o validador.</summary>
    public ReprogramarTurnoPortalValidator() => RuleFor(x => x.Inicio).NotEqual(default(DateTimeOffset));
}

/// <summary>
/// Exige antecedência sobre o horário atual e aplica ao novo horário as regras de marcação. O turno é lido dentro da transação,
/// então a versão (<c>xmin</c>) é a lida aqui e o cliente não a envia (D7).
/// </summary>
public sealed class ReprogramarTurnoPortalHandler(
    IPacientes pacientes, IMedicos medicos, ITurnos turnos, IParametros parametros, ValidadorHorarioTurno validador, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<ReprogramarTurnoPortalCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(ReprogramarTurnoPortalCommand r, CancellationToken ct)
    {
        var paciente = await PacienteDaSessao.ObterAsync(pacientes, atual, ct);
        var turno = await PacienteDaSessao.ObterTurnoAsync(turnos, r.Id, paciente.Id, ct);
        turno.ExigirAntecedencia(relogio.AgoraUtc, (await parametros.ObterAsync(ct)).AntecedenciaCancelamentoHoras);
        var medico = await medicos.ObterAsync(turno.MedicoId, comAgenda: true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        if (!medico.Ativo)
        {
            throw new DomainException("turno.medico_inativo", "O médico está inativo.");
        }

        var duracao = await validador.ValidarAsync(medico, r.Inicio, turno.Id, ct);
        turno.Reprogramar(r.Inicio, duracao);
        return TurnoResumoDto.De(turno);
    }
}
