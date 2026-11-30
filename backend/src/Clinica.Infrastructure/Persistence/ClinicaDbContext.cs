using System.Net;
using System.Text;
using Clinica.Domain.Agenda;
using Clinica.Domain.Auditoria;
using Clinica.Domain.Cadastros;
using Clinica.Domain.Cobrancas;
using Clinica.Domain.Configuracao;
using Clinica.Domain.Controles;
using Clinica.Domain.Pacientes;
using Clinica.Domain.Prontuario;
using Clinica.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Infrastructure.Persistence;

/// <summary>
/// Contexto único do EF Core: schemas <c>clinica</c> e <c>identidade</c>, nomes em snake_case (DT-12, DT-37).
/// </summary>
public sealed class ClinicaDbContext(DbContextOptions<ClinicaDbContext> opcoes)
    : IdentityDbContext<Usuario, Perfil, Guid>(opcoes), IDataProtectionKeyContext
{
    /// <summary>Schema das tabelas de negócio.</summary>
    public const string SchemaClinica = "clinica";

    /// <summary>Schema das tabelas de identidade e sessão.</summary>
    public const string SchemaIdentidade = "identidade";

    /// <summary>Sessões de autenticação.</summary>
    public DbSet<Sessao> Sessoes => Set<Sessao>();

    /// <summary>Parâmetros da clínica.</summary>
    public DbSet<Parametro> Parametros => Set<Parametro>();

    /// <summary>Médicos.</summary>
    public DbSet<Medico> Medicos => Set<Medico>();

    /// <summary>Tipos de atendimento.</summary>
    public DbSet<TipoAtendimento> TiposAtendimento => Set<TipoAtendimento>();

    /// <summary>Pacientes.</summary>
    public DbSet<Paciente> Pacientes => Set<Paciente>();

    /// <summary>Turnos.</summary>
    public DbSet<Turno> Turnos => Set<Turno>();

    /// <summary>Evoluções clínicas.</summary>
    public DbSet<Evolucao> Evolucoes => Set<Evolucao>();

    /// <summary>Controles futuros.</summary>
    public DbSet<ControleFuturo> Controles => Set<ControleFuturo>();

    /// <summary>Tentativas de contato.</summary>
    public DbSet<TentativaContato> TentativasContato => Set<TentativaContato>();

    /// <summary>Cobranças.</summary>
    public DbSet<Cobranca> Cobrancas => Set<Cobranca>();

    /// <summary>Fechamentos de caixa.</summary>
    public DbSet<FechamentoCaixa> FechamentosCaixa => Set<FechamentoCaixa>();

    /// <summary>Trilha de auditoria.</summary>
    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();

    /// <summary>Chaves do Data Protection.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema(SchemaClinica);

        b.Entity<Usuario>(e =>
        {
            e.ToTable("usuarios", SchemaIdentidade);
            e.Property(x => x.Nome).HasMaxLength(150);
        });
        b.Entity<Perfil>(e =>
        {
            e.ToTable("perfis", SchemaIdentidade);
            e.HasData(
                new Perfil(Guid.Parse("0196a000-0000-7000-8000-000000000001"), Perfil.Administrador),
                new Perfil(Guid.Parse("0196a000-0000-7000-8000-000000000002"), Perfil.Medico),
                new Perfil(Guid.Parse("0196a000-0000-7000-8000-000000000003"), Perfil.Recepcao),
                new Perfil(Guid.Parse("0196a000-0000-7000-8000-000000000004"), Perfil.Paciente));
        });
        b.Entity<IdentityUserRole<Guid>>().ToTable("usuarios_perfis", SchemaIdentidade);
        b.Entity<IdentityUserClaim<Guid>>().ToTable("usuarios_claims", SchemaIdentidade);
        b.Entity<IdentityUserLogin<Guid>>().ToTable("usuarios_logins", SchemaIdentidade);
        b.Entity<IdentityUserToken<Guid>>().ToTable("usuarios_tokens", SchemaIdentidade);
        b.Entity<IdentityRoleClaim<Guid>>().ToTable("perfis_claims", SchemaIdentidade);

        b.Entity<DataProtectionKey>().ToTable("chaves_protecao_dados", SchemaIdentidade);

        b.Entity<Sessao>(e =>
        {
            e.ToTable("sessoes", SchemaIdentidade);
            e.HasKey(x => x.Id);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UsuarioId);
            e.HasIndex(x => x.ExpiraEm);
        });

        b.Entity<Parametro>(e =>
        {
            e.ToTable("parametros");
            e.HasKey(x => x.Chave);
            e.Property(x => x.Chave).HasMaxLength(60);
            e.Property(x => x.Valor).HasMaxLength(100);
            e.HasData(
                new Parametro(Parametro.JanelaAgendaMeses, "2"),
                new Parametro(Parametro.DescontoDinheiroPercentual, "10"),
                new Parametro(Parametro.AntecedenciaCancelamentoHoras, "24"));
        });

        b.Entity<Medico>(e =>
        {
            e.ToTable("medicos");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nome).HasMaxLength(150);
            e.Property(x => x.Especialidade).HasMaxLength(100);
            e.Property(x => x.RegistroProfissional).HasMaxLength(20);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasIndex(x => x.UsuarioId).IsUnique();
            e.HasIndex(x => x.RegistroProfissional).IsUnique();
            e.HasOne<Usuario>().WithOne().HasForeignKey<Medico>(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Agenda).WithOne().HasForeignKey(f => f.MedicoId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<FaixaAgenda>(e =>
        {
            e.ToTable("agendas_medico", t =>
            {
                t.HasCheckConstraint("ck_agendas_medico_dia", "dia_semana between 0 and 6");
                t.HasCheckConstraint("ck_agendas_medico_fim", "hora_fim > hora_inicio");
                t.HasCheckConstraint("ck_agendas_medico_duracao", "duracao_turno_min between 5 and 240");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.DiaSemana).HasColumnType("smallint");
            e.Property(x => x.DuracaoTurnoMin).HasColumnType("smallint");
            e.HasIndex(x => new { x.MedicoId, x.DiaSemana });
        });

        b.Entity<TipoAtendimento>(e =>
        {
            e.ToTable("tipos_atendimento", t => t.HasCheckConstraint("ck_tipos_atendimento_tarifa", "tarifa_vigente >= 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nome).HasMaxLength(80);
            e.Property(x => x.TarifaVigente).HasPrecision(10, 2);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasIndex(x => x.Nome).IsUnique();
        });

        b.Entity<Paciente>(e =>
        {
            e.ToTable("pacientes", t =>
            {
                t.HasCheckConstraint("ck_pacientes_sexo", "sexo in ('Homem','Mulher')");
                t.HasCheckConstraint("ck_pacientes_origem_cadastro", "origem_cadastro in ('Recepcao','Portal')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Nome).HasMaxLength(100);
            e.Property(x => x.Sobrenome).HasMaxLength(100);
            e.Property(x => x.Sexo).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.OrigemCadastro).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Cpf).HasColumnType("char(11)");
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.Telefone).HasMaxLength(11);
            e.Property(x => x.TelefoneFamiliar).HasMaxLength(11);
            e.Property(x => x.ObraSocial).HasMaxLength(100);
            e.Property(x => x.Bairro).HasMaxLength(100);
            e.Property(x => x.Logradouro).HasMaxLength(150);
            e.Property(x => x.Numero).HasMaxLength(10);
            e.Property(x => x.Complemento).HasMaxLength(60);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasIndex(x => x.Cpf).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.UsuarioId).IsUnique();
            e.HasOne<Usuario>().WithOne().HasForeignKey<Paciente>(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Turno>(e =>
        {
            e.ToTable("turnos", t =>
            {
                t.HasCheckConstraint("ck_turnos_status", "status in ('Agendado','Cancelado','Atendido')");
                t.HasCheckConstraint("ck_turnos_origem", "origem in ('Recepcao','Portal')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Origem).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.MotivoCancelamento).HasMaxLength(Turno.MotivoMaximo);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasOne<Paciente>().WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Medico>().WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoAtendimento>().WithMany().HasForeignKey(x => x.TipoAtendimentoId).OnDelete(DeleteBehavior.Restrict);
            // Garantia final de RF-19: dois turnos não cancelados nunca no mesmo horário do mesmo médico.
            e.HasIndex(x => new { x.MedicoId, x.Inicio }).IsUnique().HasDatabaseName("ux_turnos_medico_inicio").HasFilter("status <> 'Cancelado'");
            e.HasIndex(x => new { x.PacienteId, x.Inicio });
            e.HasIndex(x => x.Inicio);
        });

        b.Entity<Evolucao>(e =>
        {
            e.ToTable("evolucoes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Motivo).HasMaxLength(Evolucao.MotivoMaximo);
            e.Property(x => x.Observacoes).HasMaxLength(Evolucao.TextoMaximo);
            e.Property(x => x.Medicamentos).HasMaxLength(Evolucao.TextoMaximo);
            e.Property(x => x.Indicacoes).HasMaxLength(Evolucao.TextoMaximo);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasOne<Paciente>().WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Medico>().WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Turno>().WithMany().HasForeignKey(x => x.TurnoId).OnDelete(DeleteBehavior.Restrict);
            // Uma evolução por turno (a unicidade ignora as evoluções sem turno).
            e.HasIndex(x => x.TurnoId).IsUnique().HasDatabaseName("ux_evolucoes_turno");
            e.HasIndex(x => new { x.PacienteId, x.DataAtendimento });
        });

        b.Entity<ControleFuturo>(e =>
        {
            e.ToTable("controles_futuros", t =>
            {
                t.HasCheckConstraint("ck_controles_futuros_status", "status in ('Pendente','NaJanela','Contatado','Agendado','Realizado','Cancelado')");
                t.HasCheckConstraint("ck_controles_futuros_prazo_unidade", "prazo_unidade in ('Semanas','Meses')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.PrazoQuantidade).HasColumnType("smallint");
            e.Property(x => x.PrazoUnidade).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.MotivoCancelamento).HasMaxLength(ControleFuturo.MotivoMaximo);
            e.Property(x => x.Versao).HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
            e.Ignore(x => x.EventosDeDominio);
            e.HasOne<Paciente>().WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Medico>().WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Evolucao>().WithMany().HasForeignKey(x => x.EvolucaoOrigemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Turno>().WithMany().HasForeignKey(x => x.TurnoId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.EvolucaoOrigemId).IsUnique().HasDatabaseName("ux_controles_futuros_evolucao");
            e.HasIndex(x => x.TurnoId).IsUnique().HasDatabaseName("ux_controles_futuros_turno");
            e.HasIndex(x => new { x.Status, x.DataPrevista });
            e.HasIndex(x => new { x.MedicoId, x.Status });
            e.HasIndex(x => x.PacienteId);
        });

        b.Entity<TentativaContato>(e =>
        {
            e.ToTable("tentativas_contato", t =>
            {
                t.HasCheckConstraint("ck_tentativas_contato_canal", "canal in ('Telefone','WhatsApp','Email','Presencial')");
                t.HasCheckConstraint("ck_tentativas_contato_resultado", "resultado in ('Agendou','NaoAtendeu','RetornarDepois','NumeroInvalido','Recusou')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Canal).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Resultado).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Observacao).HasMaxLength(TentativaContato.ObservacaoMaxima);
            e.HasOne<ControleFuturo>().WithMany().HasForeignKey(x => x.ControleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.FuncionarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ControleId, x.RealizadaEm });
        });

        b.Entity<FechamentoCaixa>(e =>
        {
            e.ToTable("fechamentos_caixa");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            foreach (var total in new[]
                {
                    nameof(FechamentoCaixa.TotalDinheiro), nameof(FechamentoCaixa.TotalCredito), nameof(FechamentoCaixa.TotalDebito),
                    nameof(FechamentoCaixa.TotalDescontos), nameof(FechamentoCaixa.TotalEstornos), nameof(FechamentoCaixa.TotalGeral),
                })
            {
                e.Property<decimal>(total).HasPrecision(12, 2);
            }

            e.Ignore(x => x.EventosDeDominio);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.FuncionarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Data).IsUnique().HasDatabaseName("ux_fechamentos_caixa_data");
        });

        b.Entity<Cobranca>(e =>
        {
            e.ToTable("cobrancas", t =>
            {
                t.HasCheckConstraint("ck_cobrancas_meio_pagamento", "meio_pagamento in ('Credito','Debito','Dinheiro')");
                t.HasCheckConstraint("ck_cobrancas_valor_bruto", "valor_bruto >= 0");
                t.HasCheckConstraint("ck_cobrancas_valor_final", "valor_final = valor_bruto - desconto");
                t.HasCheckConstraint("ck_cobrancas_estorno", "estornada = false or (justificativa_estorno is not null and estornada_em is not null and estornada_por is not null)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.MeioPagamento).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.ValorBruto).HasPrecision(10, 2);
            e.Property(x => x.PercentualDesconto).HasPrecision(5, 2);
            e.Property(x => x.Desconto).HasPrecision(10, 2);
            e.Property(x => x.ValorFinal).HasPrecision(10, 2);
            e.Property(x => x.JustificativaEstorno).HasMaxLength(Cobranca.JustificativaMaxima);
            e.Ignore(x => x.EventosDeDominio);
            e.HasOne<Turno>().WithMany().HasForeignKey(x => x.TurnoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Paciente>().WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Medico>().WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoAtendimento>().WithMany().HasForeignKey(x => x.TipoAtendimentoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.FuncionarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.EstornadaPor).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FechamentoCaixa>().WithMany().HasForeignKey(x => x.FechamentoCaixaId).OnDelete(DeleteBehavior.Restrict);
            // Uma cobrança ativa por turno; estornadas não contam (RF-28, D5).
            e.HasIndex(x => x.TurnoId).IsUnique().HasDatabaseName("ux_cobrancas_turno_ativa").HasFilter("estornada = false");
            e.HasIndex(x => x.RegistradaEm);
            e.HasIndex(x => x.EstornadaEm);
            e.HasIndex(x => new { x.MedicoId, x.RegistradaEm });
            e.HasIndex(x => new { x.TipoAtendimentoId, x.RegistradaEm });
        });

        b.Entity<RegistroAuditoria>(e =>
        {
            e.ToTable("auditoria", t => t.HasCheckConstraint(
                "ck_auditoria_acao", "acao in ('Leitura','Criacao','Alteracao','Estorno','Login','LoginFalho')"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Acao).HasConversion<string>().HasMaxLength(15);
            e.Property(x => x.Perfil).HasMaxLength(20);
            e.Property(x => x.Entidade).HasMaxLength(60);
            e.Property(x => x.DadosAntes).HasColumnType("jsonb");
            e.Property(x => x.DadosDepois).HasColumnType("jsonb");
            e.Property(x => x.Ip).HasColumnType("inet")
                .HasConversion(v => v == null ? null : IPAddress.Parse(v), v => v == null ? null : v.ToString());
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => new { x.PacienteId, x.OcorridoEm });
            e.HasIndex(x => new { x.UsuarioId, x.OcorridoEm });
            e.HasIndex(x => new { x.Entidade, x.EntidadeId });
        });

        AplicarSnakeCase(b);
    }

    private static void AplicarSnakeCase(ModelBuilder b)
    {
        foreach (var propriedade in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            propriedade.SetColumnName(ParaSnakeCase(propriedade.GetColumnName()));
        }
    }

    /// <summary>Converte <c>UserName</c> em <c>user_name</c>.</summary>
    internal static string ParaSnakeCase(string nome)
    {
        var sb = new StringBuilder(nome.Length + 4);
        for (var i = 0; i < nome.Length; i++)
        {
            if (char.IsUpper(nome[i]) && i > 0 && nome[i - 1] != '_')
            {
                sb.Append('_');
            }

            sb.Append(char.ToLowerInvariant(nome[i]));
        }

        return sb.ToString();
    }
}
