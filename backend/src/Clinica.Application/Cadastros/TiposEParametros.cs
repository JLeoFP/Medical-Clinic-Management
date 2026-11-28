using Clinica.Application.Common;
using Clinica.Domain.Cadastros;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Cadastros;

/// <summary>Tipo de atendimento com a tarifa vigente (API-37).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nome">Nome único.</param>
/// <param name="TarifaVigente">Tarifa vigente (≥ 0).</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão para controle de concorrência (<c>xmin</c>).</param>
public sealed record TipoAtendimentoDto(Guid Id, string Nome, decimal TarifaVigente, bool Ativo, uint Versao)
{
    internal static TipoAtendimentoDto De(TipoAtendimento t) => new(t.Id, t.Nome, t.TarifaVigente, t.Ativo, t.Versao);
}

/// <summary>Persistência de tipos de atendimento; as alterações são gravadas pela transação do comando.</summary>
public interface ITiposAtendimento
{
    /// <summary>Lista por nome; inativos só quando pedido.</summary>
    Task<IReadOnlyList<TipoAtendimento>> ListarAsync(bool incluirInativos, CancellationToken ct);

    /// <summary>Obtém o tipo rastreado.</summary>
    Task<TipoAtendimento?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Marca o tipo para inserção.</summary>
    void Adicionar(TipoAtendimento tipo);

    /// <summary>Indica se o nome pertence a outro tipo.</summary>
    Task<bool> NomeEmUsoAsync(string nome, Guid? excetoId, CancellationToken ct);

    /// <summary>Informa a versão lida pelo cliente; a gravação falha com 409 se ela mudou.</summary>
    void InformarVersao(TipoAtendimento tipo, uint versao);
}

/// <summary>API-37 GET: lista tipos de atendimento.</summary>
/// <param name="IncluirInativos">Inativos só são devolvidos ao Administrador.</param>
public sealed record ListarTiposAtendimentoQuery(bool IncluirInativos) : IQuery<IReadOnlyList<TipoAtendimentoDto>>;

/// <summary>Executa a listagem.</summary>
public sealed class ListarTiposAtendimentoHandler(ITiposAtendimento tipos, IUsuarioAtual atual)
    : IRequestHandler<ListarTiposAtendimentoQuery, IReadOnlyList<TipoAtendimentoDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TipoAtendimentoDto>> Handle(ListarTiposAtendimentoQuery r, CancellationToken ct) =>
        [.. (await tipos.ListarAsync(r.IncluirInativos && atual.Perfil == "Administrador", ct)).Select(TipoAtendimentoDto.De)];
}

/// <summary>API-37 POST: cria tipo de atendimento.</summary>
/// <param name="Nome">Nome único.</param>
/// <param name="TarifaVigente">Tarifa (≥ 0).</param>
public sealed record CriarTipoAtendimentoCommand(string Nome, decimal TarifaVigente) : ICommand<TipoAtendimentoDto>;

/// <summary>Valida a criação.</summary>
public sealed class CriarTipoAtendimentoValidator : AbstractValidator<CriarTipoAtendimentoCommand>
{
    /// <summary>Cria o validador.</summary>
    public CriarTipoAtendimentoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(80);
        RuleFor(x => x.TarifaVigente).GreaterThanOrEqualTo(0).PrecisionScale(10, 2, ignoreTrailingZeros: true);
    }
}

/// <summary>Cria o tipo se o nome é inédito.</summary>
public sealed class CriarTipoAtendimentoHandler(ITiposAtendimento tipos) : IRequestHandler<CriarTipoAtendimentoCommand, TipoAtendimentoDto>
{
    /// <inheritdoc />
    public async Task<TipoAtendimentoDto> Handle(CriarTipoAtendimentoCommand r, CancellationToken ct)
    {
        var nome = r.Nome.Trim();
        if (await tipos.NomeEmUsoAsync(nome, null, ct))
        {
            throw new ConflitoException("tipo_atendimento.nome_duplicado", "Já existe um tipo de atendimento com esse nome.");
        }

        var tipo = new TipoAtendimento(nome, r.TarifaVigente);
        tipos.Adicionar(tipo);
        return TipoAtendimentoDto.De(tipo);
    }
}

/// <summary>API-37 PUT: edita tipo de atendimento (nome, tarifa, situação).</summary>
/// <param name="Id">Tipo editado.</param>
/// <param name="Nome">Nome único.</param>
/// <param name="TarifaVigente">Tarifa (≥ 0).</param>
/// <param name="Ativo">Situação.</param>
/// <param name="Versao">Versão lida pelo cliente.</param>
public sealed record EditarTipoAtendimentoCommand(Guid Id, string Nome, decimal TarifaVigente, bool Ativo, uint Versao) : ICommand<TipoAtendimentoDto>;

