using Clinica.Application.Common;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Cobrancas;

/// <summary>Fechamento de caixa (API-41, API-42).</summary>
/// <param name="Data">Data local.</param>
/// <param name="TotalDinheiro">Total em dinheiro.</param>
/// <param name="TotalCredito">Total em crédito.</param>
/// <param name="TotalDebito">Total em débito.</param>
/// <param name="TotalDescontos">Total de descontos.</param>
/// <param name="TotalEstornos">Total estornado na data.</param>
/// <param name="TotalGeral">Meios menos estornos.</param>
/// <param name="QuantidadeCobrancas">Cobranças registradas na data.</param>
/// <param name="FuncionarioNome">Quem fechou.</param>
/// <param name="FechadoEm">Fechamento, no fuso da clínica.</param>
public sealed record FechamentoCaixaDto(
    DateOnly Data, decimal TotalDinheiro, decimal TotalCredito, decimal TotalDebito, decimal TotalDescontos, decimal TotalEstornos,
    decimal TotalGeral, int QuantidadeCobrancas, string FuncionarioNome, DateTimeOffset FechadoEm);

/// <summary>Persistência dos fechamentos; as alterações são gravadas pela transação do comando.</summary>
public interface ICaixa
{
    /// <summary>Bloqueia a data até o fim da transação (<c>pg_advisory_xact_lock</c>, D3).</summary>
    Task BloquearDataAsync(DateOnly data, CancellationToken ct);

    /// <summary>Indica se a data já foi fechada.</summary>
    Task<bool> FechadoAsync(DateOnly data, CancellationToken ct);

    /// <summary>Fechamento da data com o nome do funcionário (horário em UTC), ou nulo.</summary>
    Task<FechamentoCaixaDto?> ObterAsync(DateOnly data, CancellationToken ct);

    /// <summary>Marca o fechamento para inserção.</summary>
    void Adicionar(FechamentoCaixa fechamento);

    /// <summary>Nome do usuário interno.</summary>
    Task<string> NomeDoUsuarioAsync(Guid usuarioId, CancellationToken ct);
}

/// <summary>Bloqueio do dia compartilhado por registro e estorno.</summary>
public static class CaixaDoDia
{
    /// <summary>Bloqueia a data de hoje e recusa se o caixa já foi fechado (D3).</summary>
    /// <exception cref="DomainException"><c>caixa.fechado</c>.</exception>
    public static async Task ExigirAbertoAsync(ICaixa caixa, DateOnly hoje, CancellationToken ct)
    {
        await caixa.BloquearDataAsync(hoje, ct);
        if (await caixa.FechadoAsync(hoje, ct))
        {
            throw new DomainException("caixa.fechado", "O caixa de hoje já foi fechado; não é possível registrar nem estornar cobranças.");
        }
    }
}

/// <summary>API-41: fecha o caixa de uma data local.</summary>
/// <param name="Data">Data local, hoje ou anterior.</param>
public sealed record FecharCaixaCommand(DateOnly Data) : ICommand<FechamentoCaixaDto>;

/// <summary>Valida a data.</summary>
public sealed class FecharCaixaValidator : AbstractValidator<FecharCaixaCommand>
{
    /// <summary>Cria o validador.</summary>
    public FecharCaixaValidator() => RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Informe a data.");
}

/// <summary>Agrega, grava e vincula as cobranças da data sob o bloqueio da data (D3, D7).</summary>
public sealed class FecharCaixaHandler(ICaixa caixa, ICobrancas cobrancas, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<FecharCaixaCommand, FechamentoCaixaDto>
{
    /// <inheritdoc />
    public async Task<FechamentoCaixaDto> Handle(FecharCaixaCommand r, CancellationToken ct)
    {
        if (r.Data > relogio.Hoje)
        {
            throw new DomainException("caixa.data_futura", "Não é possível fechar o caixa de uma data futura.");
        }

        await caixa.BloquearDataAsync(r.Data, ct);
        if (await caixa.FechadoAsync(r.Data, ct))
        {
            throw new ConflitoException("caixa.ja_fechado", "O caixa desta data já foi fechado.");
        }

        var (de, ate) = DiaLocal.Intervalo(r.Data);
        var registradas = await cobrancas.RegistradasEmAsync(de, ate, ct);
        var funcionario = atual.Id ?? Guid.Empty;
        var f = new FechamentoCaixa(r.Data, TotaisCaixa.De(registradas, await cobrancas.TotalEstornadoEmAsync(de, ate, ct)), funcionario, relogio.AgoraUtc);
        caixa.Adicionar(f);
        foreach (var c in registradas)
        {
            c.VincularAo(f);
        }

        return new(
            f.Data, f.TotalDinheiro, f.TotalCredito, f.TotalDebito, f.TotalDescontos, f.TotalEstornos, f.TotalGeral, f.QuantidadeCobrancas,
            await caixa.NomeDoUsuarioAsync(funcionario, ct), RelogioClinica.ParaLocal(f.FechadoEm));
    }
}

/// <summary>API-42: consulta o fechamento de uma data.</summary>
/// <param name="Data">Data local.</param>
public sealed record ObterFechamentoQuery(DateOnly Data) : IQuery<FechamentoCaixaDto>;

/// <summary>Data sem fechamento responde 404.</summary>
public sealed class ObterFechamentoHandler(ICaixa caixa) : IRequestHandler<ObterFechamentoQuery, FechamentoCaixaDto>
{
    /// <inheritdoc />
    public async Task<FechamentoCaixaDto> Handle(ObterFechamentoQuery r, CancellationToken ct)
    {
        var f = await caixa.ObterAsync(r.Data, ct) ?? throw new NaoEncontradoException("Caixa não fechado nesta data.");
        return f with { FechadoEm = RelogioClinica.ParaLocal(f.FechadoEm) };
    }
}
