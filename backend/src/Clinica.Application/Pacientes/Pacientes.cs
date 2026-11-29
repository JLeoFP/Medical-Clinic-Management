using Clinica.Application.Common;
using Clinica.Application.Controles;
using Clinica.Application.Portal;
using Clinica.Domain.Pacientes;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Pacientes;

/// <summary>Ficha do paciente (API-11 a API-14): dados pessoais e idade, sem nenhum conteúdo clínico (RNF-01).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Sobrenome">Sobrenome.</param>
/// <param name="Sexo">Homem ou Mulher.</param>
/// <param name="DataNascimento">Data de nascimento.</param>
/// <param name="Idade">Idade completa, calculada na leitura (RN-12).</param>
/// <param name="Cpf">CPF só com dígitos.</param>
/// <param name="Email">E-mail em minúsculas.</param>
/// <param name="Telefone">Telefone só com dígitos.</param>
/// <param name="TelefoneFamiliar">Telefone de familiar.</param>
/// <param name="ObraSocial">Obra social.</param>
/// <param name="Bairro">Bairro.</param>
/// <param name="Logradouro">Logradouro.</param>
/// <param name="Numero">Número.</param>
/// <param name="Complemento">Complemento.</param>
/// <param name="OrigemCadastro">Recepcao ou Portal.</param>
/// <param name="ProximoControle">Controle ativo mais próximo (data e status), sem conteúdo clínico.</param>
/// <param name="Versao">Versão para controle de concorrência (<c>xmin</c>); releia após gravar.</param>
public sealed record PacienteFichaDto(
    Guid Id, string Nome, string Sobrenome, string Sexo, DateOnly DataNascimento, int Idade, string Cpf, string Email,
    string Telefone, string? TelefoneFamiliar, string? ObraSocial, string Bairro, string Logradouro, string Numero,
    string? Complemento, string OrigemCadastro, ProximoControlePacienteDto? ProximoControle, uint Versao)
{
    internal static PacienteFichaDto De(Paciente p, DateOnly hoje, ProximoControlePacienteDto? proximoControle = null) => new(
        p.Id, p.Nome, p.Sobrenome, p.Sexo.ToString(), p.DataNascimento, p.IdadeEm(hoje), p.Cpf, p.Email, p.Telefone,
        p.TelefoneFamiliar, p.ObraSocial, p.Bairro, p.Logradouro, p.Numero, p.Complemento, p.OrigemCadastro.ToString(),
        proximoControle, p.Versao);
}

/// <summary>Item da busca (API-11).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nome">Nome.</param>
/// <param name="Sobrenome">Sobrenome.</param>
/// <param name="Cpf">CPF só com dígitos.</param>
/// <param name="Telefone">Telefone só com dígitos.</param>
/// <param name="DataNascimento">Data de nascimento.</param>
/// <param name="Idade">Idade completa.</param>
public sealed record PacienteResumoDto(Guid Id, string Nome, string Sobrenome, string Cpf, string Telefone, DateOnly DataNascimento, int Idade);

/// <summary>Persistência de pacientes; as alterações são gravadas pela transação do comando.</summary>
public interface IPacientes
{
    /// <summary>Obtém o paciente rastreado.</summary>
    Task<Paciente?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Marca o paciente para inserção.</summary>
    void Adicionar(Paciente paciente);

    /// <summary>Paciente (outro que não <paramref name="excetoId"/>) dono do CPF, se existir.</summary>
    Task<Paciente?> BuscarPorCpfAsync(string cpf, Guid? excetoId, CancellationToken ct);

    /// <summary>Indica se o e-mail pertence a outro paciente.</summary>
    Task<bool> EmailEmUsoAsync(string email, Guid? excetoId, CancellationToken ct);

    /// <summary>Busca paginada por prefixo de nome/sobrenome ou de CPF, ordenada por nome.</summary>
    Task<(IReadOnlyList<Paciente> Itens, int Total)> BuscarAsync(string? termo, int pagina, int tamanho, CancellationToken ct);

    /// <summary>Indica se a conta do portal já está vinculada a um paciente.</summary>
    Task<bool> UsuarioVinculadoAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Paciente vinculado à conta do portal, ou nulo enquanto o cadastro está pendente.</summary>
    Task<Paciente?> ObterPorUsuarioAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Informa a versão lida pelo cliente; a gravação falha com 409 se ela mudou.</summary>
    void InformarVersao(Paciente paciente, uint versao);
}

