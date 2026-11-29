namespace Clinica.Api.IntegrationTests.Infra;

/// <summary>Dados fictícios válidos para os testes.</summary>
public static class Dados
{
    /// <summary>CPF fictício com dígitos verificadores válidos a partir de uma semente de 9 dígitos.</summary>
    public static string Cpf(int semente)
    {
        var d = semente.ToString("D9").Select(c => c - '0').ToList();
        foreach (var peso in new[] { 10, 11 })
        {
            var soma = d.Select((v, i) => v * (peso - i)).Sum();
            var resto = soma * 10 % 11;
            d.Add(resto == 10 ? 0 : resto);
        }

        return string.Concat(d);
    }

    /// <summary>Corpo de cadastro de paciente (RF-01) aceito por API-12.</summary>
    public static object Paciente(string cpf, string email, string nome = "Ana", string sobrenome = "Souza", uint? versao = null) => new
    {
        versao,
        nome,
        sobrenome,
        sexo = "Mulher",
        dataNascimento = "1990-05-10",
        cpf,
        email,
        telefone = "11987654321",
        telefoneFamiliar = "1133334444",
        obraSocial = "Plano X",
        bairro = "Centro",
        logradouro = "Rua A",
        numero = "10",
        complemento = "apto 2",
    };
}
