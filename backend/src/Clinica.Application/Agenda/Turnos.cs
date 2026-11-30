using Clinica.Application.Cadastros;
using Clinica.Application.Cobrancas;
using Clinica.Application.Common;
using Clinica.Application.Pacientes;
using Clinica.Domain.Agenda;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Agenda;

/// <summary>Turno listado na agenda (API-29), com nomes de paciente, médico e tipo; horários no fuso da clínica.</summary>
/// <param name="Id">Identificador do turno.</param>
/// <param name="PacienteId">Paciente.</param>
/// <param name="PacienteNome">Nome completo do paciente.</param>
/// <param name="MedicoId">Médico.</param>
/// <param name="MedicoNome">Nome do médico.</param>
/// <param name="TipoAtendimentoId">Tipo de atendimento.</param>
/// <param name="TipoAtendimentoNome">Nome do tipo de atendimento.</param>
/// <param name="Inicio">Início, com o deslocamento do fuso da clínica.</param>
/// <param name="Fim">Fim, com o deslocamento do fuso da clínica.</param>
/// <param name="Status">Agendado, Cancelado ou Atendido.</param>
/// <param name="Origem">Recepcao ou Portal.</param>
/// <param name="MotivoCancelamento">Motivo, quando cancelado.</param>
/// <param name="Versao">Versão (<c>xmin</c>) lida, enviada ao reprogramar.</param>
public sealed record TurnoDto(
    Guid Id, Guid PacienteId, string PacienteNome, Guid MedicoId, string MedicoNome, Guid TipoAtendimentoId, string TipoAtendimentoNome,
    DateTimeOffset Inicio, DateTimeOffset Fim, string Status, string Origem, string? MotivoCancelamento, uint Versao);

/// <summary>Resposta de marcação, reprogramação e cancelamento; recarregue a lista para obter a versão atual.</summary>
/// <param name="Id">Identificador do turno.</param>
/// <param name="Inicio">Início, no fuso da clínica.</param>
/// <param name="Fim">Fim, no fuso da clínica.</param>
/// <param name="Status">Situação após a operação.</param>
public sealed record TurnoResumoDto(Guid Id, DateTimeOffset Inicio, DateTimeOffset Fim, string Status)
{
    internal static TurnoResumoDto De(Turno t) =>
        new(t.Id, RelogioClinica.ParaLocal(t.Inicio), RelogioClinica.ParaLocal(t.Fim), t.Status.ToString());
}

/// <summary>Turno na visão do paciente (API-33): sem dados de outros pacientes nem versão.</summary>
/// <param name="Id">Identificador do turno.</param>
/// <param name="MedicoId">Médico.</param>
/// <param name="MedicoNome">Nome do médico.</param>
/// <param name="TipoAtendimentoNome">Nome do tipo de atendimento.</param>
/// <param name="Inicio">Início, no fuso da clínica.</param>
/// <param name="Fim">Fim, no fuso da clínica.</param>
/// <param name="Status">Agendado, Cancelado ou Atendido.</param>
/// <param name="Origem">Recepcao ou Portal.</param>
/// <param name="PodeAlterar">Verdadeiro quando o paciente ainda pode cancelar ou reprogramar (antecedência mínima, RN-08).</param>
public sealed record TurnoPortalDto(
    Guid Id, Guid MedicoId, string MedicoNome, string TipoAtendimentoNome, DateTimeOffset Inicio, DateTimeOffset Fim, string Status, string Origem,
    bool PodeAlterar);

/// <summary>Persistência de turnos; as alterações são gravadas pela transação do comando.</summary>
public interface ITurnos
{
    /// <summary>Obtém o turno rastreado.</summary>
    Task<Turno?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Bloqueia a linha do turno até o fim da transação (<c>FOR UPDATE</c>); chame antes de <see cref="ObterAsync"/>.</summary>
    Task BloquearAsync(Guid id, CancellationToken ct);

    /// <summary>Marca o turno para inserção.</summary>
    void Adicionar(Turno turno);

