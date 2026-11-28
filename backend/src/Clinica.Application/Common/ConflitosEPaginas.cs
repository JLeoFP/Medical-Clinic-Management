namespace Clinica.Application.Common;

/// <summary>Conflito com o estado atual (duplicidade ou versão desatualizada); a API responde 409 com <see cref="Codigo"/>.</summary>
public sealed class ConflitoException(string codigo, string mensagem) : Exception(mensagem)
{
    /// <summary>Código estável do erro.</summary>
    public string Codigo { get; } = codigo;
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