/// <summary>Dados cadastrais recebidos do cliente (RF-01); CPF e telefones podem vir com máscara.</summary>
public abstract record DadosPaciente
{
    /// <summary>Nome.</summary>
    public string Nome { get; init; } = string.Empty;

    /// <summary>Sobrenome.</summary>
    public string Sobrenome { get; init; } = string.Empty;

    /// <summary>Homem ou Mulher.</summary>
    public string Sexo { get; init; } = string.Empty;

    /// <summary>Data de nascimento, não futura.</summary>
    public DateOnly DataNascimento { get; init; }

    /// <summary>CPF, com ou sem máscara.</summary>
    public string Cpf { get; init; } = string.Empty;

    /// <summary>E-mail.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Telefone com DDD.</summary>
    public string Telefone { get; init; } = string.Empty;

    /// <summary>Telefone de familiar (opcional).</summary>
    public string? TelefoneFamiliar { get; init; }

    /// <summary>Obra social (opcional).</summary>
    public string? ObraSocial { get; init; }

    /// <summary>Bairro.</summary>
    public string Bairro { get; init; } = string.Empty;

    /// <summary>Logradouro.</summary>
    public string Logradouro { get; init; } = string.Empty;

    /// <summary>Número.</summary>
    public string Numero { get; init; } = string.Empty;

    /// <summary>Complemento (opcional).</summary>
    public string? Complemento { get; init; }
}

/// <summary>Regras de formato compartilhadas por cadastro e edição.</summary>
/// <typeparam name="T">Comando validado.</typeparam>
public abstract class DadosPacienteValidator<T> : AbstractValidator<T> where T : DadosPaciente
{
    /// <summary>Cria o validador; a data atual vem do fuso da clínica (DT-26).</summary>
    protected DadosPacienteValidator(RelogioClinica relogio)
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Sobrenome).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Sexo).Must(s => Enum.TryParse<Sexo>(s, out var v) && Enum.IsDefined(v)).WithMessage("Informe Homem ou Mulher.");
        RuleFor(x => x.DataNascimento).NotEqual(default(DateOnly)).WithMessage("Informe a data de nascimento.")
            .Must(d => d <= relogio.Hoje).WithMessage("A data de nascimento não pode ser futura.");
        RuleFor(x => x.Cpf).Must(c => Domain.Pacientes.Cpf.EhValido(c)).WithMessage("CPF inválido.");
        RuleFor(x => x.Email).Must(e => Domain.Pacientes.Email.EhValido(e)).WithMessage("E-mail inválido.");
        RuleFor(x => x.Telefone).Must(TelefoneValido).WithMessage("Telefone inválido.");
        RuleFor(x => x.TelefoneFamiliar).Must(t => string.IsNullOrWhiteSpace(t) || TelefoneValido(t)).WithMessage("Telefone inválido.");
        RuleFor(x => x.ObraSocial).MaximumLength(100);
        RuleFor(x => x.Bairro).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Logradouro).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Numero).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Complemento).MaximumLength(60);
    }

    private static bool TelefoneValido(string? t)
    {
        var d = Domain.Pacientes.Cpf.SoDigitos(t);
        return d.Length is 10 or 11;
    }
}

internal static class PacienteMapeamento
{
    internal static Paciente Novo(DadosPaciente d, DateOnly hoje) => new(
        d.Nome.Trim(), d.Sobrenome.Trim(), Enum.Parse<Sexo>(d.Sexo), d.DataNascimento, d.Cpf, d.Email,
        Domain.Pacientes.Cpf.SoDigitos(d.Telefone), Opcional(d.TelefoneFamiliar, true), Opcional(d.ObraSocial),
        d.Bairro.Trim(), d.Logradouro.Trim(), d.Numero.Trim(), Opcional(d.Complemento), hoje);

