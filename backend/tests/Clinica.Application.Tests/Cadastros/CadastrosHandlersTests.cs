using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Application.Usuarios;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Shared;
using NSubstitute;

namespace Clinica.Application.Tests.Cadastros;

[TestClass]
public sealed class CadastrosHandlersTests
{
    [TestMethod]
    public async Task Autodesativacao_e_recusada_com_codigo()
    {
        var acesso = Substitute.For<IGestaoAcesso>();
        var atual = Substitute.For<IUsuarioAtual>();
        var id = Guid.CreateVersion7();
        atual.Id.Returns(id);

        var ex = await Should.ThrowAsync<DomainException>(() => new DesativarUsuarioHandler(acesso, atual).Handle(new DesativarUsuarioCommand(id), default));

        ex.Codigo.ShouldBe("usuario.autodesativacao");
        await acesso.DidNotReceive().DesativarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Desativar_usuario_inexistente_lanca_nao_encontrado()
    {
        var acesso = Substitute.For<IGestaoAcesso>();
        var atual = Substitute.For<IUsuarioAtual>();
        acesso.DesativarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);

        await Should.ThrowAsync<NaoEncontradoException>(() =>
            new DesativarUsuarioHandler(acesso, atual).Handle(new DesativarUsuarioCommand(Guid.CreateVersion7()), default));
    }

    [TestMethod]
    public void Validador_de_usuario_recusa_perfil_paciente_e_email_invalido()
    {
        var r = new CriarUsuarioValidator().Validate(new CriarUsuarioCommand("Ana", "nao-e-email", "Paciente", "Senha123"));

        r.Errors.Select(e => e.PropertyName).ShouldBe(["Email", "Perfil"], ignoreOrder: true);
    }

    [TestMethod]
    public void Validador_de_listagem_limita_pagina_e_perfil()
    {
        new ListarUsuariosValidator().Validate(new ListarUsuariosQuery("Paciente", null, 0, 101)).Errors.Count.ShouldBe(3);
        new ListarUsuariosValidator().Validate(new ListarUsuariosQuery(null, null)).IsValid.ShouldBeTrue();
    }

    [TestMethod]
    public async Task Medico_com_usuario_sem_perfil_medico_e_recusado()
    {
        var medicos = Substitute.For<IMedicos>();
        var acesso = Substitute.For<IGestaoAcesso>();
        acesso.PossuiPerfilAsync(Arg.Any<Guid>(), "Medico", Arg.Any<CancellationToken>()).Returns(false);

        var ex = await Should.ThrowAsync<DomainException>(() =>
            new CriarMedicoHandler(medicos, acesso).Handle(new CriarMedicoCommand(Guid.CreateVersion7(), "Ana", "Clínica", "CRM-1"), default));

        ex.Codigo.ShouldBe("medico.usuario_invalido");
    }

    [TestMethod]
    public async Task Registro_profissional_duplicado_gera_conflito()
    {
        var medicos = Substitute.For<IMedicos>();
        var acesso = Substitute.For<IGestaoAcesso>();
        acesso.PossuiPerfilAsync(Arg.Any<Guid>(), "Medico", Arg.Any<CancellationToken>()).Returns(true);
        medicos.RegistroEmUsoAsync("CRM-1", null, Arg.Any<CancellationToken>()).Returns(true);

        var ex = await Should.ThrowAsync<ConflitoException>(() =>
            new CriarMedicoHandler(medicos, acesso).Handle(new CriarMedicoCommand(Guid.CreateVersion7(), "Ana", "Clínica", " CRM-1 "), default));

        ex.Codigo.ShouldBe("medico.registro_duplicado");
        medicos.DidNotReceive().Adicionar(Arg.Any<Medico>());
    }

    [TestMethod]
    public void Validador_de_agenda_aponta_fim_antes_do_inicio_e_duracao()
    {
        var faixas = new[] { new FaixaAgendaDto(1, new TimeOnly(12, 0), new TimeOnly(8, 0), 4) };

        var r = new SubstituirAgendaValidator().Validate(new SubstituirAgendaCommand(Guid.CreateVersion7(), faixas));

        r.Errors.Select(e => e.PropertyName).ShouldBe(["Faixas[0].HoraFim", "Faixas[0].DuracaoTurnoMin"], ignoreOrder: true);
    }

    [TestMethod]
    public async Task Agenda_sobreposta_lanca_422_e_nao_altera_a_agenda_anterior()
    {
        var medicos = Substitute.For<IMedicos>();
        var m = new Medico(Guid.CreateVersion7(), "Ana", "Clínica", "CRM-1");
        m.SubstituirAgenda([new FaixaAgenda(1, new TimeOnly(8, 0), new TimeOnly(9, 0), 30)]);
        medicos.ObterAsync(m.Id, true, Arg.Any<CancellationToken>()).Returns(m);
        var nova = new[]
        {
            new FaixaAgendaDto(2, new TimeOnly(8, 0), new TimeOnly(12, 0), 30),
            new FaixaAgendaDto(2, new TimeOnly(11, 0), new TimeOnly(14, 0), 30),
        };

        var ex = await Should.ThrowAsync<DomainException>(() => new SubstituirAgendaHandler(medicos).Handle(new SubstituirAgendaCommand(m.Id, nova), default));

        ex.Codigo.ShouldBe("agenda.faixas_sobrepostas");
        m.Agenda.Single().DiaSemana.ShouldBe(1);
    }

    [TestMethod]
    public async Task Tipo_com_nome_duplicado_gera_conflito()
    {
        var tipos = Substitute.For<ITiposAtendimento>();
        tipos.NomeEmUsoAsync("Consulta", null, Arg.Any<CancellationToken>()).Returns(true);

        var ex = await Should.ThrowAsync<ConflitoException>(() =>
            new CriarTipoAtendimentoHandler(tipos).Handle(new CriarTipoAtendimentoCommand("Consulta", 200m), default));

        ex.Codigo.ShouldBe("tipo_atendimento.nome_duplicado");
    }

    [TestMethod]
    public void Validador_de_tipo_recusa_tarifa_negativa()
    {
        new CriarTipoAtendimentoValidator().Validate(new CriarTipoAtendimentoCommand("Consulta", -1m))
            .Errors.Single().PropertyName.ShouldBe("TarifaVigente");
    }

    [TestMethod]
    [DataRow(0, 10, 24, "janelaAgendaMeses")]
    [DataRow(13, 10, 24, "janelaAgendaMeses")]
    [DataRow(2, 101, 24, "descontoDinheiroPercentual")]
    [DataRow(2, -1, 24, "descontoDinheiroPercentual")]
    [DataRow(2, 10, 169, "antecedenciaCancelamentoHoras")]
    public void Validador_de_parametros_recusa_fora_da_faixa(int janela, int desconto, int horas, string campo)
    {
        var r = new AlterarParametrosValidator().Validate(new AlterarParametrosCommand(new ParametrosClinica(janela, desconto, horas)));

        r.Errors.Single().PropertyName.ShouldBe(campo);
    }

    [TestMethod]
    public void Validador_de_parametros_aceita_os_limites()
    {
        new AlterarParametrosValidator().Validate(new AlterarParametrosCommand(new ParametrosClinica(12, 100, 168))).IsValid.ShouldBeTrue();
        new AlterarParametrosValidator().Validate(new AlterarParametrosCommand(new ParametrosClinica(1, 0, 0))).IsValid.ShouldBeTrue();
    }
}
