using Clinica.Application.Agenda;
using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Application.Controles;
using Clinica.Application.Pacientes;
using Clinica.Domain.Controles;
using Clinica.Domain.Prontuario;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Prontuario;

/// <summary>Evolução na história clínica (API-15), com o autor e o horário no fuso da clínica.</summary>
/// <param name="Id">Identificador da evolução.</param>
/// <param name="TurnoId">Turno atendido, quando houver.</param>
/// <param name="DataAtendimento">Instante do atendimento, no fuso da clínica.</param>
/// <param name="MedicoId">Médico autor.</param>
/// <param name="MedicoNome">Nome do médico autor.</param>
/// <param name="Motivo">Motivo da consulta.</param>
/// <param name="Observacoes">Observações clínicas.</param>
/// <param name="Medicamentos">Medicamentos prescritos.</param>
/// <param name="Indicacoes">Indicações ao paciente.</param>
/// <param name="Versao">Versão (<c>xmin</c>) lida, enviada ao corrigir.</param>
public sealed record EvolucaoDto(
    Guid Id, Guid? TurnoId, DateTimeOffset DataAtendimento, Guid MedicoId, string MedicoNome,
    string Motivo, string? Observacoes, string? Medicamentos, string? Indicacoes, uint Versao);

/// <summary>Resposta da API-16 e da correção.</summary>
/// <param name="Id">Evolução criada.</param>
/// <param name="Controle">Próximo controle criado, quando indicado.</param>
/// <param name="SugestaoAgendamento">Até 5 horários livres do médico quando o controle nasce na janela; nulo se não nasce.</param>
public sealed record EvolucaoRegistradaDto(Guid Id, ControleCriadoDto? Controle = null, IReadOnlyList<DateTimeOffset>? SugestaoAgendamento = null);

/// <summary>Persistência de evoluções; as alterações são gravadas pela transação do comando.</summary>
public interface IEvolucoes
{
    /// <summary>Obtém a evolução rastreada.</summary>
    Task<Evolucao?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Marca a evolução para inserção.</summary>
    void Adicionar(Evolucao evolucao);

    /// <summary>Evoluções do paciente em ordem cronológica, com o nome do autor.</summary>
    Task<IReadOnlyList<EvolucaoDto>> ListarAsync(Guid pacienteId, CancellationToken ct);

    /// <summary>Informa a versão lida pelo cliente; a gravação falha com 409 se ela mudou.</summary>
    void InformarVersao(Evolucao evolucao, uint versao);
}

/// <summary>Conteúdo clínico comum ao registro e à correção, validado pelas mesmas regras.</summary>
public interface IConteudoEvolucao
{
    /// <summary>Motivo da consulta.</summary>
    string? Motivo { get; }

    /// <summary>Observações clínicas.</summary>
    string? Observacoes { get; }

    /// <summary>Medicamentos prescritos.</summary>
    string? Medicamentos { get; }

    /// <summary>Indicações ao paciente.</summary>
    string? Indicacoes { get; }
}

/// <summary>Regras de tamanho e obrigatoriedade do conteúdo da evolução.</summary>
/// <typeparam name="T">Comando que carrega o conteúdo.</typeparam>
public sealed class ConteudoEvolucaoValidator<T> : AbstractValidator<T> where T : IConteudoEvolucao
{
    /// <summary>Cria o validador.</summary>
    public ConteudoEvolucaoValidator()
    {
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("Informe o motivo.").MaximumLength(Evolucao.MotivoMaximo);
        RuleFor(x => x.Observacoes).MaximumLength(Evolucao.TextoMaximo);
        RuleFor(x => x.Medicamentos).MaximumLength(Evolucao.TextoMaximo);
        RuleFor(x => x.Indicacoes).MaximumLength(Evolucao.TextoMaximo);
    }
}

/// <summary>API-16: registra uma evolução do médico da sessão e, se indicado, o próximo controle (RF-07).</summary>
/// <param name="PacienteId">Paciente (vem da rota).</param>
/// <param name="TurnoId">Turno <c>Agendado</c> do mesmo paciente e médico, opcional.</param>
/// <param name="Motivo">Motivo da consulta (obrigatório).</param>
/// <param name="Observacoes">Observações clínicas.</param>
/// <param name="Medicamentos">Medicamentos prescritos.</param>
/// <param name="Indicacoes">Indicações ao paciente.</param>
/// <param name="ProximoControle">Próximo controle (prazo ou data aproximada), opcional.</param>
public sealed record RegistrarEvolucaoCommand(
    Guid PacienteId, Guid? TurnoId, string? Motivo, string? Observacoes, string? Medicamentos, string? Indicacoes, ProximoControleDto? ProximoControle = null)
    : ICommand<EvolucaoRegistradaDto>, IConteudoEvolucao;

/// <summary>Valida <c>proximoControle</c>: exatamente uma forma (prazo ou data), quantidade de 1 a 60 e data não passada.</summary>
public sealed class ProximoControleValidator : AbstractValidator<RegistrarEvolucaoCommand>
{
    /// <summary>Cria o validador.</summary>
    public ProximoControleValidator(RelogioClinica relogio) =>
        RuleFor(x => x.ProximoControle).Custom((p, ctx) =>
        {
            if (p is null)
            {
                return;
            }

            var temPrazo = p.Quantidade is not null || p.Unidade is not null;
            if (temPrazo == (p.DataAproximada is not null))
            {
                ctx.AddFailure("Informe o prazo (quantidade e unidade) ou a data aproximada, e não os dois.");
            }
            else if (temPrazo && (p.Quantidade is not (>= PrazoControle.Minimo and <= PrazoControle.Maximo) || p.Prazo is null))
            {
                ctx.AddFailure($"Informe a quantidade de {PrazoControle.Minimo} a {PrazoControle.Maximo} e a unidade (Semanas ou Meses).");
            }
            else if (p.DataAproximada is { } d && d < relogio.Hoje)
            {
                ctx.AddFailure("A data aproximada não pode estar no passado.");
            }
        });
}

