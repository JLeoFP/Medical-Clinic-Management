using Clinica.Application.Common;
using Clinica.Application.Usuarios;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Cadastros;

/// <summary>Médico (API-23 a API-25).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="UsuarioId">Usuário vinculado.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Especialidade">Especialidade.</param>
/// <param name="RegistroProfissional">CRM/UF.</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão para controle de concorrência (<c>xmin</c>).</param>
public sealed record MedicoDto(Guid Id, Guid UsuarioId, string Nome, string Especialidade, string RegistroProfissional, bool Ativo, uint Versao)
{
    internal static MedicoDto De(Medico m) => new(m.Id, m.UsuarioId, m.Nome, m.Especialidade, m.RegistroProfissional, m.Ativo, m.Versao);
}

/// <summary>Faixa da agenda semanal (API-26 e API-27).</summary>
/// <param name="DiaSemana">0 (domingo) a 6 (sábado).</param>
/// <param name="HoraInicio">Início.</param>
/// <param name="HoraFim">Fim.</param>
/// <param name="DuracaoTurnoMin">Duração do turno, de 5 a 240 minutos.</param>
public sealed record FaixaAgendaDto(int DiaSemana, TimeOnly HoraInicio, TimeOnly HoraFim, int DuracaoTurnoMin);

/// <summary>Persistência de médicos; as alterações são gravadas pela transação do comando.</summary>
public interface IMedicos
{
    /// <summary>Lista médicos por nome; inativos só quando pedido.</summary>
    Task<IReadOnlyList<Medico>> ListarAsync(bool incluirInativos, CancellationToken ct);

    /// <summary>Obtém o médico rastreado, opcionalmente com a agenda.</summary>
    Task<Medico?> ObterAsync(Guid id, bool comAgenda, CancellationToken ct);

    /// <summary>Obtém o médico vinculado ao usuário (sem rastreamento), se houver.</summary>
    Task<Medico?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Marca o médico para inserção.</summary>
    void Adicionar(Medico medico);

    /// <summary>Indica se o registro profissional já pertence a outro médico.</summary>
    Task<bool> RegistroEmUsoAsync(string registro, Guid? excetoId, CancellationToken ct);

    /// <summary>Indica se o usuário já está vinculado a outro médico.</summary>
    Task<bool> UsuarioVinculadoAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Informa a versão lida pelo cliente; a gravação falha com 409 se ela mudou.</summary>
    void InformarVersao(Medico medico, uint versao);
}

/// <summary>API-23: lista médicos.</summary>
public sealed record ListarMedicosQuery(bool IncluirInativos) : IQuery<IReadOnlyList<MedicoDto>>;

/// <summary>Executa a listagem; inativos só são mostrados ao Administrador.</summary>
public sealed class ListarMedicosHandler(IMedicos medicos, IUsuarioAtual atual) : IRequestHandler<ListarMedicosQuery, IReadOnlyList<MedicoDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<MedicoDto>> Handle(ListarMedicosQuery r, CancellationToken ct) =>
        [.. (await medicos.ListarAsync(r.IncluirInativos && atual.Perfil == "Administrador", ct)).Select(MedicoDto.De)];
}

/// <summary>API-24: cadastra médico.</summary>
/// <param name="UsuarioId">Usuário de perfil Médico a vincular.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Especialidade">Especialidade.</param>
/// <param name="RegistroProfissional">CRM/UF único.</param>
public sealed record CriarMedicoCommand(Guid UsuarioId, string Nome, string Especialidade, string RegistroProfissional) : ICommand<MedicoDto>;

/// <summary>Valida o cadastro.</summary>
public sealed class CriarMedicoValidator : AbstractValidator<CriarMedicoCommand>
{
    /// <summary>Cria o validador.</summary>
    public CriarMedicoValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty();
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Especialidade).NotEmpty().MaximumLength(100);
        RuleFor(x => x.RegistroProfissional).NotEmpty().MaximumLength(20);
    }
}

/// <summary>Cadastra o médico se o usuário é Médico e o registro é inédito.</summary>
public sealed class CriarMedicoHandler(IMedicos medicos, IGestaoAcesso acesso) : IRequestHandler<CriarMedicoCommand, MedicoDto>
{
    /// <inheritdoc />
    public async Task<MedicoDto> Handle(CriarMedicoCommand r, CancellationToken ct)
    {
        if (!await acesso.PossuiPerfilAsync(r.UsuarioId, "Medico", ct) || await medicos.UsuarioVinculadoAsync(r.UsuarioId, ct))
        {
            throw new DomainException("medico.usuario_invalido", "O usuário deve ter o perfil Médico e não estar vinculado a outro médico.");
        }

        var registro = r.RegistroProfissional.Trim();
        if (await medicos.RegistroEmUsoAsync(registro, null, ct))
        {
            throw new ConflitoException("medico.registro_duplicado", "Registro profissional já cadastrado.");
        }

        var medico = new Medico(r.UsuarioId, r.Nome.Trim(), r.Especialidade.Trim(), registro);
        medicos.Adicionar(medico);
        return MedicoDto.De(medico);
    }
}

