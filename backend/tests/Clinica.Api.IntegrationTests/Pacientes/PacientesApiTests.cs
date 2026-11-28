using System.Net;
using System.Text.Json;
using Clinica.Api.IntegrationTests.Cadastros;
using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Auditoria;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clinica.Api.IntegrationTests.Pacientes;

[TestClass]
public sealed class PacientesApiTests
{
    private const string Url = "/api/v1/pacientes";

    /// <summary>Gera um CPF fictício válido a partir de uma semente de 9 dígitos.</summary>
    private static string Cpf(int semente)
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

    private static object Corpo(string cpf, string email = "ana@exemplo.com", string nome = "Ana", string sobrenome = "Silva",
        string nascimento = "1990-05-10", string telefone = "(11) 98765-4321", uint? versao = null) => new
        {
            nome,
            sobrenome,
            sexo = "Mulher",
            dataNascimento = nascimento,
            cpf,
            email,
            telefone,
            telefoneFamiliar = "1133334444",
            obraSocial = "Plano X",
            bairro = "Centro",
            logradouro = "Rua A",
            numero = "10",
            complemento = "apto 2",
            versao,
        };

    private static async Task<JsonElement> CadastrarAsync(Cenario c, string cpf, string email = "ana@exemplo.com", string nome = "Ana", string sobrenome = "Silva")
    {
        var r = await c.Admin.PostAsync(Url, Corpo(cpf, email, nome, sobrenome));
        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await Navegador.JsonAsync(r);
    }

    [TestMethod]
    public async Task Cadastro_valido_grava_cpf_so_com_digitos_e_email_em_minusculas()
    {
        await using var c = await Cenario.IniciarAsync();
        var cpf = Cpf(123456789);

        var r = await c.Admin.PostAsync(Url, Corpo($"{cpf[..3]}.{cpf[3..6]}.{cpf[6..9]}-{cpf[9..]}", "Ana@Exemplo.COM"));

        r.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = await Navegador.JsonAsync(r);
        json.GetProperty("cpf").GetString().ShouldBe(cpf);
        json.GetProperty("email").GetString().ShouldBe("ana@exemplo.com");
        json.GetProperty("telefone").GetString().ShouldBe("11987654321");
        json.GetProperty("origemCadastro").GetString().ShouldBe("Recepcao");
        var gravado = await c.Fabrica.ComoDonoAsync(db => db.Pacientes.SingleAsync());
        gravado.Cpf.ShouldBe(cpf);
    }

