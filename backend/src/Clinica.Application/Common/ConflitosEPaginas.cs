namespace Clinica.Application.Common;

/// <summary>Conflito com o estado atual (duplicidade ou versão desatualizada); a API responde 409 com <see cref="Codigo"/>.</summary>
/// <param name="codigo">Código estável do erro.</param>
/// <param name="mensagem">Mensagem em pt-BR, sem dados pessoais.</param>
/// <param name="dados">Dados extras devolvidos ao cliente na propriedade <c>existente</c> do ProblemDetails (uso interno).</param>
public sealed class ConflitoException(string codigo, string mensagem, object? dados = null) : Exception(mensagem)
{
    /// <summary>Código estável do erro.</summary>
    public string Codigo { get; } = codigo;

    /// <summary>Dados do registro em conflito, quando úteis ao cliente.</summary>
    public object? Dados { get; } = dados;
}

/// <summary>Recurso inexistente; a API responde 404.</summary>
public sealed class NaoEncontradoException(string mensagem) : Exception(mensagem);

/// <summary>Página de resultados (DT-39).</summary>
/// <param name="Items">Itens da página.</param>
/// <param name="Page">Página, começando em 1.</param>
/// <param name="PageSize">Tamanho da página.</param>
/// <param name="TotalItems">Total de itens na consulta.</param>
/// <typeparam name="T">Tipo do item.</typeparam>
public sealed record PaginaDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems);
