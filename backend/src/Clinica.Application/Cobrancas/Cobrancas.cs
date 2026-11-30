using Clinica.Application.Agenda;
using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Domain.Agenda;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Cobrancas;

/// <summary>Cobrança na consulta do dia (API-50) e na resposta do estorno (API-40).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="TurnoId">Turno cobrado.</param>
/// <param name="PacienteNome">Nome completo do paciente.</param>
/// <param name="MedicoNome">Nome do médico.</param>
/// <param name="TipoAtendimentoNome">Nome do tipo de atendimento.</param>
/// <param name="MeioPagamento">Credito, Debito ou Dinheiro.</param>
/// <param name="ValorBruto">Tarifa no registro.</param>
/// <param name="PercentualDesconto">Percentual aplicado.</param>
/// <param name="Desconto">Desconto.</param>
/// <param name="ValorFinal">Valor cobrado.</param>
/// <param name="RegistradaEm">Registro, no fuso da clínica.</param>
/// <param name="FuncionarioNome">Quem registrou.</param>
/// <param name="Estornada">Indica estorno.</param>
/// <param name="EstornadaEm">Estorno, no fuso da clínica.</param>
/// <param name="EstornadaPorNome">Quem estornou.</param>
/// <param name="JustificativaEstorno">Justificativa do estorno.</param>
public sealed record CobrancaDto(
    Guid Id, Guid TurnoId, string PacienteNome, string MedicoNome, string TipoAtendimentoNome, string MeioPagamento,
    decimal ValorBruto, decimal PercentualDesconto, decimal Desconto, decimal ValorFinal, DateTimeOffset RegistradaEm, string FuncionarioNome,
    bool Estornada, DateTimeOffset? EstornadaEm, string? EstornadaPorNome, string? JustificativaEstorno);

/// <summary>Resposta do registro (API-39).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="ValorBruto">Tarifa no registro.</param>
/// <param name="PercentualDesconto">Percentual aplicado.</param>
/// <param name="Desconto">Desconto.</param>
/// <param name="ValorFinal">Valor cobrado.</param>
/// <param name="RegistradaEm">Registro, em UTC.</param>
public sealed record CobrancaRegistradaDto(Guid Id, decimal ValorBruto, decimal PercentualDesconto, decimal Desconto, decimal ValorFinal, DateTimeOffset RegistradaEm);

/// <summary>Persistência de cobranças; as alterações são gravadas pela transação do comando. Não há exclusão (RN-11).</summary>
public interface ICobrancas
{
    /// <summary>Obtém a cobrança rastreada.</summary>
    Task<Cobranca?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Marca a cobrança para inserção.</summary>
    void Adicionar(Cobranca cobranca);

    /// <summary>Indica se o turno tem cobrança não estornada.</summary>
    Task<bool> ExisteAtivaAsync(Guid turnoId, CancellationToken ct);

    /// <summary>Cobranças rastreadas registradas em <c>[de, ate)</c> (UTC).</summary>
    Task<IReadOnlyList<Cobranca>> RegistradasEmAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct);

    /// <summary>Soma do valor final das cobranças estornadas em <c>[de, ate)</c> (UTC).</summary>
    Task<decimal> TotalEstornadoEmAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct);

    /// <summary>Cobranças registradas em <c>[de, ate)</c> com nomes (horários em UTC), ordenadas pelo registro.</summary>
    Task<IReadOnlyList<CobrancaDto>> ListarAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct);

    /// <summary>Cobranças dos turnos com início em <c>[de, ate)</c> (UTC), qualquer que seja o dia do registro, como em <see cref="ListarAsync"/>.</summary>
    Task<IReadOnlyList<CobrancaDto>> ListarDosTurnosAsync(DateTimeOffset de, DateTimeOffset ate, CancellationToken ct);
}

