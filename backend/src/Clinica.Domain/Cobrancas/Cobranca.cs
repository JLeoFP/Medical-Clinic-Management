using Clinica.Domain.Agenda;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Shared;

namespace Clinica.Domain.Cobrancas;

/// <summary>Meio de pagamento registrado; o processamento do cartão ocorre fora do sistema (RN-06).</summary>
public enum MeioPagamento
{
    /// <summary>Cartão de crédito.</summary>
    Credito,

    /// <summary>Cartão de débito.</summary>
    Debito,

    /// <summary>Dinheiro: recebe o desconto configurado (RN-05).</summary>
    Dinheiro,
}

/// <summary>Valores calculados de uma cobrança.</summary>
/// <param name="ValorBruto">Tarifa vigente do tipo de atendimento.</param>
/// <param name="PercentualDesconto">Percentual aplicado (0 fora do dinheiro).</param>
/// <param name="Desconto">Desconto em reais, com 2 casas.</param>
/// <param name="ValorFinal">Bruto menos desconto.</param>
public sealed record ValoresCobranca(decimal ValorBruto, decimal PercentualDesconto, decimal Desconto, decimal ValorFinal);

/// <summary>Cálculo puro da cobrança (RF-26, RF-27, RN-04, RN-05; TDD §8.6).</summary>
public static class CalculadoraCobranca
{
    /// <summary>Calcula bruto, desconto e final; o desconto só vale para <see cref="MeioPagamento.Dinheiro"/>.</summary>
    /// <param name="tarifa">Tarifa vigente (≥ 0).</param>
    /// <param name="meio">Meio de pagamento.</param>
    /// <param name="percentualDinheiro">Percentual configurado para dinheiro (0 a 100).</param>
    public static ValoresCobranca Calcular(decimal tarifa, MeioPagamento meio, decimal percentualDinheiro)
    {
        var percentual = meio == MeioPagamento.Dinheiro ? percentualDinheiro : 0m;
        var desconto = Math.Round(tarifa * percentual / 100m, 2, MidpointRounding.AwayFromZero);
        return new ValoresCobranca(tarifa, percentual, desconto, tarifa - desconto);
    }
}

/// <summary>Cobrança de um turno, com snapshot da tarifa e do desconto; nunca é excluída, apenas estornada (RF-28, RF-29, RN-11).</summary>
public sealed class Cobranca : AggregateRoot, IAuditavel
{
    /// <summary>Tamanho máximo da justificativa de estorno.</summary>
    public const int JustificativaMaxima = 500;

    /// <summary>Turno cobrado.</summary>
    public Guid TurnoId { get; private set; }

    /// <summary>Paciente do turno (desnormalizado para relatórios).</summary>
    public Guid PacienteId { get; private set; }

    /// <summary>Médico do turno.</summary>
    public Guid MedicoId { get; private set; }

    /// <summary>Tipo de atendimento do turno.</summary>
    public Guid TipoAtendimentoId { get; private set; }

    /// <summary>Meio de pagamento.</summary>
    public MeioPagamento MeioPagamento { get; private set; }

    /// <summary>Tarifa vigente no registro.</summary>
    public decimal ValorBruto { get; private set; }

    /// <summary>Percentual de desconto vigente no registro.</summary>
    public decimal PercentualDesconto { get; private set; }

    /// <summary>Desconto aplicado.</summary>
    public decimal Desconto { get; private set; }

    /// <summary>Valor cobrado.</summary>
    public decimal ValorFinal { get; private set; }

    /// <summary>Instante UTC do registro.</summary>
    public DateTimeOffset RegistradaEm { get; private set; }

    /// <summary>Funcionário que registrou.</summary>
    public Guid FuncionarioId { get; private set; }

    /// <summary>Indica estorno.</summary>
    public bool Estornada { get; private set; }

    /// <summary>Instante UTC do estorno.</summary>
    public DateTimeOffset? EstornadaEm { get; private set; }

    /// <summary>Usuário que estornou.</summary>
    public Guid? EstornadaPor { get; private set; }

    /// <summary>Justificativa obrigatória do estorno.</summary>
    public string? JustificativaEstorno { get; private set; }

