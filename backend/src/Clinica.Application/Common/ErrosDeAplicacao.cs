namespace Clinica.Application.Common;

/// <summary>Falha de autenticação; a API responde 401 com <see cref="Codigo"/>.</summary>
public sealed class NaoAutenticadoException(string codigo, string mensagem) : Exception(mensagem)
{
    /// <summary>Código estável do erro.</summary>
    public string Codigo { get; } = codigo;
}

/// <summary>Requisição sintaticamente válida, mas com credencial de uso único inválida (ex.: link vencido); a API responde 400 com <see cref="Codigo"/>.</summary>
public sealed class RequisicaoInvalidaException(string codigo, string mensagem) : Exception(mensagem)
{
    /// <summary>Código estável do erro.</summary>
    public string Codigo { get; } = codigo;
}

/// <summary>Ação negada a um usuário autenticado por regra de negócio; a API responde 403 com <see cref="Codigo"/>.</summary>
public sealed class ProibidoException(string codigo, string mensagem) : Exception(mensagem)
{
    /// <summary>Código estável do erro.</summary>
    public string Codigo { get; } = codigo;
}
