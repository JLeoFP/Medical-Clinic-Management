using System.Text.RegularExpressions;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Pacientes;

/// <summary>Sexo do paciente (RF-01).</summary>
public enum Sexo
{
    /// <summary>Homem.</summary>
    Homem,

    /// <summary>Mulher.</summary>
    Mulher,
}

/// <summary>Como o cadastro nasceu (RN-16).</summary>
public enum OrigemCadastro
{
    /// <summary>Cadastrado pela Recepção.</summary>
    Recepcao,

    /// <summary>Autocadastro pelo portal (Fase 2).</summary>
    Portal,
}

/// <summary>CPF com 11 dígitos e dígitos verificadores válidos, guardado sem máscara (RN-09).</summary>
public readonly record struct Cpf
{
    /// <summary>Somente dígitos.</summary>
    public string Valor { get; }

    private Cpf(string valor) => Valor = valor;

    /// <summary>Remove tudo que não é dígito.</summary>
    public static string SoDigitos(string? texto) => new([.. (texto ?? string.Empty).Where(char.IsAsciiDigit)]);

    /// <summary>Indica se o texto (com ou sem máscara) é um CPF válido.</summary>
    public static bool EhValido(string? texto)
    {
        var d = SoDigitos(texto);
        if (d.Length != 11 || d.Distinct().Count() == 1)
        {
            return false;
        }

        return DigitoVerificador(d[..9], 10) == d[9] - '0' && DigitoVerificador(d[..10], 11) == d[10] - '0';
    }

    /// <summary>Cria o CPF normalizado.</summary>
    /// <exception cref="DomainException"><c>paciente.cpf_invalido</c> quando o CPF é inválido.</exception>
    public static Cpf Criar(string? texto) =>
        EhValido(texto) ? new Cpf(SoDigitos(texto)) : throw new DomainException("paciente.cpf_invalido", "CPF inválido.");

    private static int DigitoVerificador(string baseNumerica, int pesoInicial)
    {
        var soma = baseNumerica.Select((c, i) => (c - '0') * (pesoInicial - i)).Sum();
        var resto = soma * 10 % 11;
        return resto == 10 ? 0 : resto;
    }
}

/// <summary>E-mail normalizado (trim e minúsculas), RN-09.</summary>
public readonly partial record struct Email
{
    /// <summary>Endereço em minúsculas.</summary>
    public string Valor { get; }

    private Email(string valor) => Valor = valor;

    /// <summary>Indica se o texto tem formato básico de e-mail e cabe em 254 caracteres.</summary>
    public static bool EhValido(string? texto) =>
        !string.IsNullOrWhiteSpace(texto) && texto.Trim().Length <= 254 && Formato().IsMatch(texto.Trim());

    /// <summary>Cria o e-mail normalizado.</summary>
    /// <exception cref="DomainException"><c>paciente.email_invalido</c> quando o formato é inválido.</exception>
    public static Email Criar(string? texto) =>
        EhValido(texto) ? new Email(texto!.Trim().ToLowerInvariant()) : throw new DomainException("paciente.email_invalido", "E-mail inválido.");

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Formato();
}

/// <summary>Dados cadastrais do paciente, sem conteúdo clínico (RF-01, RNF-01).</summary>
public sealed class Paciente : AggregateRoot, IAuditavel
{
    /// <summary>Nome.</summary>
    public string Nome { get; private set; }

    /// <summary>Sobrenome.</summary>
    public string Sobrenome { get; private set; }

    /// <summary>Sexo.</summary>
    public Sexo Sexo { get; private set; }

    /// <summary>Data de nascimento; a idade nunca é persistida (RN-12).</summary>
    public DateOnly DataNascimento { get; private set; }

    /// <summary>CPF só com dígitos, único.</summary>
    public string Cpf { get; private set; }

    /// <summary>E-mail em minúsculas, único.</summary>
    public string Email { get; private set; }

    /// <summary>Telefone (DDD + número); pode repetir entre pacientes.</summary>
    public string Telefone { get; private set; }

    /// <summary>Telefone de familiar.</summary>
    public string? TelefoneFamiliar { get; private set; }

    /// <summary>Obra social.</summary>
    public string? ObraSocial { get; private set; }

    /// <summary>Bairro.</summary>
    public string Bairro { get; private set; }

    /// <summary>Logradouro.</summary>
    public string Logradouro { get; private set; }

    /// <summary>Número do endereço.</summary>
    public string Numero { get; private set; }