    /// <summary>Fechamento de caixa que consolidou a cobrança.</summary>
    public Guid? FechamentoCaixaId { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private Cobranca() { }

    /// <summary>Registra a cobrança do turno com os valores calculados.</summary>
    /// <param name="turno">Turno cobrado (não cancelado).</param>
    /// <param name="meio">Meio de pagamento.</param>
    /// <param name="tarifa">Tarifa vigente do tipo do turno.</param>
    /// <param name="percentualDinheiro">Percentual de desconto configurado.</param>
    /// <param name="funcionarioId">Usuário da sessão.</param>
    /// <param name="agora">Instante atual (UTC).</param>
    /// <exception cref="DomainException"><c>cobranca.turno_cancelado</c> quando o turno está cancelado.</exception>
    public Cobranca(Turno turno, MeioPagamento meio, decimal tarifa, decimal percentualDinheiro, Guid funcionarioId, DateTimeOffset agora)
    {
        if (turno.Status == StatusTurno.Cancelado)
        {
            throw new DomainException("cobranca.turno_cancelado", "Turno cancelado não pode ser cobrado.");
        }

        (TurnoId, PacienteId, MedicoId, TipoAtendimentoId) = (turno.Id, turno.PacienteId, turno.MedicoId, turno.TipoAtendimentoId);
        var v = CalculadoraCobranca.Calcular(tarifa, meio, percentualDinheiro);
        (MeioPagamento, ValorBruto, PercentualDesconto, Desconto, ValorFinal) = (meio, v.ValorBruto, v.PercentualDesconto, v.Desconto, v.ValorFinal);
        (FuncionarioId, RegistradaEm) = (funcionarioId, agora.ToUniversalTime());
    }

    /// <summary>Estorna sem apagar; o turno volta a poder ser cobrado.</summary>
    /// <exception cref="DomainException"><c>cobranca.ja_estornada</c> quando já estornada.</exception>
    public void Estornar(string justificativa, Guid usuarioId, DateTimeOffset agora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(justificativa);
        if (Estornada)
        {
            throw new DomainException("cobranca.ja_estornada", "A cobrança já foi estornada.");
        }

        (Estornada, EstornadaEm, EstornadaPor, JustificativaEstorno) = (true, agora.ToUniversalTime(), usuarioId, justificativa.Trim());
    }

    /// <summary>Vincula a cobrança ao fechamento da data em que foi registrada.</summary>
    public void VincularAo(FechamentoCaixa fechamento) => FechamentoCaixaId = fechamento.Id;
}

/// <summary>Totais agregados de uma data local (TDD §8.7).</summary>
/// <param name="Dinheiro">Soma do valor final das cobranças em dinheiro registradas na data.</param>
/// <param name="Credito">Idem, crédito.</param>
/// <param name="Debito">Idem, débito.</param>
/// <param name="Descontos">Soma dos descontos das cobranças registradas na data.</param>
/// <param name="Estornos">Soma do valor final das cobranças estornadas na data.</param>
/// <param name="Quantidade">Cobranças registradas na data.</param>
public sealed record TotaisCaixa(decimal Dinheiro, decimal Credito, decimal Debito, decimal Descontos, decimal Estornos, int Quantidade)
{
    /// <summary>Soma as cobranças registradas na data (inclusive as estornadas depois) e recebe o total estornado na data.</summary>
    /// <param name="registradas">Cobranças registradas na data.</param>
    /// <param name="estornos">Soma do valor final das cobranças estornadas na data, de qualquer dia de registro.</param>
    public static TotaisCaixa De(IReadOnlyCollection<Cobranca> registradas, decimal estornos)
    {
        decimal Soma(MeioPagamento m) => registradas.Where(c => c.MeioPagamento == m).Sum(c => c.ValorFinal);
        return new(Soma(MeioPagamento.Dinheiro), Soma(MeioPagamento.Credito), Soma(MeioPagamento.Debito),
            registradas.Sum(c => c.Desconto), estornos, registradas.Count);
    }
}

/// <summary>Fechamento de caixa de uma data local; imutável, um por data (RF-30).</summary>
public sealed class FechamentoCaixa : AggregateRoot, IAuditavel
{
    /// <summary>Data local do fuso da clínica.</summary>
    public DateOnly Data { get; private set; }

    /// <summary>Total em dinheiro.</summary>
    public decimal TotalDinheiro { get; private set; }

    /// <summary>Total em crédito.</summary>
    public decimal TotalCredito { get; private set; }

    /// <summary>Total em débito.</summary>
    public decimal TotalDebito { get; private set; }

    /// <summary>Total de descontos.</summary>
    public decimal TotalDescontos { get; private set; }

    /// <summary>Total estornado na data.</summary>
    public decimal TotalEstornos { get; private set; }

    /// <summary>Dinheiro + crédito + débito − estornos (pode ser negativo).</summary>
    public decimal TotalGeral { get; private set; }

    /// <summary>Cobranças registradas na data.</summary>
    public int QuantidadeCobrancas { get; private set; }

    /// <summary>Funcionário que fechou.</summary>
    public Guid FuncionarioId { get; private set; }

    /// <summary>Instante UTC do fechamento.</summary>
    public DateTimeOffset FechadoEm { get; private set; }

    /// <summary>Construtor para o EF Core.</summary>
    private FechamentoCaixa() { }

    /// <summary>Fecha o caixa da data com os totais já agregados.</summary>
    public FechamentoCaixa(DateOnly data, TotaisCaixa t, Guid funcionarioId, DateTimeOffset agora)
    {
        (Data, TotalDinheiro, TotalCredito, TotalDebito, TotalDescontos, TotalEstornos, QuantidadeCobrancas) =
            (data, t.Dinheiro, t.Credito, t.Debito, t.Descontos, t.Estornos, t.Quantidade);
        TotalGeral = t.Dinheiro + t.Credito + t.Debito - t.Estornos;
        (FuncionarioId, FechadoEm) = (funcionarioId, agora.ToUniversalTime());
    }
}
