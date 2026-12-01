using Clinica.Api.IntegrationTests.Infra;
using Clinica.Domain.Agenda;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Controles;
using Clinica.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Clinica.Api.IntegrationTests.Seed;

[TestClass]
public sealed class SeedDemonstracaoTests
{
    private const string Senha = "Demonstracao123";

    private static async Task<ApiFactory> NovaFabricaAsync()
    {
        var fabrica = new ApiFactory(await Ambiente.NovoBancoAsync());
        fabrica.CreateClient().Dispose(); // sobe o host
        return fabrica;
    }

    private static async Task SemearAsync(ApiFactory fabrica, string? senha = Senha)
    {
        await using var escopo = fabrica.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<SeedDemonstracao>().ExecutarAsync(senha);
    }

    private static Task<int[]> ContagensAsync(ApiFactory fabrica) => fabrica.ComoDonoAsync(async db => new[]
    {
        await db.Users.CountAsync(), await db.Medicos.CountAsync(), await db.TiposAtendimento.CountAsync(), await db.Pacientes.CountAsync(),
        await db.Turnos.CountAsync(), await db.Evolucoes.CountAsync(), await db.Controles.CountAsync(), await db.TentativasContato.CountAsync(),
        await db.Cobrancas.CountAsync(), await db.FechamentosCaixa.CountAsync(),
    });

    [TestMethod]
    public async Task Semeia_usuarios_pacientes_e_todos_os_status()
    {
        await using var fabrica = await NovaFabricaAsync();

        await SemearAsync(fabrica);

        await fabrica.ComoDonoAsync(async db =>
        {
            (await db.Users.Where(u => u.Email!.EndsWith("@exemplo.invalid")).Select(u => u.Email).OrderBy(e => e).ToListAsync())
                .ShouldBe([SeedDemonstracao.EmailPortal, SeedDemonstracao.EmailMedico, SeedDemonstracao.EmailRecepcao]);
            (await db.Medicos.CountAsync()).ShouldBe(1);
            (await db.Pacientes.CountAsync(p => p.UsuarioId != null)).ShouldBe(1);
            (await db.Pacientes.CountAsync(p => p.UsuarioId == null)).ShouldBeGreaterThanOrEqualTo(1);
            (await db.Pacientes.AllAsync(p => p.Email.EndsWith("@exemplo.invalid"))).ShouldBeTrue();
            (await db.Turnos.Select(t => t.Status).Distinct().CountAsync()).ShouldBe(Enum.GetValues<StatusTurno>().Length);
            (await db.Controles.Select(c => c.Status).Distinct().CountAsync()).ShouldBe(Enum.GetValues<StatusControle>().Length);
            (await db.Cobrancas.CountAsync(c => c.Estornada)).ShouldBeGreaterThanOrEqualTo(1);
            (await db.Cobrancas.CountAsync(c => !c.Estornada)).ShouldBeGreaterThanOrEqualTo(1);
            (await db.Cobrancas.Select(c => c.MeioPagamento).Distinct().CountAsync()).ShouldBe(Enum.GetValues<MeioPagamento>().Length);
            (await db.FechamentosCaixa.CountAsync()).ShouldBe(1);
            (await db.Cobrancas.CountAsync(c => c.FechamentoCaixaId != null)).ShouldBeGreaterThan(0);
            (await db.TentativasContato.CountAsync()).ShouldBeGreaterThan(0);
            return 0;
        });
    }

    [TestMethod]
    public async Task Segunda_execucao_nao_duplica_nada()
    {
        await using var fabrica = await NovaFabricaAsync();
        await SemearAsync(fabrica);
        var antes = await ContagensAsync(fabrica);

        await SemearAsync(fabrica);

        (await ContagensAsync(fabrica)).ShouldBe(antes);
    }

    [TestMethod]
    public async Task Sem_esquema_migrado_falha_com_mensagem_clara_e_nao_cria_nada()
    {
        await using var fabrica = new ApiFactory(await Ambiente.NovoBancoVazioAsync(), semearAdmin: false);
        fabrica.CreateClient().Dispose();

        var erro = await Should.ThrowAsync<InvalidOperationException>(() => SemearAsync(fabrica));

        erro.Message.ShouldContain("não está migrado");
        await using var db = new Clinica.Infrastructure.Persistence.ClinicaDbContext(
            new DbContextOptionsBuilder<Clinica.Infrastructure.Persistence.ClinicaDbContext>().UseNpgsql(Ambiente.ConexaoDono(fabrica.Banco)).Options);
        (await db.Database.GetAppliedMigrationsAsync()).ShouldBeEmpty();
    }

    [TestMethod]
    public async Task Sem_DEMO_SENHA_recusa_e_nao_cria_nada()
    {
        await using var fabrica = await NovaFabricaAsync();

        await Should.ThrowAsync<InvalidOperationException>(() => SemearAsync(fabrica, senha: null));

        (await ContagensAsync(fabrica))[3].ShouldBe(0);
    }

    [TestMethod]
    public async Task Inicializacao_normal_nao_semeia_demonstracao()
    {
        await using var fabrica = await NovaFabricaAsync();

        var c = await ContagensAsync(fabrica);

        (c[1], c[3], c[4], c[8]).ShouldBe((0, 0, 0, 0)); // médicos, pacientes, turnos, cobranças
    }
}