/// <summary>Valida a edição.</summary>
public sealed class EditarTipoAtendimentoValidator : AbstractValidator<EditarTipoAtendimentoCommand>
{
    /// <summary>Cria o validador.</summary>
    public EditarTipoAtendimentoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(80);
        RuleFor(x => x.TarifaVigente).GreaterThanOrEqualTo(0).PrecisionScale(10, 2, ignoreTrailingZeros: true);
    }
}

/// <summary>Aplica a edição com controle de versão; a alteração de tarifa é auditada pelo interceptor.</summary>
public sealed class EditarTipoAtendimentoHandler(ITiposAtendimento tipos) : IRequestHandler<EditarTipoAtendimentoCommand, TipoAtendimentoDto>
{
    /// <inheritdoc />
    public async Task<TipoAtendimentoDto> Handle(EditarTipoAtendimentoCommand r, CancellationToken ct)
    {
        var tipo = await tipos.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Tipo de atendimento não encontrado.");
        var nome = r.Nome.Trim();
        if (await tipos.NomeEmUsoAsync(nome, r.Id, ct))
        {
            throw new ConflitoException("tipo_atendimento.nome_duplicado", "Já existe um tipo de atendimento com esse nome.");
        }

        tipos.InformarVersao(tipo, r.Versao);
        tipo.Atualizar(nome, r.TarifaVigente, r.Ativo);
        return TipoAtendimentoDto.De(tipo);
    }
}

/// <summary>Parâmetros da clínica com tipos e faixas válidas (API-45).</summary>
/// <param name="JanelaAgendaMeses">Janela da agenda, de 1 a 12 meses.</param>
/// <param name="DescontoDinheiroPercentual">Desconto para pagamento em dinheiro, de 0 a 100 %.</param>
/// <param name="AntecedenciaCancelamentoHoras">Antecedência mínima de cancelamento, de 0 a 168 horas.</param>
public sealed record ParametrosClinica(int JanelaAgendaMeses, decimal DescontoDinheiroPercentual, int AntecedenciaCancelamentoHoras);

/// <summary>Leitura com cache e gravação de parâmetros (DT-16); reutilizada pelas próximas changes.</summary>
public interface IParametros
{
    /// <summary>Valores vigentes (em cache até a próxima alteração).</summary>
    Task<ParametrosClinica> ObterAsync(CancellationToken ct);

    /// <summary>Marca os valores para gravação e invalida o cache.</summary>
    Task AlterarAsync(ParametrosClinica valores, CancellationToken ct);
}

/// <summary>API-45 GET: consulta os parâmetros.</summary>
public sealed record ObterParametrosQuery : IQuery<ParametrosClinica>;

/// <summary>Lê os parâmetros pela porta com cache.</summary>
public sealed class ObterParametrosHandler(IParametros parametros) : IRequestHandler<ObterParametrosQuery, ParametrosClinica>
{
    /// <inheritdoc />
    public Task<ParametrosClinica> Handle(ObterParametrosQuery request, CancellationToken ct) => parametros.ObterAsync(ct);
}

/// <summary>API-45 PUT: altera os parâmetros.</summary>
/// <param name="Valores">Novos valores.</param>
public sealed record AlterarParametrosCommand(ParametrosClinica Valores) : ICommand<ParametrosClinica>;

/// <summary>Valida as faixas de cada parâmetro.</summary>
public sealed class AlterarParametrosValidator : AbstractValidator<AlterarParametrosCommand>
{
    /// <summary>Cria o validador.</summary>
    public AlterarParametrosValidator()
    {
        RuleFor(x => x.Valores.JanelaAgendaMeses).InclusiveBetween(1, 12).OverridePropertyName("janelaAgendaMeses");
        RuleFor(x => x.Valores.DescontoDinheiroPercentual).InclusiveBetween(0, 100).OverridePropertyName("descontoDinheiroPercentual");
        RuleFor(x => x.Valores.AntecedenciaCancelamentoHoras).InclusiveBetween(0, 168).OverridePropertyName("antecedenciaCancelamentoHoras");
    }
}

/// <summary>Grava os parâmetros; a auditoria com antes/depois vem do interceptor.</summary>
public sealed class AlterarParametrosHandler(IParametros parametros) : IRequestHandler<AlterarParametrosCommand, ParametrosClinica>
{
    /// <inheritdoc />
    public async Task<ParametrosClinica> Handle(AlterarParametrosCommand r, CancellationToken ct)
    {
        await parametros.AlterarAsync(r.Valores, ct);
        return r.Valores;
    }
}