    internal static void Aplicar(Paciente p, DadosPaciente d, DateOnly hoje) => p.Atualizar(
        d.Nome.Trim(), d.Sobrenome.Trim(), Enum.Parse<Sexo>(d.Sexo), d.DataNascimento, d.Cpf, d.Email,
        Domain.Pacientes.Cpf.SoDigitos(d.Telefone), Opcional(d.TelefoneFamiliar, true), Opcional(d.ObraSocial),
        d.Bairro.Trim(), d.Logradouro.Trim(), d.Numero.Trim(), Opcional(d.Complemento), hoje);

    internal static Paciente AutoCadastro(DadosPaciente d, Guid usuarioId, DateOnly hoje) => Paciente.AutoCadastrar(
        usuarioId, d.Nome.Trim(), d.Sobrenome.Trim(), Enum.Parse<Sexo>(d.Sexo), d.DataNascimento, d.Cpf, d.Email,
        Domain.Pacientes.Cpf.SoDigitos(d.Telefone), Opcional(d.TelefoneFamiliar, true), Opcional(d.ObraSocial),
        d.Bairro.Trim(), d.Logradouro.Trim(), d.Numero.Trim(), Opcional(d.Complemento), hoje);

    private static string? Opcional(string? texto, bool telefone = false)
    {
        var t = telefone ? Domain.Pacientes.Cpf.SoDigitos(texto) : texto?.Trim();
        return string.IsNullOrEmpty(t) ? null : t;
    }

    /// <summary>Garante CPF e e-mail livres; o 409 do CPF identifica o paciente existente (HU-05).</summary>
    internal static async Task GarantirUnicidadeAsync(IPacientes pacientes, DadosPaciente d, Guid? excetoId, CancellationToken ct)
    {
        var cpf = Domain.Pacientes.Cpf.Criar(d.Cpf).Valor;
        if (await pacientes.BuscarPorCpfAsync(cpf, excetoId, ct) is { } existente)
        {
            throw new ConflitoException("paciente.cpf_duplicado", "Já existe um paciente cadastrado com este CPF.",
                new { existente.Id, existente.Nome, existente.Sobrenome });
        }

        if (await pacientes.EmailEmUsoAsync(Domain.Pacientes.Email.Criar(d.Email).Valor, excetoId, ct))
        {
            throw new ConflitoException("paciente.email_duplicado", "Já existe um paciente cadastrado com este e-mail.");
        }
    }
}

/// <summary>API-12: cadastra paciente (origem Recepção).</summary>
public sealed record CadastrarPacienteCommand : DadosPaciente, ICommand<PacienteFichaDto>;

/// <summary>Valida o cadastro.</summary>
public sealed class CadastrarPacienteValidator(RelogioClinica relogio) : DadosPacienteValidator<CadastrarPacienteCommand>(relogio);

/// <summary>Cadastra o paciente se CPF e e-mail estão livres.</summary>
public sealed class CadastrarPacienteHandler(IPacientes pacientes, IContasPortal contas, RelogioClinica relogio)
    : IRequestHandler<CadastrarPacienteCommand, PacienteFichaDto>
{
    /// <inheritdoc />
    public async Task<PacienteFichaDto> Handle(CadastrarPacienteCommand r, CancellationToken ct)
    {
        await PacienteMapeamento.GarantirUnicidadeAsync(pacientes, r, null, ct);
        var paciente = PacienteMapeamento.Novo(r, relogio.Hoje);
        pacientes.Adicionar(paciente);
        // Conta do portal já confirmada com este e-mail e sem cadastro passa a ser deste paciente (RN-14).
        await contas.SincronizarContaAsync(paciente, ct);
        return PacienteFichaDto.De(paciente, relogio.Hoje);
    }
}

/// <summary>API-14: edita paciente.</summary>
public sealed record EditarPacienteCommand : DadosPaciente, ICommand<PacienteFichaDto>
{
    /// <summary>Paciente editado (vem da rota).</summary>
    public Guid Id { get; init; }

    /// <summary>Versão lida pelo cliente.</summary>
    public uint Versao { get; init; }
}

/// <summary>Valida a edição.</summary>
public sealed class EditarPacienteValidator(RelogioClinica relogio) : DadosPacienteValidator<EditarPacienteCommand>(relogio);