    /// <summary>Indica se o médico tem turno não cancelado no início informado (além de <paramref name="excetoId"/>).</summary>
    Task<bool> HorarioOcupadoAsync(Guid medicoId, DateTimeOffset inicio, Guid? excetoId, CancellationToken ct);

    /// <summary>Inícios (UTC) dos turnos não cancelados do médico em <c>[de, ate)</c>.</summary>
    Task<IReadOnlyList<DateTimeOffset>> InicioDosOcupadosAsync(Guid medicoId, DateTimeOffset de, DateTimeOffset ate, CancellationToken ct);

    /// <summary>Turnos com início em <c>[de, ate)</c> (UTC), opcionalmente de um médico, ordenados por início.</summary>
    Task<IReadOnlyList<TurnoDto>> ListarAsync(DateTimeOffset de, DateTimeOffset ate, Guid? medicoId, CancellationToken ct);

    /// <summary>Turnos do paciente (início em UTC, <c>PodeAlterar</c> falso), ordenados por início.</summary>
    Task<IReadOnlyList<TurnoPortalDto>> ListarPorPacienteAsync(Guid pacienteId, CancellationToken ct);

    /// <summary>Informa a versão lida pelo cliente; a gravação falha com 409 se ela mudou.</summary>
    void InformarVersao(Turno turno, uint versao);
}

/// <summary>API-28: horários livres de um médico em uma data, dentro da janela de agenda.</summary>
/// <param name="MedicoId">Médico consultado.</param>
/// <param name="Data">Data local.</param>
public sealed record ObterHorariosLivresQuery(Guid MedicoId, DateOnly Data) : IQuery<IReadOnlyList<DateTimeOffset>>;

/// <summary>Gera os slots e desconta os turnos não cancelados.</summary>
public sealed class ObterHorariosLivresHandler(IMedicos medicos, ITurnos turnos, IParametros parametros, RelogioClinica relogio)
    : IRequestHandler<ObterHorariosLivresQuery, IReadOnlyList<DateTimeOffset>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<DateTimeOffset>> Handle(ObterHorariosLivresQuery r, CancellationToken ct)
    {
        var medico = await medicos.ObterAsync(r.MedicoId, comAgenda: true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        if (!medico.Ativo || r.Data < relogio.Hoje)
        {
            return [];
        }

        CalculadoraHorarios.ValidarJanela(r.Data, relogio.Hoje, (await parametros.ObterAsync(ct)).JanelaAgendaMeses);
        var inicioDia = r.Data.ToDateTime(TimeOnly.MinValue);
        var ocupados = await turnos.InicioDosOcupadosAsync(
            r.MedicoId, RelogioClinica.ParaUtc(inicioDia), RelogioClinica.ParaUtc(inicioDia.AddDays(1)), ct);
        var horasOcupadas = ocupados.Select(o => TimeOnly.FromDateTime(RelogioClinica.ParaLocal(o).DateTime)).ToHashSet();
        return [.. CalculadoraHorarios.HorariosLivres(medico.Agenda, r.Data, horasOcupadas, relogio.Agora.DateTime)
            .Select(h => RelogioClinica.ParaLocal(RelogioClinica.ParaUtc(r.Data.ToDateTime(h))))];
    }
}

/// <summary>Regras do novo horário compartilhadas por Recepção e portal (RF-17, RF-19): slot, janela, passado e ocupação.</summary>
public sealed class ValidadorHorarioTurno(ITurnos turnos, IParametros parametros, RelogioClinica relogio)
{
    /// <summary>Valida o início contra a agenda do médico e a ocupação; devolve a duração da faixa em minutos.</summary>
    /// <param name="medico">Médico com a agenda carregada.</param>
    /// <param name="inicio">Início pedido, com deslocamento.</param>
    /// <param name="excetoId">Turno que está sendo reprogramado (não conflita consigo mesmo); nulo na marcação.</param>
    /// <param name="ct">Cancelamento.</param>
    /// <exception cref="ConflitoException"><c>turno.horario_ocupado</c> quando outro turno ativo ocupa o horário.</exception>
    public async Task<int> ValidarAsync(Medico medico, DateTimeOffset inicio, Guid? excetoId, CancellationToken ct)
    {
        var duracao = CalculadoraHorarios.ValidarMarcacao(
            medico.Agenda, RelogioClinica.ParaLocal(inicio).DateTime, relogio.Agora.DateTime, (await parametros.ObterAsync(ct)).JanelaAgendaMeses);
        if (await turnos.HorarioOcupadoAsync(medico.Id, inicio.ToUniversalTime(), excetoId, ct))
        {
            throw new ConflitoException("turno.horario_ocupado", "O horário já está ocupado para este médico.");
        }

        return duracao;
    }
}