/// <summary>API-25: edita ou inativa médico.</summary>
/// <param name="Id">Médico editado.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Especialidade">Especialidade.</param>
/// <param name="RegistroProfissional">CRM/UF único.</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record EditarMedicoCommand(Guid Id, string Nome, string Especialidade, string RegistroProfissional, bool Ativo, uint Versao) : ICommand<MedicoDto>;

/// <summary>Valida a edição.</summary>
public sealed class EditarMedicoValidator : AbstractValidator<EditarMedicoCommand>
{
    /// <summary>Cria o validador.</summary>
    public EditarMedicoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Especialidade).NotEmpty().MaximumLength(100);
        RuleFor(x => x.RegistroProfissional).NotEmpty().MaximumLength(20);
    }
}

/// <summary>Aplica a edição com controle de versão.</summary>
public sealed class EditarMedicoHandler(IMedicos medicos) : IRequestHandler<EditarMedicoCommand, MedicoDto>
{
    /// <inheritdoc />
    public async Task<MedicoDto> Handle(EditarMedicoCommand r, CancellationToken ct)
    {
        var medico = await medicos.ObterAsync(r.Id, false, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        var registro = r.RegistroProfissional.Trim();
        if (await medicos.RegistroEmUsoAsync(registro, r.Id, ct))
        {
            throw new ConflitoException("medico.registro_duplicado", "Registro profissional já cadastrado.");
        }

        medicos.InformarVersao(medico, r.Versao);
        medico.Atualizar(r.Nome.Trim(), r.Especialidade.Trim(), registro, r.Ativo);
        return MedicoDto.De(medico);
    }
}

/// <summary>API-26: agenda semanal do médico.</summary>
/// <param name="MedicoId">Médico consultado.</param>
public sealed record ObterAgendaQuery(Guid MedicoId) : IQuery<IReadOnlyList<FaixaAgendaDto>>;

/// <summary>Lê a agenda ordenada por dia e início.</summary>
public sealed class ObterAgendaHandler(IMedicos medicos) : IRequestHandler<ObterAgendaQuery, IReadOnlyList<FaixaAgendaDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<FaixaAgendaDto>> Handle(ObterAgendaQuery r, CancellationToken ct)
    {
        var medico = await medicos.ObterAsync(r.MedicoId, true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        return [.. medico.Agenda.OrderBy(f => f.DiaSemana).ThenBy(f => f.HoraInicio)
            .Select(f => new FaixaAgendaDto(f.DiaSemana, f.HoraInicio, f.HoraFim, f.DuracaoTurnoMin))];
    }
}

/// <summary>API-27: substitui a agenda semanal por inteiro.</summary>
/// <param name="MedicoId">Médico alterado.</param>
/// <param name="Faixas">Nova agenda completa.</param>
public sealed record SubstituirAgendaCommand(Guid MedicoId, IReadOnlyList<FaixaAgendaDto> Faixas) : ICommand<IReadOnlyList<FaixaAgendaDto>>;

/// <summary>Valida cada faixa (limites e fim após início); a sobreposição é regra de domínio (422).</summary>
public sealed class SubstituirAgendaValidator : AbstractValidator<SubstituirAgendaCommand>
{
    /// <summary>Cria o validador.</summary>
    public SubstituirAgendaValidator()
    {
        RuleFor(x => x.Faixas).NotNull();
        RuleForEach(x => x.Faixas).ChildRules(f =>
        {
            f.RuleFor(x => x.DiaSemana).InclusiveBetween(0, 6);
            f.RuleFor(x => x.HoraFim).GreaterThan(x => x.HoraInicio).WithMessage("O fim deve ser posterior ao início.");
            f.RuleFor(x => x.DuracaoTurnoMin).InclusiveBetween(FaixaAgenda.DuracaoMinima, FaixaAgenda.DuracaoMaxima);
        });
    }
}

/// <summary>Substitui a agenda; se houver sobreposição nada é gravado.</summary>
public sealed class SubstituirAgendaHandler(IMedicos medicos) : IRequestHandler<SubstituirAgendaCommand, IReadOnlyList<FaixaAgendaDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<FaixaAgendaDto>> Handle(SubstituirAgendaCommand r, CancellationToken ct)
    {
        var medico = await medicos.ObterAsync(r.MedicoId, true, ct) ?? throw new NaoEncontradoException("Médico não encontrado.");
        medico.SubstituirAgenda(r.Faixas.Select(f => new FaixaAgenda(f.DiaSemana, f.HoraInicio, f.HoraFim, f.DuracaoTurnoMin)));
        return r.Faixas;
    }
}