    [TestMethod]
    public async Task Cpf_invalido_e_data_futura_respondem_400_por_campo()
    {
        await using var c = await Cenario.IniciarAsync();

        var cpf = await c.Admin.PostAsync(Url, Corpo("11111111111"));
        var data = await c.Admin.PostAsync(Url, Corpo(Cpf(1), nascimento: "2026-11-19")); // relógio fixo em 2026-11-18

        cpf.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(cpf)).GetProperty("errors").TryGetProperty("cpf", out _).ShouldBeTrue();
        data.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Navegador.JsonAsync(data)).GetProperty("errors").TryGetProperty("dataNascimento", out _).ShouldBeTrue();
    }

    [TestMethod]
    public async Task Cpf_duplicado_responde_409_com_o_paciente_existente()
    {
        await using var c = await Cenario.IniciarAsync();
        var existente = await CadastrarAsync(c, Cpf(1));

        var r = await c.Admin.PostAsync(Url, Corpo(Cpf(1), "outra@exemplo.com", "Beta"));

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var json = await Navegador.JsonAsync(r);
        json.GetProperty("code").GetString().ShouldBe("paciente.cpf_duplicado");
        json.GetProperty("existente").GetProperty("id").GetGuid().ShouldBe(existente.GetProperty("id").GetGuid());
        json.GetProperty("existente").GetProperty("nome").GetString().ShouldBe("Ana");
    }

    [TestMethod]
    public async Task Email_duplicado_com_outra_caixa_responde_409_e_telefone_compartilhado_e_aceito()
    {
        await using var c = await Cenario.IniciarAsync();
        await CadastrarAsync(c, Cpf(1), "ana@exemplo.com");

        var email = await c.Admin.PostAsync(Url, Corpo(Cpf(2), "ANA@exemplo.com"));
        var telefone = await c.Admin.PostAsync(Url, Corpo(Cpf(3), "filho@exemplo.com", "Bia"));

        email.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(email)).GetProperty("code").GetString().ShouldBe("paciente.email_duplicado");
        telefone.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [TestMethod]
    public async Task Cadastros_concorrentes_com_o_mesmo_cpf_criam_um_e_recusam_o_outro()
    {
        await using var c = await Cenario.IniciarAsync();
        var outro = c.Fabrica.NovoNavegador();
        (await outro.EntrarAsync(ApiFactory.EmailAdmin, ApiFactory.SenhaAdmin)).EnsureSuccessStatusCode();

        var respostas = await Task.WhenAll(
            c.Admin.PostAsync(Url, Corpo(Cpf(7), "um@exemplo.com")),
            outro.PostAsync(Url, Corpo(Cpf(7), "dois@exemplo.com")));

        respostas.Select(r => r.StatusCode).OrderBy(s => s).ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        var perdedora = respostas.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(perdedora)).GetProperty("code").GetString().ShouldBe("paciente.cpf_duplicado");
        (await c.Fabrica.ComoDonoAsync(db => db.Pacientes.CountAsync())).ShouldBe(1);
    }

    [TestMethod]
    public async Task Edicao_valida_e_auditada_e_a_versao_antiga_responde_409()
    {
        await using var c = await Cenario.IniciarAsync();
        var criado = await CadastrarAsync(c, Cpf(1));
        var id = criado.GetProperty("id").GetGuid();
        var versao = (await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}/{id}"))).GetProperty("versao").GetUInt32();

        var primeira = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", Corpo(Cpf(1), telefone: "11911112222", versao: versao));
        var segunda = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", Corpo(Cpf(1), telefone: "11933334444", versao: versao));

        primeira.StatusCode.ShouldBe(HttpStatusCode.OK);
        segunda.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(segunda)).GetProperty("code").GetString().ShouldBe("concorrencia.conflito");
        var registro = await c.Fabrica.ComoDonoAsync(db => db.Auditoria.SingleAsync(a => a.Entidade == "Paciente" && a.Acao == AcaoAuditoria.Alteracao));
        JsonElement.Parse(registro.DadosAntes!).GetProperty("telefone").GetString().ShouldBe("11987654321");
        JsonElement.Parse(registro.DadosDepois!).GetProperty("telefone").GetString().ShouldBe("11911112222");
    }

    [TestMethod]
    public async Task Edicao_com_cpf_de_outro_paciente_responde_409()
    {
        await using var c = await Cenario.IniciarAsync();
        await CadastrarAsync(c, Cpf(1), "a@exemplo.com");
        var outro = await CadastrarAsync(c, Cpf(2), "b@exemplo.com", "Beto");
        var id = outro.GetProperty("id").GetGuid();

        var r = await c.Admin.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", Corpo(Cpf(1), "b@exemplo.com", versao: 0));

        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Navegador.JsonAsync(r)).GetProperty("code").GetString().ShouldBe("paciente.cpf_duplicado");
    }

    [TestMethod]
    public async Task Recepcao_cadastra_e_medico_recebe_403_nas_escritas_mas_le_a_ficha()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await CadastrarAsync(c, Cpf(1))).GetProperty("id").GetGuid();
        var rec = await c.EntrarComoAsync("Recepcao");
        var med = await c.EntrarComoAsync("Medico");

        (await rec.PostAsync(Url, Corpo(Cpf(2), "b@exemplo.com"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await med.PostAsync(Url, Corpo(Cpf(3), "c@exemplo.com"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await med.EnviarAsync(HttpMethod.Put, $"{Url}/{id}", Corpo(Cpf(1), versao: 0))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await med.GetAsync($"{Url}/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Busca_por_nome_sem_diferenciar_caixa_por_cpf_com_e_sem_mascara_e_sem_resultados()
    {
        await using var c = await Cenario.IniciarAsync();
        var cpf = Cpf(1);
        await CadastrarAsync(c, cpf, "a@exemplo.com", "Ana", "Silva");
        await CadastrarAsync(c, Cpf(2), "b@exemplo.com", "Beto", "Anacleto");
        await CadastrarAsync(c, Cpf(3), "c@exemplo.com", "Carla", "Souza");

        var resp = await c.Admin.GetAsync($"{Url}?busca=ANA");
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var porNome = await Navegador.JsonAsync(resp);
        var porCpf = await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?busca={cpf[..3]}.{cpf[3..6]}.{cpf[6..9]}-{cpf[9..]}"));
        var porCpfPuro = await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?busca={cpf}"));
        var vazio = await Navegador.JsonAsync(await c.Admin.GetAsync($"{Url}?busca=zzz"));
        var todos = await Navegador.JsonAsync(await c.Admin.GetAsync(Url));

        porNome.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("nome").GetString()).ShouldBe(["Ana", "Beto"]); // nome e sobrenome, ordenados
        porCpf.GetProperty("totalItems").GetInt32().ShouldBe(1);
        porCpfPuro.GetProperty("items")[0].GetProperty("nome").GetString().ShouldBe("Ana");
        vazio.GetProperty("items").GetArrayLength().ShouldBe(0);
        vazio.GetProperty("totalItems").GetInt32().ShouldBe(0);
        todos.GetProperty("totalItems").GetInt32().ShouldBe(3);
    }

    [TestMethod]
    public async Task Busca_limita_a_pagina_a_100_e_exige_tamanho_minimo_do_termo()
    {
        await using var c = await Cenario.IniciarAsync();

        (await c.Admin.GetAsync($"{Url}?pageSize=100")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.Admin.GetAsync($"{Url}?pageSize=101")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.Admin.GetAsync($"{Url}?busca=a")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.Admin.GetAsync($"{Url}?busca=12")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Ficha_tem_idade_36_nao_expoe_campos_clinicos_e_audita_a_leitura()
    {
        await using var c = await Cenario.IniciarAsync();
        var id = (await CadastrarAsync(c, Cpf(1))).GetProperty("id").GetGuid();
        var rec = await c.EntrarComoAsync("Recepcao");

        var r = await rec.GetAsync($"{Url}/{id}");

        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await Navegador.JsonAsync(r);
        json.GetProperty("idade").GetInt32().ShouldBe(36);
        json.GetProperty("proximoControle").ValueKind.ShouldBe(JsonValueKind.Null);
        json.EnumerateObject().Select(p => p.Name).ShouldBe([
            "id", "nome", "sobrenome", "sexo", "dataNascimento", "idade", "cpf", "email", "telefone", "telefoneFamiliar", "obraSocial",
            "bairro", "logradouro", "numero", "complemento", "origemCadastro", "proximoControle", "versao"]);
        var leitura = await c.Fabrica.ComoDonoAsync(db => db.Auditoria.SingleAsync(a => a.Acao == AcaoAuditoria.Leitura && a.Entidade == "Paciente"));
        leitura.PacienteId.ShouldBe(id);
        leitura.UsuarioId.ShouldNotBeNull();
    }

    [TestMethod]
    public async Task Ficha_de_paciente_inexistente_responde_404_sem_auditar_e_perfil_paciente_recebe_403()
    {
        await using var c = await Cenario.IniciarAsync();
        await c.CriarUsuarioAsync("Paciente", "pac@clinica.test");
        var portal = c.Fabrica.NovoNavegador();
        (await portal.EntrarAsync("pac@clinica.test", Cenario.Senha)).EnsureSuccessStatusCode();

        (await c.Admin.GetAsync($"{Url}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await portal.GetAsync($"{Url}/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await portal.GetAsync(Url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await c.Fabrica.ComoDonoAsync(db => db.Auditoria.CountAsync(a => a.Acao == AcaoAuditoria.Leitura))).ShouldBe(0);
    }

    [TestMethod]
    public async Task Logs_nao_registram_cpf_email_nem_termo_de_busca()
    {
        await using var c = await Cenario.IniciarAsync();
        var cpf = Cpf(5);
        const string email = "privado.paciente@exemplo.com";

        var id = (await CadastrarAsync(c, cpf, email, "Zelia", "Pimenteira")).GetProperty("id").GetGuid();
        (await c.Admin.PostAsync(Url, Corpo(cpf, "outro@exemplo.com"))).Dispose(); // 409
        (await c.Admin.GetAsync($"{Url}?busca=Pimenteira")).Dispose();
        (await c.Admin.GetAsync($"{Url}?busca={cpf}")).Dispose();
        (await c.Admin.GetAsync($"{Url}/{id}")).Dispose();

        var logs = c.Fabrica.Logs.Linhas;
        logs.ShouldContain(l => l.Contains("/api/v1/pacientes"));
        logs.ShouldNotContain(l => l.Contains(cpf) || l.Contains(email) || l.Contains("Pimenteira") || l.Contains("privado.paciente"));
    }
}

[TestClass]
public sealed class PacientesPersistenciaTests
{
    private static string Sql(string cpf, string email, string nome = "Ana") =>
        $"insert into clinica.pacientes (id, nome, sobrenome, sexo, data_nascimento, cpf, email, telefone, bairro, logradouro, numero, origem_cadastro) " +
        $"values (gen_random_uuid(), '{nome}', 'Silva', 'Mulher', '1990-05-10', '{cpf}', '{email}', '11987654321', 'C', 'R', '1', 'Recepcao')";

    [TestMethod]
    public async Task Indices_unicos_rejeitam_cpf_e_email_duplicados_e_checks_rejeitam_valores_invalidos()
    {
        var banco = await Ambiente.NovoBancoAsync();
        await using var c = new NpgsqlConnection(Ambiente.ConexaoDono(banco));
        await c.OpenAsync();
        async Task<string> Falha(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, c);
            return (await Should.ThrowAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState!;
        }

        await using (var ok = new NpgsqlCommand(Sql("12345678909", "a@x.com"), c))
        {
            (await ok.ExecuteNonQueryAsync()).ShouldBe(1);
        }

        (await Falha(Sql("12345678909", "b@x.com"))).ShouldBe("23505");
        (await Falha(Sql("98765432100", "a@x.com"))).ShouldBe("23505");
        (await Falha(Sql("98765432100", "c@x.com").Replace("'Mulher'", "'Outro'"))).ShouldBe("23514");
        (await Falha(Sql("98765432100", "d@x.com").Replace("'Recepcao')", "'Outra')"))).ShouldBe("23514");
    }

    [TestMethod]
    public async Task Busca_por_prefixo_de_nome_usa_o_indice_ix_pacientes_nome()
    {
        var banco = await Ambiente.NovoBancoAsync();
        await using var c = new NpgsqlConnection(Ambiente.ConexaoDono(banco));
        await c.OpenAsync();
        for (var i = 0; i < 50; i++)
        {
            await using var ins = new NpgsqlCommand(Sql($"{i:D11}", $"p{i}@x.com", $"Nome{i}"), c);
            await ins.ExecuteNonQueryAsync();
        }

        // Com poucas linhas o planejador prefere varredura sequencial; desligá-la prova que o índice atende ao LIKE de prefixo.
        await using (var cfg = new NpgsqlCommand("analyze clinica.pacientes; set enable_seqscan = off", c))
        {
            await cfg.ExecuteNonQueryAsync();
        }

        await using var plano = new NpgsqlCommand("explain select id from clinica.pacientes where lower(nome) like 'nome1%'", c);
        var linhas = new List<string>();
        await using (var leitor = await plano.ExecuteReaderAsync())
        {
            while (await leitor.ReadAsync())
            {
                linhas.Add(leitor.GetString(0));
            }
        }

        string.Join('\n', linhas).ShouldContain("ix_pacientes_nome");
    }
}