/// <summary>API-30: marca um turno (Administrador e Recepção).</summary>
/// <param name="PacienteId">Paciente.</param>
/// <param name="MedicoId">Médico.</param>
/// <param name="TipoAtendimentoId">Tipo de atendimento.</param>
/// <param name="Inicio">Início, com deslocamento (use o valor devolvido pela API-28).</param>
/// <param name="ControleId">Controle futuro a vincular (opcional); sem ele, vale o controle elegível mais antigo do paciente e médico.</param>
public sealed record MarcarTurnoCommand(Guid PacienteId, Guid MedicoId, Guid TipoAtendimentoId, DateTimeOffset Inicio, Guid? ControleId = null)
    : ICommand<TurnoResumoDto>;

/// <summary>Valida o formato da marcação.</summary>
public sealed class MarcarTurnoValidator : AbstractValidator<MarcarTurnoCommand>
{
    /// <summary>Cria o validador.</summary>
    public MarcarTurnoValidator()
    {
        RuleFor(x => x.PacienteId).NotEmpty();
        RuleFor(x => x.MedicoId).NotEmpty();
        RuleFor(x => x.TipoAtendimentoId).NotEmpty();
        RuleFor(x => x.Inicio).NotEqual(default(DateTimeOffset));
    }
}

/// <summary>Valida janela, grade e disponibilidade; a unicidade final é garantida pelo índice parcial (DT-14).</summary>
public sealed class MarcarTurnoHandler(
    IPacientes pacientes, IMedicos medicos, ITiposAtendimento tipos, ITurnos turnos, ValidadorHorarioTurno validador, RelogioClinica relogio)
    : IRequestHandler<MarcarTurnoCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(MarcarTurnoCommand r, CancellationToken ct)
    {
        _ = await pacientes.ObterAsync(r.PacienteId, ct) ?? throw new NaoEncontradoException("Paciente não encontrado.");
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
        var turno = new Turno(r.PacienteId, r.MedicoId, r.TipoAtendimentoId, r.Inicio, duracao, OrigemTurno.Recepcao, relogio.AgoraUtc, r.ControleId);
        turnos.Adicionar(turno);
        return TurnoResumoDto.De(turno);
    }
}

/// <summary>API-31: reprograma o mesmo turno para outro horário livre do médico.</summary>
/// <param name="Id">Turno reprogramado (vem da rota).</param>
/// <param name="Inicio">Novo início, com deslocamento.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record ReprogramarTurnoCommand(Guid Id, DateTimeOffset Inicio, uint Versao) : ICommand<TurnoResumoDto>;

/// <summary>Valida o formato da reprogramação.</summary>
public sealed class ReprogramarTurnoValidator : AbstractValidator<ReprogramarTurnoCommand>
{
    /// <summary>Cria o validador.</summary>
    public ReprogramarTurnoValidator() => RuleFor(x => x.Inicio).NotEqual(default(DateTimeOffset));
}

