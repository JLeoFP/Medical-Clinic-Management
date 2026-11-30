using Clinica.Api.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Clinica.Api.IntegrationTests.Persistencia;

[TestClass]
public sealed class PersistenciaTests
{
    private static async Task<T> EscalarAsync<T>(string conexao, string sql)
    {
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, c);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    [TestMethod]
    public async Task Migration_em_banco_vazio_cria_tabelas_perfis_e_parametros()
    {
        var banco = await Ambiente.NovoBancoVazioAsync();
        await using (var db = new Infrastructure.Persistence.ClinicaDbContext(
            new DbContextOptionsBuilder<Infrastructure.Persistence.ClinicaDbContext>().UseNpgsql(Ambiente.ConexaoDono(banco)).Options))
        {
            await db.Database.MigrateAsync();
        }

        var dono = Ambiente.ConexaoDono(banco);
        var tabelas = await EscalarAsync<long>(dono,
            "select count(*) from information_schema.tables where (table_schema, table_name) in " +
            "(('identidade','usuarios'),('identidade','perfis'),('identidade','usuarios_perfis'),('identidade','sessoes')," +
            "('identidade','chaves_protecao_dados'),('clinica','parametros'),('clinica','auditoria'),('clinica','evolucoes'),('clinica','controles_futuros'),('clinica','tentativas_contato'))");
        tabelas.ShouldBe(10);
        (await EscalarAsync<long>(dono, "select count(*) from identidade.perfis")).ShouldBe(4);
        (await EscalarAsync<string>(dono, "select valor from clinica.parametros where chave = 'janela_agenda_meses'")).ShouldBe("2");
        (await EscalarAsync<string>(dono, "select valor from clinica.parametros where chave = 'desconto_dinheiro_percentual'")).ShouldBe("10");
        (await EscalarAsync<string>(dono, "select valor from clinica.parametros where chave = 'antecedencia_cancelamento_horas'")).ShouldBe("24");
    }

    [TestMethod]
    public async Task Papel_da_aplicacao_insere_mas_nao_altera_nem_apaga_auditoria()
    {
        var banco = await Ambiente.NovoBancoAsync();
        await using var c = new NpgsqlConnection(Ambiente.ConexaoApp(banco));
        await c.OpenAsync();

        await using (var ins = new NpgsqlCommand(
            "insert into clinica.auditoria (id, ocorrido_em, acao, entidade) values (gen_random_uuid(), now(), 'Login', 'Usuario')", c))
        {
            (await ins.ExecuteNonQueryAsync()).ShouldBe(1);
        }

        foreach (var sql in new[] { "update clinica.auditoria set perfil = 'x'", "delete from clinica.auditoria" })
        {
            await using var cmd = new NpgsqlCommand(sql, c);
            var ex = await Should.ThrowAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            ex.SqlState.ShouldBe("42501"); // insufficient_privilege
        }
    }

    [TestMethod]
    public async Task Cobrancas_tem_checks_indices_unicos_e_papel_sem_delete()
    {
        var banco = await Ambiente.NovoBancoAsync();
        var dono = Ambiente.ConexaoDono(banco);
        (await EscalarAsync<long>(dono,
            "select count(*) from pg_indexes where schemaname='clinica' and indexname='ux_cobrancas_turno_ativa' " +
            "and indexdef like 'CREATE UNIQUE INDEX%' and indexdef like '%WHERE (estornada = false)%'")).ShouldBe(1);
        (await EscalarAsync<long>(dono,
            "select count(*) from pg_indexes where schemaname='clinica' and indexname='ux_fechamentos_caixa_data' and indexdef like 'CREATE UNIQUE INDEX%'")).ShouldBe(1);

        await using var c = new NpgsqlConnection(Ambiente.ConexaoApp(banco));
        await c.OpenAsync();
        // O CHECK é avaliado antes das FKs, então ids inexistentes bastam para provar cada restrição.
        const string Insert = "insert into clinica.cobrancas (id, turno_id, paciente_id, medico_id, tipo_atendimento_id, meio_pagamento, valor_bruto, " +
            "percentual_desconto, desconto, valor_final, registrada_em, funcionario_id, estornada) values (gen_random_uuid(), gen_random_uuid(), " +
            "gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), {0}, now(), gen_random_uuid(), {1})";
        foreach (var (valores, estornada, restricao) in new[]
        {
            ("'Pix', 100, 0, 0, 100", "false", "ck_cobrancas_meio_pagamento"),
            ("'Dinheiro', 100, 10, 10, 95", "false", "ck_cobrancas_valor_final"),
            ("'Debito', -1, 0, 0, -1", "false", "ck_cobrancas_valor_bruto"),
            ("'Debito', 100, 0, 0, 100", "true", "ck_cobrancas_estorno"),
        })
        {
            await using var cmd = new NpgsqlCommand(string.Format(System.Globalization.CultureInfo.InvariantCulture, Insert, valores, estornada), c);
            var ex = await Should.ThrowAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
            (ex.SqlState, ex.ConstraintName).ShouldBe(("23514", restricao));
        }

        foreach (var sql in new[] { "delete from clinica.cobrancas", "delete from clinica.fechamentos_caixa" })
        {
            await using var cmd = new NpgsqlCommand(sql, c);
            (await Should.ThrowAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState.ShouldBe("42501");
        }
    }

    [TestMethod]
    public async Task Api_sobe_contra_esquema_migrado_sem_alterar_o_esquema()
    {
        var banco = await Ambiente.NovoBancoAsync();
        await using var fabrica = new ApiFactory(banco);
        using var cliente = fabrica.CreateClient();

        (await cliente.GetAsync("/health/ready")).IsSuccessStatusCode.ShouldBeTrue();
        var pendentes = await fabrica.ComoDonoAsync(db => db.Database.GetPendingMigrationsAsync());
        pendentes.ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Api_nao_aplica_migrations_ao_iniciar()
    {
        var banco = await Ambiente.NovoBancoVazioAsync();
        await using var fabrica = new ApiFactory(banco, usarPapelRestrito: false);
        using var cliente = fabrica.CreateClient();

        (await cliente.GetAsync("/health")).IsSuccessStatusCode.ShouldBeTrue();
        (await EscalarAsync<long>(Ambiente.ConexaoDono(banco),
            "select count(*) from information_schema.tables where table_schema in ('clinica','identidade')")).ShouldBe(0);
    }
}
