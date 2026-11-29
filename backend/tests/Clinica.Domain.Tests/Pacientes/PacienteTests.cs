using Clinica.Domain.Pacientes;
using Clinica.Domain.Shared;
using Microsoft.Extensions.Time.Testing;

namespace Clinica.Domain.Tests.Pacientes;

[TestClass]
public sealed class PacienteTests
{
    private static Paciente Novo(DateOnly nascimento, DateOnly hoje) =>
        new("Ana", "Silva", Sexo.Mulher, nascimento, "123.456.789-09", " Ana@Exemplo.COM ", "11987654321", null, null, "Centro", "Rua A", "10", null, hoje);

    [TestMethod]
    [DataRow("12345678909")]
    [DataRow("123.456.789-09")]
    public void Cpf_valido_com_e_sem_mascara_e_guardado_so_com_digitos(string texto)
    {
        Cpf.EhValido(texto).ShouldBeTrue();
        Cpf.Criar(texto).Valor.ShouldBe("12345678909");
    }

    [TestMethod]
    [DataRow("11111111111")]
    [DataRow("123.456.789-10")]
    [DataRow("1234567890")]
    [DataRow("")]
    [DataRow(null)]
    public void Cpf_invalido_e_recusado(string? texto)
    {
        Cpf.EhValido(texto).ShouldBeFalse();
        Should.Throw<DomainException>(() => Cpf.Criar(texto)).Codigo.ShouldBe("paciente.cpf_invalido");
    }

    [TestMethod]
    public void Email_e_normalizado_em_minusculas_e_sem_espacos()
    {
        Email.Criar("  Ana@Exemplo.COM ").Valor.ShouldBe("ana@exemplo.com");
    }

    [TestMethod]
    [DataRow("sem-arroba")]
    [DataRow("a@b")]
    [DataRow("")]
    [DataRow(null)]
    public void Email_invalido_e_recusado(string? texto) =>
        Should.Throw<DomainException>(() => Email.Criar(texto)).Codigo.ShouldBe("paciente.email_invalido");

    [TestMethod]
    public void Paciente_novo_normaliza_cpf_e_email_e_nasce_com_origem_recepcao()
    {
        var p = Novo(new DateOnly(1990, 5, 10), new DateOnly(2026, 11, 24));

        p.Cpf.ShouldBe("12345678909");
        p.Email.ShouldBe("ana@exemplo.com");
        p.OrigemCadastro.ShouldBe(OrigemCadastro.Recepcao);
    }

    [TestMethod]
    public void Nascimento_futuro_e_recusado_mas_hoje_e_aceito()
    {
        var hoje = new FakeTimeProvider(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));
        var data = DateOnly.FromDateTime(hoje.GetUtcNow().DateTime);

        Should.Throw<DomainException>(() => Novo(data.AddDays(1), data)).Codigo.ShouldBe("paciente.nascimento_futuro");
        Novo(data, data).IdadeEm(data).ShouldBe(0);
    }

    [TestMethod]
    public void Idade_36_em_2026_11_24_para_nascida_em_1990_05_10() =>
        Novo(new DateOnly(1990, 5, 10), new DateOnly(2026, 11, 24)).IdadeEm(new DateOnly(2026, 11, 24)).ShouldBe(36);

    [TestMethod]
    public void Idade_no_dia_do_aniversario_ja_conta_o_ano_e_na_vespera_nao()
    {
        var p = Novo(new DateOnly(1990, 5, 10), new DateOnly(2026, 11, 24));

        p.IdadeEm(new DateOnly(2026, 5, 10)).ShouldBe(36);
        p.IdadeEm(new DateOnly(2026, 5, 9)).ShouldBe(35);
    }

    [TestMethod]
    public void Nascida_em_29_de_fevereiro_completa_ano_em_28_de_fevereiro_nos_anos_nao_bissextos()
    {
        var p = Novo(new DateOnly(2000, 2, 29), new DateOnly(2026, 11, 24));

        p.IdadeEm(new DateOnly(2027, 2, 27)).ShouldBe(26);
        p.IdadeEm(new DateOnly(2027, 2, 28)).ShouldBe(27);
        p.IdadeEm(new DateOnly(2028, 2, 29)).ShouldBe(28);
    }

    [TestMethod]
    public void Vincular_conta_guarda_o_usuario_e_recusa_segunda_conta()
    {
        var p = Novo(new DateOnly(1990, 5, 10), new DateOnly(2026, 11, 24));
        var conta = Guid.CreateVersion7();

        p.VincularConta(conta);

        p.UsuarioId.ShouldBe(conta);
        Should.Throw<DomainException>(() => p.VincularConta(Guid.CreateVersion7())).Codigo.ShouldBe("paciente.conta_ja_vinculada");
        p.UsuarioId.ShouldBe(conta);
    }

    [TestMethod]
    public void Autocadastro_nasce_vinculado_com_origem_portal_e_valida_os_dados()
    {
        var conta = Guid.CreateVersion7();
        var hoje = new DateOnly(2026, 11, 24);

        var p = Paciente.AutoCadastrar(conta, "Bruno", "Lima", Sexo.Homem, new DateOnly(1985, 3, 2), "123.456.789-09", "Bruno@Exemplo.com",
            "11987654321", null, null, "Centro", "Rua A", "10", null, hoje);

        p.OrigemCadastro.ShouldBe(OrigemCadastro.Portal);
        p.UsuarioId.ShouldBe(conta);
        p.Email.ShouldBe("bruno@exemplo.com");
        Should.Throw<DomainException>(() => Paciente.AutoCadastrar(conta, "Bruno", "Lima", Sexo.Homem, new DateOnly(1985, 3, 2), "111", "b@b.com",
            "11987654321", null, null, "C", "R", "1", null, hoje)).Codigo.ShouldBe("paciente.cpf_invalido");
    }

    [TestMethod]
    public void Atualizar_revalida_cpf()
    {
        var p = Novo(new DateOnly(1990, 5, 10), new DateOnly(2026, 11, 24));

        Should.Throw<DomainException>(() => p.Atualizar("Ana", "Silva", Sexo.Mulher, new DateOnly(1990, 5, 10), "111", "a@b.com", "11987654321", null, null, "C", "R", "1", null, new DateOnly(2026, 11, 24)))
            .Codigo.ShouldBe("paciente.cpf_invalido");
    }
}
