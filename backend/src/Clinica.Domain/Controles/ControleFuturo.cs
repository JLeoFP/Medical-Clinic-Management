using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Controles;

/// <summary>Unidade do prazo do próximo controle.</summary>
public enum UnidadePrazo
{
    /// <summary>Semanas (7 dias cada).</summary>
    Semanas,

    /// <summary>Meses de calendário.</summary>
    Meses,
}

/// <summary>Situação do controle (PRD §9.1).</summary>
public enum StatusControle
{
    /// <summary>Data prevista ainda fora da janela de agenda.</summary>
    Pendente,

    /// <summary>Dentro da janela; entra na lista de trabalho da Recepção.</summary>
    NaJanela,

    /// <summary>Houve ao menos uma tentativa de contato.</summary>
    Contatado,

    /// <summary>Turno marcado.</summary>
    Agendado,

    /// <summary>Turno atendido.</summary>
    Realizado,

    /// <summary>Cancelado manualmente, com motivo.</summary>
    Cancelado,
}

/// <summary>Canal de uma tentativa de contato (RF-12).</summary>
public enum CanalContato
{
    /// <summary>Ligação telefônica.</summary>
    Telefone,

    /// <summary>Mensagem pelo WhatsApp.</summary>
    WhatsApp,

    /// <summary>Mensagem de e-mail.</summary>
    Email,

    /// <summary>Contato presencial.</summary>
    Presencial,
}

/// <summary>Resultado de uma tentativa de contato (RF-12).</summary>
public enum ResultadoContato
{
    /// <summary>O paciente aceitou agendar (o status só muda quando o turno é marcado).</summary>
    Agendou,

    /// <summary>Ninguém atendeu.</summary>
    NaoAtendeu,

    /// <summary>Pediu para retornar depois.</summary>
    RetornarDepois,

    /// <summary>Número inválido.</summary>
    NumeroInvalido,

    /// <summary>Recusou o controle.</summary>
    Recusou,
}

/// <summary>Prazo do próximo controle: de 1 a 60 semanas ou meses a partir da data do atendimento (RF-07, DT-51).</summary>
/// <param name="Quantidade">Quantidade, de 1 a 60.</param>
/// <param name="Unidade">Semanas ou meses.</param>
public readonly record struct PrazoControle(int Quantidade, UnidadePrazo Unidade)
{
    /// <summary>Menor quantidade permitida.</summary>
    public const int Minimo = 1;

    /// <summary>Maior quantidade permitida.</summary>
    public const int Maximo = 60;

    /// <summary>Data prevista: <paramref name="dataBase"/> mais o prazo (2026-11-18 + 6 meses = 2027-05-18).</summary>
    public DateOnly DataPrevista(DateOnly dataBase) =>
        Unidade == UnidadePrazo.Meses ? dataBase.AddMonths(Quantidade) : dataBase.AddDays(7 * Quantidade);
}

/// <summary>Controle futuro de um paciente com um médico (RF-07 a RF-15, CMP-05).</summary>
public sealed class ControleFuturo : AggregateRoot, IAuditavel
{
    /// <summary>Tamanho máximo do motivo de cancelamento.</summary>
    public const int MotivoMaximo = 250;

    /// <summary>Paciente.</summary>
    public Guid PacienteId { get; private set; }

    /// <summary>Médico responsável.</summary>
    public Guid MedicoId { get; private set; }

    /// <summary>Evolução em que o controle foi indicado.</summary>
    public Guid? EvolucaoOrigemId { get; private set; }

    /// <summary>Quantidade do prazo informado, quando houve prazo.</summary>
    public int? PrazoQuantidade { get; private set; }

    /// <summary>Unidade do prazo informado, quando houve prazo.</summary>
    public UnidadePrazo? PrazoUnidade { get; private set; }

    /// <summary>Data prevista do controle.</summary>
    public DateOnly DataPrevista { get; private set; }

    /// <summary>Situação atual.</summary>
    public StatusControle Status { get; private set; }

    /// <summary>Turno vinculado enquanto <see cref="StatusControle.Agendado"/> ou <see cref="StatusControle.Realizado"/>.</summary>
    public Guid? TurnoId { get; private set; }

    /// <summary>Motivo do cancelamento.</summary>
    public string? MotivoCancelamento { get; private set; }

    /// <summary>Versão da linha (<c>xmin</c>) para concorrência otimista (DT-14); válida só após a leitura.</summary>
    public uint Versao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private ControleFuturo() { }

    private ControleFuturo(Guid pacienteId, Guid medicoId, Guid evolucaoOrigemId, DateOnly dataPrevista, DateOnly hoje, int janelaMeses)
    {
        (PacienteId, MedicoId, EvolucaoOrigemId, DataPrevista) = (pacienteId, medicoId, evolucaoOrigemId, dataPrevista);
        Status = dataPrevista <= hoje.AddMonths(janelaMeses) ? StatusControle.NaJanela : StatusControle.Pendente;
    }

