using Clinica.Application.Agenda;
using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Application.Pacientes;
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

/// <summary>
/// Resposta da API-16. <c>Controle</c> e <c>SugestaoAgendamento</c> já fazem parte do contrato, mas só são
/// preenchidos pela change <c>controles-futuros</c> (por ora sempre nulos).
/// </summary>
/// <param name="Id">Evolução criada.</param>
/// <param name="Controle">Próximo controle (reservado).</param>
/// <param name="SugestaoAgendamento">Sugestão de horário (reservada).</param>
public sealed record EvolucaoRegistradaDto(Guid Id, object? Controle = null, object? SugestaoAgendamento = null);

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

/// <summary>API-16: registra uma evolução do médico da sessão; o <c>proximoControle</c> do contrato é tratado em <c>controles-futuros</c>.</summary>
/// <param name="PacienteId">Paciente (vem da rota).</param>
/// <param name="TurnoId">Turno <c>Agendado</c> do mesmo paciente e médico, opcional.</param>
/// <param name="Motivo">Motivo da consulta (obrigatório).</param>
/// <param name="Observacoes">Observações clínicas.</param>
/// <param name="Medicamentos">Medicamentos prescritos.</param>
/// <param name="Indicacoes">Indicações ao paciente.</param>
public sealed record RegistrarEvolucaoCommand(
    Guid PacienteId, Guid? TurnoId, string? Motivo, string? Observacoes, string? Medicamentos, string? Indicacoes)
    : ICommand<EvolucaoRegistradaDto>, IConteudoEvolucao;

/// <summary>Grava a evolução e, havendo turno, marca-o como atendido na mesma transação.</summary>
public sealed class RegistrarEvolucaoHandler(
    IPacientes pacientes, IMedicos medicos, ITurnos turnos, IEvolucoes evolucoes, IUsuarioAtual atual, RelogioClinica relogio)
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
        return new EvolucaoRegistradaDto(evolucao.Id);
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