/// <summary>Limites do dia local da clínica e conversão de horários das respostas.</summary>
internal static class DiaLocal
{
    /// <summary>Intervalo UTC <c>[início, fim)</c> da data local (D6).</summary>
    public static (DateTimeOffset De, DateTimeOffset Ate) Intervalo(DateOnly data) =>
        (RelogioClinica.ParaUtc(data.ToDateTime(TimeOnly.MinValue)), RelogioClinica.ParaUtc(data.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    public static CobrancaDto ParaLocal(CobrancaDto c) => c with
    {
        RegistradaEm = RelogioClinica.ParaLocal(c.RegistradaEm),
        EstornadaEm = c.EstornadaEm is { } e ? RelogioClinica.ParaLocal(e) : null,
    };
}

/// <summary>Valida o meio de pagamento recebido como texto.</summary>
internal static class Meio
{
    public static bool Valido(string? meio) => meio is not null && Enum.GetNames<MeioPagamento>().Contains(meio);

    public const string Mensagem = "Meio de pagamento inválido (Credito, Debito ou Dinheiro).";
}

/// <summary>API-38: prévia da cobrança, sem gravar.</summary>
/// <param name="TurnoId">Turno.</param>
/// <param name="MeioPagamento">Credito, Debito ou Dinheiro.</param>
public sealed record PreviaCobrancaQuery(Guid TurnoId, string? MeioPagamento) : IQuery<ValoresCobranca>;

/// <summary>Valida a prévia.</summary>
public sealed class PreviaCobrancaValidator : AbstractValidator<PreviaCobrancaQuery>
{
    /// <summary>Cria o validador.</summary>
    public PreviaCobrancaValidator()
    {
        RuleFor(x => x.TurnoId).NotEmpty();
        RuleFor(x => x.MeioPagamento).Must(Meio.Valido).WithMessage(Meio.Mensagem);
    }
}

/// <summary>Calcula com a tarifa vigente do tipo do turno e o percentual configurado.</summary>
public sealed class PreviaCobrancaHandler(ITurnos turnos, ITiposAtendimento tipos, IParametros parametros)
    : IRequestHandler<PreviaCobrancaQuery, ValoresCobranca>
{
    /// <inheritdoc />
    public async Task<ValoresCobranca> Handle(PreviaCobrancaQuery r, CancellationToken ct)
    {
        var turno = await turnos.ObterAsync(r.TurnoId, ct) ?? throw new NaoEncontradoException("Turno não encontrado.");
        var tipo = await tipos.ObterAsync(turno.TipoAtendimentoId, ct) ?? throw new NaoEncontradoException("Tipo de atendimento não encontrado.");
        return CalculadoraCobranca.Calcular(tipo.TarifaVigente, Enum.Parse<MeioPagamento>(r.MeioPagamento!), (await parametros.ObterAsync(ct)).DescontoDinheiroPercentual);
    }
}

/// <summary>API-39: registra a cobrança de um turno.</summary>
/// <param name="TurnoId">Turno.</param>
/// <param name="MeioPagamento">Credito, Debito ou Dinheiro.</param>
public sealed record RegistrarCobrancaCommand(Guid TurnoId, string? MeioPagamento) : ICommand<CobrancaRegistradaDto>;

/// <summary>Valida o registro.</summary>
public sealed class RegistrarCobrancaValidator : AbstractValidator<RegistrarCobrancaCommand>
{
    /// <summary>Cria o validador.</summary>
    public RegistrarCobrancaValidator()
    {
        RuleFor(x => x.TurnoId).NotEmpty();
        RuleFor(x => x.MeioPagamento).Must(Meio.Valido).WithMessage(Meio.Mensagem);
    }
}

/// <summary>
/// Serializa pela data de hoje (fechamento concorrente) e pelo turno (cancelamento concorrente) antes de ler (D3, D4);
/// o índice parcial é a garantia final de uma cobrança ativa por turno (D5).
/// </summary>
public sealed class RegistrarCobrancaHandler(
    ITurnos turnos, ITiposAtendimento tipos, IParametros parametros, ICobrancas cobrancas, ICaixa caixa, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<RegistrarCobrancaCommand, CobrancaRegistradaDto>
{
    /// <inheritdoc />
    public async Task<CobrancaRegistradaDto> Handle(RegistrarCobrancaCommand r, CancellationToken ct)
    {
        await CaixaDoDia.ExigirAbertoAsync(caixa, relogio.Hoje, ct);
        await turnos.BloquearAsync(r.TurnoId, ct);
        var turno = await turnos.ObterAsync(r.TurnoId, ct) ?? throw new NaoEncontradoException("Turno não encontrado.");
        var tipo = await tipos.ObterAsync(turno.TipoAtendimentoId, ct) ?? throw new NaoEncontradoException("Tipo de atendimento não encontrado.");
        if (turno.Status != StatusTurno.Cancelado && await cobrancas.ExisteAtivaAsync(turno.Id, ct))
        {
            throw new ConflitoException("cobranca.turno_ja_cobrado", "Este turno já tem uma cobrança ativa.");
        }

        var c = new Cobranca(
            turno, Enum.Parse<MeioPagamento>(r.MeioPagamento!), tipo.TarifaVigente, (await parametros.ObterAsync(ct)).DescontoDinheiroPercentual,
            atual.Id ?? Guid.Empty, relogio.AgoraUtc);
        cobrancas.Adicionar(c);
        return new(c.Id, c.ValorBruto, c.PercentualDesconto, c.Desconto, c.ValorFinal, c.RegistradaEm);
    }
}

/// <summary>
/// API-50, inclusive estornadas: com <paramref name="Data"/>, as cobranças registradas na data local (conferência do caixa);
/// com <paramref name="TurnosDaData"/>, as cobranças dos turnos que acontecem na data, qualquer que seja o dia do pagamento
/// (um pagamento antecipado fica "Cobrado" no dia do turno e continua no caixa do dia em que foi registrado). Informe só um.
/// </summary>
/// <param name="Data">Data local de registro.</param>
/// <param name="TurnosDaData">Data local dos turnos.</param>
public sealed record ListarCobrancasQuery(DateOnly? Data, DateOnly? TurnosDaData) : IQuery<IReadOnlyList<CobrancaDto>>;

/// <summary>Exige exatamente um dos filtros.</summary>
public sealed class ListarCobrancasValidator : AbstractValidator<ListarCobrancasQuery>
{
    /// <summary>Cria o validador.</summary>
    public ListarCobrancasValidator() =>
        RuleFor(x => x).Must(x => x.Data.HasValue != x.TurnosDaData.HasValue).WithMessage("Informe data ou turnosDaData.").OverridePropertyName("data");
}

/// <summary>Converte a data em intervalo UTC e os horários para o fuso da clínica.</summary>
public sealed class ListarCobrancasHandler(ICobrancas cobrancas) : IRequestHandler<ListarCobrancasQuery, IReadOnlyList<CobrancaDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<CobrancaDto>> Handle(ListarCobrancasQuery r, CancellationToken ct)
    {
        var (de, ate) = DiaLocal.Intervalo(r.Data ?? r.TurnosDaData!.Value);
        var lista = r.Data.HasValue ? await cobrancas.ListarAsync(de, ate, ct) : await cobrancas.ListarDosTurnosAsync(de, ate, ct);
        return [.. lista.Select(DiaLocal.ParaLocal)];
    }
}

/// <summary>API-40: estorna uma cobrança com justificativa.</summary>
/// <param name="Id">Cobrança (vem da rota).</param>
/// <param name="Justificativa">Obrigatória, até 500 caracteres.</param>
public sealed record EstornarCobrancaCommand(Guid Id, string? Justificativa) : ICommand<CobrancaEstornadaDto>;

/// <summary>Resposta do estorno (API-40); a lista do dia (API-50) traz os nomes.</summary>
/// <param name="Id">Cobrança.</param>
/// <param name="Estornada">Sempre verdadeiro.</param>
/// <param name="EstornadaEm">Estorno, no fuso da clínica.</param>
/// <param name="JustificativaEstorno">Justificativa gravada.</param>
public sealed record CobrancaEstornadaDto(Guid Id, bool Estornada, DateTimeOffset EstornadaEm, string JustificativaEstorno);

/// <summary>Valida a justificativa.</summary>
public sealed class EstornarCobrancaValidator : AbstractValidator<EstornarCobrancaCommand>
{
    /// <summary>Cria o validador.</summary>
    public EstornarCobrancaValidator() =>
        RuleFor(x => x.Justificativa).NotEmpty().WithMessage("Informe a justificativa do estorno.").MaximumLength(Cobranca.JustificativaMaxima);
}

/// <summary>Estorna sem apagar; entra no caixa do dia do estorno, que precisa estar aberto.</summary>
public sealed class EstornarCobrancaHandler(ICobrancas cobrancas, ICaixa caixa, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<EstornarCobrancaCommand, CobrancaEstornadaDto>
{
    /// <inheritdoc />
    public async Task<CobrancaEstornadaDto> Handle(EstornarCobrancaCommand r, CancellationToken ct)
    {
        await CaixaDoDia.ExigirAbertoAsync(caixa, relogio.Hoje, ct);
        var c = await cobrancas.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Cobrança não encontrada.");
        c.Estornar(r.Justificativa!, atual.Id ?? Guid.Empty, relogio.AgoraUtc);
        return new(c.Id, true, RelogioClinica.ParaLocal(c.EstornadaEm!.Value), c.JustificativaEstorno!);
    }
}

/// <summary>Regra do RF-29 compartilhada pelos cancelamentos de turno (API-32 e API-36).</summary>
public static class TurnoPago
{
    /// <summary>Recusa cancelar turno com cobrança ativa; chame com a linha do turno já bloqueada (D4).</summary>
    /// <exception cref="DomainException"><c>turno.possui_cobranca</c>.</exception>
    public static async Task ExigirSemCobrancaAsync(ICobrancas cobrancas, Guid turnoId, CancellationToken ct)
    {
        if (await cobrancas.ExisteAtivaAsync(turnoId, ct))
        {
            throw new DomainException(
                "turno.possui_cobranca", "O turno já foi pago. Entre em contato com a clínica para estornar a cobrança antes de cancelar.");
        }
    }
}