/// <summary>Aplica a edição com controle de versão e sincroniza a conta do portal quando o e-mail muda (RN-17).</summary>
public sealed class EditarPacienteHandler(IPacientes pacientes, IControles controles, IContasPortal contas, RelogioClinica relogio)
    : IRequestHandler<EditarPacienteCommand, PacienteFichaDto>
{
    /// <inheritdoc />
    public async Task<PacienteFichaDto> Handle(EditarPacienteCommand r, CancellationToken ct)
    {
        var paciente = await pacientes.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Paciente não encontrado.");
        await PacienteMapeamento.GarantirUnicidadeAsync(pacientes, r, r.Id, ct);
        pacientes.InformarVersao(paciente, r.Versao);
        var emailAnterior = paciente.Email;
        PacienteMapeamento.Aplicar(paciente, r, relogio.Hoje);
        if (paciente.Email != emailAnterior)
        {
            await contas.SincronizarContaAsync(paciente, ct);
        }

        return PacienteFichaDto.De(paciente, relogio.Hoje, await controles.ProximoDoPacienteAsync(paciente.Id, ct));
    }
}

/// <summary>API-11: busca por prefixo de nome/sobrenome ou CPF (DT-49).</summary>
/// <param name="Termo">Só dígitos (≥ 3): CPF; texto (≥ 2 caracteres): nome/sobrenome; vazio: lista tudo.</param>
/// <param name="Page">Página, a partir de 1.</param>
/// <param name="PageSize">Itens por página, de 1 a 100.</param>
public sealed record BuscarPacientesQuery(string? Termo, int Page = 1, int PageSize = 20) : IQuery<PaginaDto<PacienteResumoDto>>;

/// <summary>Valida paginação e o tamanho mínimo do termo.</summary>
public sealed class BuscarPacientesValidator : AbstractValidator<BuscarPacientesQuery>
{
    /// <summary>Cria o validador.</summary>
    public BuscarPacientesValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Termo).Must(TermoSuficiente).WithMessage("Digite ao menos 2 letras ou 3 dígitos do CPF.");
    }

    private static bool TermoSuficiente(string? termo)
    {
        var t = termo?.Trim() ?? string.Empty;
        if (t.Length == 0)
        {
            return true;
        }

        var apenasDigitos = t.All(c => char.IsAsciiDigit(c) || c is '.' or '-');
        return apenasDigitos ? Cpf.SoDigitos(t).Length >= 3 : t.Length >= 2;
    }
}

/// <summary>Executa a busca. Leitura de lista não é auditada por paciente (DT-19 audita a ficha).</summary>
public sealed class BuscarPacientesHandler(IPacientes pacientes, RelogioClinica relogio) : IRequestHandler<BuscarPacientesQuery, PaginaDto<PacienteResumoDto>>
{
    /// <inheritdoc />
    public async Task<PaginaDto<PacienteResumoDto>> Handle(BuscarPacientesQuery r, CancellationToken ct)
    {
        var (itens, total) = await pacientes.BuscarAsync(r.Termo?.Trim(), r.Page, r.PageSize, ct);
        var hoje = relogio.Hoje;
        return new PaginaDto<PacienteResumoDto>(
            [.. itens.Select(p => new PacienteResumoDto(p.Id, p.Nome, p.Sobrenome, p.Cpf, p.Telefone, p.DataNascimento, p.IdadeEm(hoje)))],
            r.Page, r.PageSize, total);
    }
}

/// <summary>API-13: ficha do paciente; a leitura é auditada com o <c>paciente_id</c> (DT-19).</summary>
/// <param name="Id">Paciente consultado.</param>
[AuditarLeitura("Paciente")]
public sealed record ObterFichaPacienteQuery(Guid Id) : IQuery<PacienteFichaDto>, IReferenciaPaciente
{
    /// <inheritdoc />
    Guid? IReferenciaPaciente.PacienteId => Id;
}

/// <summary>Monta a ficha com a idade do dia.</summary>
public sealed class ObterFichaPacienteHandler(IPacientes pacientes, IControles controles, RelogioClinica relogio)
    : IRequestHandler<ObterFichaPacienteQuery, PacienteFichaDto>
{
    /// <inheritdoc />
    public async Task<PacienteFichaDto> Handle(ObterFichaPacienteQuery r, CancellationToken ct) =>
        PacienteFichaDto.De(
            await pacientes.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Paciente não encontrado."),
            relogio.Hoje, await controles.ProximoDoPacienteAsync(r.Id, ct));
}