/// <summary>Aplica as mesmas regras da marcação; em conflito o turno original permanece (a transação desfaz tudo).</summary>
public sealed class ReprogramarTurnoHandler(IMedicos medicos, ITurnos turnos, ValidadorHorarioTurno validador)
    : IRequestHandler<ReprogramarTurnoCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(ReprogramarTurnoCommand r, CancellationToken ct)
    {
        var turno = await turnos.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Turno não encontrado.");
        var medico = await medicos.ObterAsync(turno.MedicoId, comAgenda: true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        if (!medico.Ativo)
        {
            throw new DomainException("turno.medico_inativo", "O médico está inativo.");
        }

        var duracao = await validador.ValidarAsync(medico, r.Inicio, turno.Id, ct);

        turnos.InformarVersao(turno, r.Versao);
        turno.Reprogramar(r.Inicio, duracao);
        return TurnoResumoDto.De(turno);
    }
}

/// <summary>API-32: cancela um turno agendado, sem exigir antecedência (a antecedência vale só para o portal, RN-08).</summary>
/// <param name="Id">Turno cancelado (vem da rota).</param>
/// <param name="Motivo">Motivo opcional (até 250 caracteres).</param>
public sealed record CancelarTurnoCommand(Guid Id, string? Motivo) : ICommand<TurnoResumoDto>;

/// <summary>Valida o motivo.</summary>
public sealed class CancelarTurnoValidator : AbstractValidator<CancelarTurnoCommand>
{
    /// <summary>Cria o validador.</summary>
    public CancelarTurnoValidator() => RuleFor(x => x.Motivo).MaximumLength(Turno.MotivoMaximo);
}

/// <summary>Cancela e libera o horário (o índice único é parcial); turno pago é recusado (RF-29).</summary>
public sealed class CancelarTurnoHandler(ITurnos turnos, ICobrancas cobrancas, RelogioClinica relogio) : IRequestHandler<CancelarTurnoCommand, TurnoResumoDto>
{
    /// <inheritdoc />
    public async Task<TurnoResumoDto> Handle(CancelarTurnoCommand r, CancellationToken ct)
    {
        await turnos.BloquearAsync(r.Id, ct);
        var turno = await turnos.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Turno não encontrado.");
        if (turno.Status == StatusTurno.Agendado)
        {
            await TurnoPago.ExigirSemCobrancaAsync(cobrancas, turno.Id, ct);
        }

        turno.Cancelar(r.Motivo, relogio.AgoraUtc);
        return TurnoResumoDto.De(turno);
    }
}

/// <summary>API-29: turnos de uma data ou intervalo, opcionalmente de um médico.</summary>
/// <param name="De">Primeira data local.</param>
/// <param name="Ate">Última data local (inclusive).</param>
/// <param name="MedicoId">Filtro opcional por médico.</param>
public sealed record ListarTurnosQuery(DateOnly De, DateOnly Ate, Guid? MedicoId) : IQuery<IReadOnlyList<TurnoDto>>;

/// <summary>Valida o intervalo (no máximo 31 dias).</summary>
public sealed class ListarTurnosValidator : AbstractValidator<ListarTurnosQuery>
{
    /// <summary>Cria o validador.</summary>
    public ListarTurnosValidator()
    {
        RuleFor(x => x.De).NotEqual(DateOnly.MinValue).WithMessage("Informe a data ou o intervalo (de/ate).");
        RuleFor(x => x.Ate).GreaterThanOrEqualTo(x => x.De).LessThanOrEqualTo(x => x.De.AddDays(31))
            .WithMessage("Informe um intervalo de no máximo 31 dias.");
    }
}

/// <summary>Lista os turnos e converte os horários para o fuso da clínica.</summary>
public sealed class ListarTurnosHandler(ITurnos turnos) : IRequestHandler<ListarTurnosQuery, IReadOnlyList<TurnoDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TurnoDto>> Handle(ListarTurnosQuery r, CancellationToken ct)
    {
        var de = RelogioClinica.ParaUtc(r.De.ToDateTime(TimeOnly.MinValue));
        var ate = RelogioClinica.ParaUtc(r.Ate.AddDays(1).ToDateTime(TimeOnly.MinValue));
        return [.. (await turnos.ListarAsync(de, ate, r.MedicoId, ct))
            .Select(t => t with { Inicio = RelogioClinica.ParaLocal(t.Inicio), Fim = RelogioClinica.ParaLocal(t.Fim) })];
    }
}
