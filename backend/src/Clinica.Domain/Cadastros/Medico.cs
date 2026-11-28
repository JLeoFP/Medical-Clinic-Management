using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Cadastros;

/// <summary>Faixa semanal de atendimento de um médico (tabela <c>agendas_medico</c>, RF-16).</summary>
public sealed class FaixaAgenda : Entity
{
    /// <summary>Duração mínima do turno, em minutos.</summary>
    public const int DuracaoMinima = 5;

    /// <summary>Duração máxima do turno, em minutos.</summary>
    public const int DuracaoMaxima = 240;

    /// <summary>Médico dono da faixa.</summary>
    public Guid MedicoId { get; private set; }

    /// <summary>Dia da semana, de 0 (domingo) a 6 (sábado).</summary>
    public int DiaSemana { get; private set; }

    /// <summary>Início da faixa.</summary>
    public TimeOnly HoraInicio { get; private set; }

    /// <summary>Fim da faixa; sempre posterior ao início.</summary>
    public TimeOnly HoraFim { get; private set; }

    /// <summary>Duração de cada turno, em minutos.</summary>
    public int DuracaoTurnoMin { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private FaixaAgenda() { }

    /// <summary>Cria uma faixa validando dia, intervalo e duração.</summary>
    /// <exception cref="DomainException">Quando algum valor está fora dos limites.</exception>
    public FaixaAgenda(int diaSemana, TimeOnly horaInicio, TimeOnly horaFim, int duracaoTurnoMin)
    {
        if (diaSemana is < 0 or > 6)
        {
            throw new DomainException("agenda.dia_invalido", "O dia da semana deve estar entre 0 e 6.");
        }

        if (horaFim <= horaInicio)
        {
            throw new DomainException("agenda.faixa_invalida", "O fim da faixa deve ser posterior ao início.");
        }

        if (duracaoTurnoMin is < DuracaoMinima or > DuracaoMaxima)
        {
            throw new DomainException("agenda.duracao_invalida", $"A duração do turno deve estar entre {DuracaoMinima} e {DuracaoMaxima} minutos.");
        }

        (DiaSemana, HoraInicio, HoraFim, DuracaoTurnoMin) = (diaSemana, horaInicio, horaFim, duracaoTurnoMin);
    }

    internal bool Sobrepoe(FaixaAgenda outra) =>
        DiaSemana == outra.DiaSemana && HoraInicio < outra.HoraFim && outra.HoraInicio < HoraFim;
}

/// <summary>Médico vinculado a um usuário de perfil Médico, com sua agenda semanal (RF-16).</summary>
public sealed class Medico : AggregateRoot, IAuditavel
{
    private readonly List<FaixaAgenda> _agenda = [];

    /// <summary>Usuário (Identity) vinculado, referenciado só pelo identificador.</summary>
    public Guid UsuarioId { get; private set; }

    /// <summary>Nome de exibição.</summary>
    public string Nome { get; private set; }

    /// <summary>Especialidade.</summary>
    public string Especialidade { get; private set; }

    /// <summary>Registro profissional (CRM/UF), único.</summary>
    public string RegistroProfissional { get; private set; }

    /// <summary>Médico inativo não recebe novas marcações (DT-15).</summary>
    public bool Ativo { get; private set; } = true;

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14).</summary>
    public uint Versao { get; private set; }

    /// <summary>Faixas da agenda semanal.</summary>
    public IReadOnlyCollection<FaixaAgenda> Agenda => _agenda;

    /// <summary>Construtor para o EF Core.</summary>
    private Medico() => (Nome, Especialidade, RegistroProfissional) = (string.Empty, string.Empty, string.Empty);

    /// <summary>Cadastra um médico ativo.</summary>
    public Medico(Guid usuarioId, string nome, string especialidade, string registroProfissional)
    {
        UsuarioId = usuarioId;
        (Nome, Especialidade, RegistroProfissional) = (nome, especialidade, registroProfissional);
    }

    /// <summary>Altera os dados cadastrais e a situação.</summary>
    public void Atualizar(string nome, string especialidade, string registroProfissional, bool ativo) =>
        (Nome, Especialidade, RegistroProfissional, Ativo) = (nome, especialidade, registroProfissional, ativo);

    /// <summary>Substitui a agenda por inteiro; em caso de sobreposição a agenda atual é mantida.</summary>
    /// <exception cref="DomainException"><c>agenda.faixas_sobrepostas</c> quando duas faixas do mesmo dia se sobrepõem.</exception>
    public void SubstituirAgenda(IEnumerable<FaixaAgenda> faixas)
    {
        var novas = faixas.ToList();
        for (var i = 0; i < novas.Count; i++)
        {
            for (var j = i + 1; j < novas.Count; j++)
            {
                if (novas[i].Sobrepoe(novas[j]))
                {
                    throw new DomainException("agenda.faixas_sobrepostas", "Há faixas sobrepostas no mesmo dia da semana.");
                }
            }
        }

        _agenda.Clear();
        _agenda.AddRange(novas);
    }
}

/// <summary>Tipo de atendimento com a tarifa vigente (RF-20, RF-25).</summary>
public sealed class TipoAtendimento : AggregateRoot, IAuditavel
{
    /// <summary>Nome único.</summary>
    public string Nome { get; private set; }

    /// <summary>Tarifa vigente, maior ou igual a zero.</summary>
    public decimal TarifaVigente { get; private set; }

    /// <summary>Tipo inativo não é oferecido para novos turnos.</summary>
    public bool Ativo { get; private set; } = true;

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14).</summary>
    public uint Versao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private TipoAtendimento() => Nome = string.Empty;

    /// <summary>Cria um tipo ativo.</summary>
    /// <exception cref="DomainException">Quando a tarifa é negativa.</exception>
    public TipoAtendimento(string nome, decimal tarifaVigente)
    {
        Nome = nome;
        ValidarTarifa(tarifaVigente);
        TarifaVigente = tarifaVigente;
    }

    /// <summary>Altera nome, tarifa e situação.</summary>
    /// <exception cref="DomainException">Quando a tarifa é negativa.</exception>
    public void Atualizar(string nome, decimal tarifaVigente, bool ativo)
    {
        ValidarTarifa(tarifaVigente);
        (Nome, TarifaVigente, Ativo) = (nome, tarifaVigente, ativo);
    }

    private static void ValidarTarifa(decimal tarifa)
    {
        if (tarifa < 0)
        {
            throw new DomainException("tipo_atendimento.tarifa_invalida", "A tarifa não pode ser negativa.");
        }
    }
}