    /// <summary>Cria o controle a partir de um prazo; o status inicial depende da janela de agenda.</summary>
    /// <param name="pacienteId">Paciente.</param>
    /// <param name="medicoId">Médico.</param>
    /// <param name="evolucaoOrigemId">Evolução de origem.</param>
    /// <param name="prazo">Prazo informado.</param>
    /// <param name="dataBase">Data local do atendimento.</param>
    /// <param name="hoje">Data local atual.</param>
    /// <param name="janelaMeses">Janela de agenda aberta, em meses.</param>
    public static ControleFuturo PorPrazo(
        Guid pacienteId, Guid medicoId, Guid evolucaoOrigemId, PrazoControle prazo, DateOnly dataBase, DateOnly hoje, int janelaMeses) =>
        new(pacienteId, medicoId, evolucaoOrigemId, prazo.DataPrevista(dataBase), hoje, janelaMeses)
        {
            PrazoQuantidade = prazo.Quantidade,
            PrazoUnidade = prazo.Unidade,
        };

    /// <summary>Cria o controle a partir de uma data aproximada (hoje ou futura).</summary>
    /// <exception cref="DomainException"><c>controle.data_passada</c> quando a data é anterior a hoje.</exception>
    public static ControleFuturo PorData(
        Guid pacienteId, Guid medicoId, Guid evolucaoOrigemId, DateOnly dataAproximada, DateOnly hoje, int janelaMeses) =>
        dataAproximada < hoje
            ? throw new DomainException("controle.data_passada", "A data aproximada não pode estar no passado.")
            : new(pacienteId, medicoId, evolucaoOrigemId, dataAproximada, hoje, janelaMeses);

    /// <summary>Move <see cref="StatusControle.Pendente"/> para <see cref="StatusControle.NaJanela"/>.</summary>
    public void EntrarNaJanela() => Transicionar(StatusControle.NaJanela, StatusControle.Pendente);

    /// <summary>Tentativa de contato: <see cref="StatusControle.NaJanela"/> vira <see cref="StatusControle.Contatado"/>; nas demais não muda.</summary>
    /// <exception cref="DomainException"><c>controle.transicao_invalida</c> fora de NaJanela/Contatado.</exception>
    public void RegistrarContato()
    {
        if (Status is not (StatusControle.NaJanela or StatusControle.Contatado))
        {
            throw Invalida();
        }

        Status = StatusControle.Contatado;
    }

    /// <summary>Vincula o turno marcado.</summary>
    /// <exception cref="DomainException"><c>controle.nao_vinculavel</c> fora de NaJanela/Contatado.</exception>
    public void Agendar(Guid turnoId)
    {
        if (Status is not (StatusControle.NaJanela or StatusControle.Contatado))
        {
            throw new DomainException("controle.nao_vinculavel", "O controle não está disponível para agendamento.");
        }

        (Status, TurnoId) = (StatusControle.Agendado, turnoId);
    }

    /// <summary>O turno foi cancelado: volta a <see cref="StatusControle.NaJanela"/> e libera o turno.</summary>
    public void DesfazerAgendamento()
    {
        Transicionar(StatusControle.NaJanela, StatusControle.Agendado);
        TurnoId = null;
    }

    /// <summary>O turno foi atendido.</summary>
    public void Realizar() => Transicionar(StatusControle.Realizado, StatusControle.Agendado);

    /// <summary>Cancela com motivo obrigatório a partir de Pendente, NaJanela ou Contatado.</summary>
    /// <exception cref="DomainException"><c>controle.transicao_invalida</c> em outro status.</exception>
    public void Cancelar(string motivo)
    {
        if (Status is not (StatusControle.Pendente or StatusControle.NaJanela or StatusControle.Contatado))
        {
            throw Invalida();
        }

        (Status, MotivoCancelamento) = (StatusControle.Cancelado, motivo.Trim());
    }

    private void Transicionar(StatusControle destino, StatusControle origem)
    {
        if (Status != origem)
        {
            throw Invalida();
        }

        Status = destino;
    }

    private static DomainException Invalida() =>
        new("controle.transicao_invalida", "A operação não é permitida no status atual do controle.");
}

/// <summary>Tentativa de contato com o paciente de um controle (RF-12); só inserção.</summary>
public sealed class TentativaContato : Entity, IAuditavel
{
    /// <summary>Tamanho máximo da observação.</summary>
    public const int ObservacaoMaxima = 500;

    /// <summary>Controle trabalhado.</summary>
    public Guid ControleId { get; private set; }

    /// <summary>Funcionário (usuário) que registrou.</summary>
    public Guid FuncionarioId { get; private set; }

    /// <summary>Instante UTC da tentativa.</summary>
    public DateTimeOffset RealizadaEm { get; private set; }

    /// <summary>Canal usado.</summary>
    public CanalContato Canal { get; private set; }

    /// <summary>Resultado obtido.</summary>
    public ResultadoContato Resultado { get; private set; }

    /// <summary>Observação opcional.</summary>
    public string? Observacao { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private TentativaContato() { }

    /// <summary>Cria a tentativa.</summary>
    public TentativaContato(Guid controleId, Guid funcionarioId, DateTimeOffset realizadaEm, CanalContato canal, ResultadoContato resultado, string? observacao) =>
        (ControleId, FuncionarioId, RealizadaEm, Canal, Resultado, Observacao) =
        (controleId, funcionarioId, realizadaEm, canal, resultado, string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim());
}