/// <summary>Grava a evolução e, havendo turno, marca-o como atendido na mesma transação.</summary>
public sealed class RegistrarEvolucaoHandler(
    IPacientes pacientes, IMedicos medicos, ITurnos turnos, IEvolucoes evolucoes, CriadorDeControle criador, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<RegistrarEvolucaoCommand, EvolucaoRegistradaDto>
{
    /// <inheritdoc />
    public async Task<EvolucaoRegistradaDto> Handle(RegistrarEvolucaoCommand r, CancellationToken ct)
    {
        var medico = await medicos.ObterPorUsuarioAsync(atual.Id ?? Guid.Empty, ct)
            ?? throw new DomainException("medico.nao_cadastrado", "O usuário não possui cadastro de médico.");
        _ = await pacientes.ObterAsync(r.PacienteId, ct) ?? throw new NaoEncontradoException("Paciente não encontrado.");
        var turno = r.TurnoId is { } id
            ? await turnos.ObterAsync(id, ct) ?? throw new DomainException("evolucao.turno_invalido", "O turno informado não existe.")
            : null;

        var evolucao = new Evolucao(r.PacienteId, medico.Id, turno, r.Motivo!, r.Observacoes, r.Medicamentos, r.Indicacoes, relogio.AgoraUtc);
        evolucoes.Adicionar(evolucao);
        if (r.ProximoControle is null)
        {
            return new EvolucaoRegistradaDto(evolucao.Id);
        }

        var (controle, sugestao) = await criador.CriarAsync(r.PacienteId, medico.Id, evolucao.Id, r.ProximoControle, ct);
        return new EvolucaoRegistradaDto(evolucao.Id, controle, sugestao);
    }
}

/// <summary>API-15: história clínica do paciente; toda leitura é auditada com o <c>paciente_id</c> (DT-19).</summary>
/// <param name="PacienteId">Paciente consultado.</param>
[AuditarLeitura("Evolucao")]
public sealed record ListarEvolucoesQuery(Guid PacienteId) : IQuery<IReadOnlyList<EvolucaoDto>>, IReferenciaPaciente
{
    /// <inheritdoc />
    Guid? IReferenciaPaciente.PacienteId => PacienteId;
}

/// <summary>Lista as evoluções do paciente de qualquer autor, da mais antiga à mais recente.</summary>
public sealed class ListarEvolucoesHandler(IPacientes pacientes, IEvolucoes evolucoes) : IRequestHandler<ListarEvolucoesQuery, IReadOnlyList<EvolucaoDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<EvolucaoDto>> Handle(ListarEvolucoesQuery r, CancellationToken ct)
    {
        _ = await pacientes.ObterAsync(r.PacienteId, ct) ?? throw new NaoEncontradoException("Paciente não encontrado.");
        return [.. (await evolucoes.ListarAsync(r.PacienteId, ct)).Select(e => e with { DataAtendimento = RelogioClinica.ParaLocal(e.DataAtendimento) })];
    }
}

/// <summary>API-17: corrige uma evolução, somente a do próprio autor (não existe exclusão, DT-15).</summary>
/// <param name="Id">Evolução (vem da rota).</param>
/// <param name="Motivo">Motivo da consulta (obrigatório).</param>
/// <param name="Observacoes">Observações clínicas.</param>
/// <param name="Medicamentos">Medicamentos prescritos.</param>
/// <param name="Indicacoes">Indicações ao paciente.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record CorrigirEvolucaoCommand(
    Guid Id, string? Motivo, string? Observacoes, string? Medicamentos, string? Indicacoes, uint Versao)
    : ICommand<EvolucaoRegistradaDto>, IConteudoEvolucao;

/// <summary>
/// Aplica a correção, negada (403 <c>evolucao.somente_autor</c>) a quem não é o médico autor; o interceptor de auditoria
/// grava as colunas alteradas (antes/depois).
/// </summary>
public sealed class CorrigirEvolucaoHandler(IEvolucoes evolucoes, IMedicos medicos, IUsuarioAtual atual)
    : IRequestHandler<CorrigirEvolucaoCommand, EvolucaoRegistradaDto>
{
    /// <inheritdoc />
    public async Task<EvolucaoRegistradaDto> Handle(CorrigirEvolucaoCommand r, CancellationToken ct)
    {
        var medico = await medicos.ObterPorUsuarioAsync(atual.Id ?? Guid.Empty, ct)
            ?? throw new DomainException("medico.nao_cadastrado", "O usuário não possui cadastro de médico.");
        var evolucao = await evolucoes.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Evolução não encontrada.");
        if (evolucao.MedicoId != medico.Id)
        {
            throw new ProibidoException("evolucao.somente_autor", "Somente o médico autor pode corrigir esta evolução.");
        }

        evolucoes.InformarVersao(evolucao, r.Versao);
        evolucao.Corrigir(r.Motivo!, r.Observacoes, r.Medicamentos, r.Indicacoes);
        return new EvolucaoRegistradaDto(evolucao.Id);
    }
}
