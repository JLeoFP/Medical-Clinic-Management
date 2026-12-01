using Clinica.Application.Common;
using Clinica.Domain.Agenda;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Configuracao;
using Clinica.Domain.Controles;
using Clinica.Domain.Pacientes;
using Clinica.Domain.Prontuario;
using Clinica.Infrastructure.Identity;
using Clinica.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Clinica.Infrastructure.Seed;

/// <summary>
/// Semeia dados fictícios para a demonstração (DT-43, TDD §22.6): um Médico, uma Recepção, pacientes com e sem conta no portal,
/// turnos, controles, cobranças e um caixa fechado, cobrindo todos os status. Só roda sob <c>--seed-demo</c>.
/// </summary>
/// <remarks>
/// Idempotente por chaves naturais fictícias (e-mails <c>@exemplo.invalid</c>, CPFs de teste, nomes): cada cadastro é criado se não existe,
/// e o bloco de turnos, evoluções, controles e cobranças só é gravado quando o médico de demonstração ainda não tem turnos.
/// Usa as entidades de domínio, então as regras (RN) valem para os dados semeados.
/// </remarks>
public sealed class SeedDemonstracao(
    ClinicaDbContext db, UserManager<Usuario> usuarios, TimeProvider tempo, ILogger<SeedDemonstracao> log)
{
    /// <summary>Domínio reservado (RFC 2606): nenhum e-mail semeado é endereçável.</summary>
    public const string DominioEmail = "exemplo.invalid";

    /// <summary>E-mail da Recepção de demonstração.</summary>
    public const string EmailRecepcao = $"recepcao.demo@{DominioEmail}";

    /// <summary>E-mail do Médico de demonstração.</summary>
    public const string EmailMedico = $"medico.demo@{DominioEmail}";

    /// <summary>E-mail do paciente de demonstração com conta no portal.</summary>
    public const string EmailPortal = $"bruno.portal@{DominioEmail}";

    /// <summary>Executa a semeadura; seguro para repetir.</summary>
    /// <param name="senha">Senha das contas de demonstração (<c>DEMO_SENHA</c>).</param>
    /// <param name="ct">Cancelamento.</param>
    /// <exception cref="InvalidOperationException">Sem senha, sem esquema migrado ou com falha ao criar contas.</exception>
    public async Task ExecutarAsync(string? senha, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(senha))
        {
            throw new InvalidOperationException("Defina DEMO_SENHA com a senha das contas de demonstração.");
        }

        await ExigirEsquemaMigradoAsync(ct);

        var relogio = new RelogioClinica(tempo);
        var hoje = relogio.Hoje;
        var parametros = await db.Parametros.AsNoTracking().ToDictionaryAsync(p => p.Chave, p => p.Valor, ct);
        var janela = int.Parse(parametros[Parametro.JanelaAgendaMeses], System.Globalization.CultureInfo.InvariantCulture);
        var descontoDinheiro = decimal.Parse(parametros[Parametro.DescontoDinheiroPercentual], System.Globalization.CultureInfo.InvariantCulture);

        var recepcao = await GarantirUsuarioAsync(EmailRecepcao, "Recepção Demonstração", Perfil.Recepcao, senha);
        var usuarioMedico = await GarantirUsuarioAsync(EmailMedico, "Dra. Helena Demonstração", Perfil.Medico, senha);
        var usuarioPortal = await GarantirUsuarioAsync(EmailPortal, "Bruno Portal", Perfil.Paciente, senha);

        var medico = await GarantirMedicoAsync(usuarioMedico.Id, ct);
        var consulta = await GarantirTipoAsync("Consulta clínica", 200m, ct);
        var retorno = await GarantirTipoAsync("Retorno", 120m, ct);
        var ana = await GarantirPacienteAsync("Ana", "Almeida", Sexo.Mulher, 111444777, "ana.almeida", null, hoje, ct);
        var bruno = await GarantirPacienteAsync("Bruno", "Portal", Sexo.Homem, 222333444, "bruno.portal", usuarioPortal.Id, hoje, ct);
        var carla = await GarantirPacienteAsync("Carla", "Cardoso", Sexo.Mulher, 333444555, "carla.cardoso", null, hoje, ct);
        var diego = await GarantirPacienteAsync("Diego", "Dias", Sexo.Homem, 444555666, "diego.dias", null, hoje, ct);
        await db.SaveChangesAsync(ct);

        if (await db.Turnos.AnyAsync(t => t.MedicoId == medico.Id, ct))
        {
            log.LogInformation("Seed de demonstração: turnos já existem; nada a semear além dos cadastros.");
            return;
        }

        SemearMovimento(relogio, hoje, janela, descontoDinheiro, recepcao.Id, medico, consulta, retorno, ana, bruno, carla, diego);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Seed de demonstração concluído.");
    }

    private void SemearMovimento(
        RelogioClinica relogio, DateOnly hoje, int janela, decimal descontoDinheiro, Guid recepcaoId, Medico medico,
        TipoAtendimento consulta, TipoAtendimento retorno, Paciente ana, Paciente bruno, Paciente carla, Paciente diego)
    {
        var agora = relogio.AgoraUtc;
        var anteontem = DiaUtil(hoje, -3);
        var ontem = DiaUtil(hoje, -1);

        DateTimeOffset Hora(DateOnly dia, int hora, int minuto) => RelogioClinica.ParaUtc(dia.ToDateTime(new TimeOnly(hora, minuto)));

        Turno Atendido(Paciente p, TipoAtendimento tipo, DateOnly dia, int hora, int minuto, string motivo, string? observacoes, out Evolucao evolucao)
        {
            var inicio = Hora(dia, hora, minuto);
            var turno = new Turno(p.Id, medico.Id, tipo.Id, inicio, 30, OrigemTurno.Recepcao, inicio.AddDays(-2));
            evolucao = new Evolucao(p.Id, medico.Id, turno, motivo, observacoes, null, null, inicio.AddMinutes(20));
            db.Turnos.Add(turno);
            db.Evolucoes.Add(evolucao);
            return turno;
        }

        Cobranca Cobrar(Turno turno, TipoAtendimento tipo, MeioPagamento meio)
        {
            var cobranca = new Cobranca(turno, meio, tipo.TarifaVigente, descontoDinheiro, recepcaoId, turno.Fim.AddMinutes(5));
            db.Cobrancas.Add(cobranca);
            return cobranca;
        }

        // Dia fechado: dinheiro, crédito, débito e uma cobrança estornada (com a Recepção como responsável).
        var t1 = Atendido(ana, consulta, anteontem, 8, 0, "Controle de hipertensão", "PA 130x85", out var e1);
        var t2 = Atendido(bruno, consulta, anteontem, 8, 30, "Dor lombar", null, out var e2);
        var t3 = Atendido(carla, retorno, anteontem, 9, 0, "Retorno de exames", "Exames dentro do esperado", out var e3);
        var t4 = Atendido(diego, consulta, anteontem, 9, 30, "Check-up anual", null, out var e4);
        var dia = new List<Cobranca> { Cobrar(t1, consulta, MeioPagamento.Dinheiro), Cobrar(t2, consulta, MeioPagamento.Credito), Cobrar(t4, consulta, MeioPagamento.Debito) };
        var estornada = Cobrar(t3, retorno, MeioPagamento.Debito);
        estornada.Estornar("Lançada no turno errado", recepcaoId, t3.Fim.AddMinutes(30));
        dia.Add(estornada);
        var fechamento = new FechamentoCaixa(anteontem, TotaisCaixa.De(dia, estornada.ValorFinal), recepcaoId, Hora(anteontem, 18, 0));
        db.FechamentosCaixa.Add(fechamento);
        dia.ForEach(c => c.VincularAo(fechamento));

        // Dia aberto: um atendimento pago em dinheiro e um turno ainda não cobrado.
        var t5 = Atendido(ana, retorno, ontem, 8, 0, "Retorno de pressão", null, out var e5);
        Cobrar(t5, retorno, MeioPagamento.Dinheiro);
        Atendido(diego, retorno, ontem, 8, 30, "Revisão de medicação", null, out _);
        Atendido(bruno, retorno, ontem, 9, 0, "Acompanhamento", null, out var e7);

        // Turnos futuros: agendados (um pelo portal) e um cancelado.
        var agendadoBruno = new Turno(bruno.Id, medico.Id, consulta.Id, Hora(DiaUtil(hoje, 1), 8, 0), 30, OrigemTurno.Portal, agora);
        var agendadoDiego = new Turno(diego.Id, medico.Id, retorno.Id, Hora(DiaUtil(hoje, 2), 9, 0), 30, OrigemTurno.Recepcao, agora);
        var canceladoCarla = new Turno(carla.Id, medico.Id, consulta.Id, Hora(DiaUtil(hoje, 3), 10, 0), 30, OrigemTurno.Recepcao, agora);
        canceladoCarla.Cancelar("Paciente viajou", agora);
        db.Turnos.AddRange(agendadoBruno, agendadoDiego, canceladoCarla);

        // Controles em todos os estados.
        var pendente = ControleFuturo.PorData(ana.Id, medico.Id, e1.Id, hoje.AddMonths(janela + 10), hoje, janela);
        var naJanela = ControleFuturo.PorPrazo(bruno.Id, medico.Id, e2.Id, new PrazoControle(3, UnidadePrazo.Semanas), hoje, hoje, janela);
        var contatado = ControleFuturo.PorData(carla.Id, medico.Id, e3.Id, hoje.AddDays(20), hoje, janela);
        contatado.RegistrarContato();
        var agendado = ControleFuturo.PorData(diego.Id, medico.Id, e4.Id, hoje.AddDays(10), hoje, janela);
        agendado.Agendar(agendadoDiego.Id);
        var realizado = ControleFuturo.PorData(ana.Id, medico.Id, e5.Id, hoje, hoje, janela);
        realizado.Agendar(t5.Id);
        realizado.Realizar();
        var cancelado = ControleFuturo.PorData(bruno.Id, medico.Id, e7.Id, hoje.AddMonths(1), hoje, janela);
        cancelado.Cancelar("Paciente mudou de cidade");
        db.Controles.AddRange(pendente, naJanela, contatado, agendado, realizado, cancelado);
        db.TentativasContato.Add(new TentativaContato(
            contatado.Id, recepcaoId, agora.AddHours(-3), CanalContato.Telefone, ResultadoContato.NaoAtendeu, "Caixa postal"));
    }

    private async Task ExigirEsquemaMigradoAsync(CancellationToken ct)
    {
        try
        {
            // O papel da aplicação não lê __EFMigrationsHistory; os parâmetros nascem na migration, então sua ausência indica esquema vazio.
            if (!await db.Parametros.AnyAsync(ct))
            {
                throw new InvalidOperationException("O esquema do banco não está migrado; rode o migrador antes do seed de demonstração.");
            }
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("O esquema do banco não está migrado; rode o migrador antes do seed de demonstração.", ex);
        }
    }

    private async Task<Usuario> GarantirUsuarioAsync(string email, string nome, string perfil, string senha)
    {
        if (await usuarios.FindByEmailAsync(email) is { } existente)
        {
            return existente;
        }

        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, Nome = nome };
        var criado = await usuarios.CreateAsync(usuario, senha);
        if (!criado.Succeeded)
        {
            // Os códigos dos erros não contêm a senha.
            throw new InvalidOperationException($"Falha ao criar {email}: {string.Join("; ", criado.Errors.Select(e => e.Code))}");
        }

        await usuarios.AddToRoleAsync(usuario, perfil);
        return usuario;
    }

    private async Task<Medico> GarantirMedicoAsync(Guid usuarioId, CancellationToken ct)
    {
        if (await db.Medicos.Include(m => m.Agenda).FirstOrDefaultAsync(m => m.UsuarioId == usuarioId, ct) is { } existente)
        {
            return existente;
        }

        var medico = new Medico(usuarioId, "Dra. Helena Demonstração", "Clínica geral", "CRM-DEMO-001");
        medico.SubstituirAgenda(Enumerable.Range(1, 5).Select(d => new FaixaAgenda(d, new TimeOnly(8, 0), new TimeOnly(12, 0), 30)));
        db.Medicos.Add(medico);
        return medico;
    }

    private async Task<TipoAtendimento> GarantirTipoAsync(string nome, decimal tarifa, CancellationToken ct)
    {
        if (await db.TiposAtendimento.FirstOrDefaultAsync(t => t.Nome == nome, ct) is { } existente)
        {
            return existente;
        }

        var tipo = new TipoAtendimento(nome, tarifa);
        db.TiposAtendimento.Add(tipo);
        return tipo;
    }

    private async Task<Paciente> GarantirPacienteAsync(
        string nome, string sobrenome, Sexo sexo, int semente, string email, Guid? usuarioPortal, DateOnly hoje, CancellationToken ct)
    {
        var cpf = CpfFicticio(semente);
        if (await db.Pacientes.FirstOrDefaultAsync(p => p.Cpf == cpf, ct) is { } existente)
        {
            return existente;
        }

        var endereco = ("Centro", "Rua das Flores", "100");
        var enderecoEmail = $"{email}@{DominioEmail}";
        var paciente = usuarioPortal is { } conta
            ? Paciente.AutoCadastrar(conta, nome, sobrenome, sexo, new DateOnly(1985, 3, 2), cpf, enderecoEmail, "11987654321", null, null, endereco.Item1, endereco.Item2, endereco.Item3, null, hoje)
            : new Paciente(nome, sobrenome, sexo, new DateOnly(1985, 3, 2), cpf, enderecoEmail, "11987654321", null, null, endereco.Item1, endereco.Item2, endereco.Item3, null, hoje);
        db.Pacientes.Add(paciente);
        return paciente;
    }

    /// <summary>Dia útil a <paramref name="uteis"/> dias úteis de <paramref name="dia"/> (negativo volta no tempo; a agenda atende de segunda a sexta).</summary>
    private static DateOnly DiaUtil(DateOnly dia, int uteis)
    {
        var passo = Math.Sign(uteis);
        for (var restantes = Math.Abs(uteis); restantes > 0;)
        {
            dia = dia.AddDays(passo);
            if (dia.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                restantes--;
            }
        }

        return dia;
    }

    /// <summary>CPF com dígitos verificadores válidos a partir de uma semente de 9 dígitos (dados de teste, não de pessoas reais).</summary>
    private static string CpfFicticio(int semente)
    {
        var d = semente.ToString("D9").Select(c => c - '0').ToList();
        foreach (var peso in new[] { 10, 11 })
        {
            var resto = d.Select((v, i) => v * (peso - i)).Sum() * 10 % 11;
            d.Add(resto == 10 ? 0 : resto);
        }

        return string.Concat(d);
    }
}
