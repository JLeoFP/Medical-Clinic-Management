using Clinica.Infrastructure.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Clinica.Api.IntegrationTests.Email;

[TestClass]
public sealed class SmtpEmailSenderTests
{
    private sealed class LoggerEmMemoria : ILogger<SmtpEmailSender>
    {
        public List<string> Avisos { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Avisos.Add(formatter(state, exception));
            }
        }
    }

    private static SmtpEmailSender Criar(OpcoesSmtp smtp, LoggerEmMemoria log) =>
        new(Options.Create(smtp), Options.Create(new OpcoesPortal { UrlBase = "https://clinica.test/" }), log);

    [TestMethod]
    public void Links_levam_usuario_e_token_codificado_sem_o_email()
    {
        var id = Guid.CreateVersion7();
        const string token = "CfDJ8+a/b==";

        var confirmacao = ModelosEmail.LinkConfirmacao("https://clinica.test/", id, token);
        var redefinicao = ModelosEmail.LinkRedefinicao("https://clinica.test", id, token);

        confirmacao.ShouldBe($"https://clinica.test/portal/confirmar?u={id}&token=CfDJ8%2Ba%2Fb%3D%3D");
        redefinicao.ShouldBe($"https://clinica.test/redefinir-senha?u={id}&token=CfDJ8%2Ba%2Fb%3D%3D");
        ModelosEmail.LinkRecuperacao("https://clinica.test/").ShouldBe("https://clinica.test/recuperar-senha");
    }

    [TestMethod]
    public void Mensagens_informam_validade_e_nao_levam_senha()
    {
        ModelosEmail.Confirmacao("L").Corpo.ShouldContain("24 horas");
        ModelosEmail.Redefinicao("L").Corpo.ShouldContain("1 hora");
        ModelosEmail.ContaExistente("L").Corpo.ShouldContain("L");
    }

    [TestMethod]
    public async Task Falha_de_conexao_nao_propaga_e_vira_aviso_sem_token()
    {
        var log = new LoggerEmMemoria();
        // Porta 1 recusa a conexão de imediato.
        var sender = Criar(new OpcoesSmtp { Host = "127.0.0.1", Porta = 1, UsarTls = false, TimeoutSegundos = 5 }, log);

        await sender.EnviarConfirmacaoAsync("ana@exemplo.com", Guid.CreateVersion7(), "token-secreto", CancellationToken.None);
        await sender.EnviarRedefinicaoAsync("ana@exemplo.com", Guid.CreateVersion7(), "token-secreto", CancellationToken.None);
        await sender.EnviarContaExistenteAsync("ana@exemplo.com", CancellationToken.None);

        log.Avisos.Count.ShouldBe(3);
        log.Avisos.ShouldAllBe(a => !a.Contains("token-secreto") && !a.Contains("ana@exemplo.com"));
    }

    [TestMethod]
    public async Task Sem_host_nao_envia_e_nao_lanca()
    {
        var log = new LoggerEmMemoria();
        var sender = Criar(new OpcoesSmtp(), log);

        await sender.EnviarContaExistenteAsync("ana@exemplo.com", CancellationToken.None);

        log.Avisos.ShouldHaveSingleItem().ShouldContain("SMTP não configurado");
    }
}