    /// <summary>Complemento (casa/apartamento).</summary>
    public string? Complemento { get; private set; }

    /// <summary>Conta do portal vinculada (Fase 2).</summary>
    public Guid? UsuarioId { get; private set; }

    /// <summary>Origem do cadastro.</summary>
    public OrigemCadastro OrigemCadastro { get; private set; }

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14).</summary>
    public uint Versao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private Paciente() =>
        (Nome, Sobrenome, Cpf, Email, Telefone, Bairro, Logradouro, Numero) =
        (string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>Cadastra um paciente com origem Recepção; <c>hoje</c> é a data atual na clínica, usada para recusar nascimento futuro.</summary>
    /// <exception cref="DomainException">Quando CPF, e-mail ou data de nascimento são inválidos.</exception>
    public Paciente(
        string nome, string sobrenome, Sexo sexo, DateOnly dataNascimento, string cpf, string email, string telefone,
        string? telefoneFamiliar, string? obraSocial, string bairro, string logradouro, string numero, string? complemento,
        DateOnly hoje)
    {
        (Nome, Sobrenome, Cpf, Email, Telefone, Bairro, Logradouro, Numero) = (nome, sobrenome, string.Empty, string.Empty, telefone, bairro, logradouro, numero);
        OrigemCadastro = OrigemCadastro.Recepcao;
        Atualizar(nome, sobrenome, sexo, dataNascimento, cpf, email, telefone, telefoneFamiliar, obraSocial, bairro, logradouro, numero, complemento, hoje);
    }

    /// <summary>Cria o paciente do autocadastro pelo portal, já vinculado à conta e com origem Portal (RN-16).</summary>
    /// <exception cref="DomainException">Quando CPF, e-mail ou data de nascimento são inválidos.</exception>
    public static Paciente AutoCadastrar(
        Guid usuarioId, string nome, string sobrenome, Sexo sexo, DateOnly dataNascimento, string cpf, string email, string telefone,
        string? telefoneFamiliar, string? obraSocial, string bairro, string logradouro, string numero, string? complemento,
        DateOnly hoje)
    {
        var paciente = new Paciente(
            nome, sobrenome, sexo, dataNascimento, cpf, email, telefone, telefoneFamiliar, obraSocial, bairro, logradouro, numero, complemento, hoje)
        {
            OrigemCadastro = OrigemCadastro.Portal,
        };
        paciente.VincularConta(usuarioId);
        return paciente;
    }

    /// <summary>Substitui os dados cadastrais, revalidando CPF, e-mail e data de nascimento.</summary>
    /// <exception cref="DomainException">Quando CPF, e-mail ou data de nascimento são inválidos.</exception>
    public void Atualizar(
        string nome, string sobrenome, Sexo sexo, DateOnly dataNascimento, string cpf, string email, string telefone,
        string? telefoneFamiliar, string? obraSocial, string bairro, string logradouro, string numero, string? complemento,
        DateOnly hoje)
    {
        if (dataNascimento > hoje)
        {
            throw new DomainException("paciente.nascimento_futuro", "A data de nascimento não pode ser futura.");
        }

        (Nome, Sobrenome, Sexo, DataNascimento) = (nome, sobrenome, sexo, dataNascimento);
        (Cpf, Email) = (Pacientes.Cpf.Criar(cpf).Valor, Pacientes.Email.Criar(email).Valor);
        (Telefone, TelefoneFamiliar, ObraSocial) = (telefone, telefoneFamiliar, obraSocial);
        (Bairro, Logradouro, Numero, Complemento) = (bairro, logradouro, numero, complemento);
    }

    /// <summary>Vincula a conta do portal ao paciente; cada paciente tem no máximo uma conta (RN-14).</summary>
    /// <exception cref="DomainException"><c>paciente.conta_ja_vinculada</c> quando já há conta vinculada.</exception>
    public void VincularConta(Guid usuarioId)
    {
        if (UsuarioId is not null)
        {
            throw new DomainException("paciente.conta_ja_vinculada", "O paciente já possui uma conta vinculada.");
        }

        UsuarioId = usuarioId;
    }

    /// <summary>Idade completa em anos na data informada (RN-12); aniversário de 29/02 é contado em 28/02 nos anos não bissextos.</summary>
    public int IdadeEm(DateOnly hoje)
    {
        var idade = hoje.Year - DataNascimento.Year;
        return hoje < DataNascimento.AddYears(idade) ? idade - 1 : idade;
    }
}
