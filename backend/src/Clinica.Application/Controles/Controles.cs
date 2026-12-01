using Clinica.Application.Agenda;
using Clinica.Application.Cadastros;
using Clinica.Application.Common;
using Clinica.Domain.Agenda;
using Clinica.Domain.Controles;
using Clinica.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Clinica.Application.Controles;

/// <summary>Próximo controle indicado pelo médico na evolução (API-16): ou prazo (quantidade + unidade) ou data aproximada.</summary>
/// <param name="Quantidade">Quantidade do prazo, de 1 a 60.</param>
/// <param name="Unidade">Semanas ou Meses.</param>
/// <param name="DataAproximada">Data aproximada (hoje ou futura), alternativa ao prazo.</param>
public sealed record ProximoControleDto(int? Quantidade, string? Unidade, DateOnly? DataAproximada)
{
    /// <summary>Quantidade de semanas ou meses.</summary>
    internal PrazoControle? Prazo =>
        Quantidade is { } q && Enum.TryParse<UnidadePrazo>(Unidade, out var u) ? new PrazoControle(q, u) : null;
}

/// <summary>Controle criado junto da evolução (resposta da API-16).</summary>
/// <param name="Id">Identificador do controle.</param>
/// <param name="DataPrevista">Data prevista.</param>
/// <param name="Status">Pendente ou NaJanela.</param>
public sealed record ControleCriadoDto(Guid Id, DateOnly DataPrevista, string Status);

/// <summary>Próximo controle do paciente exibido na ficha (API-13), sem conteúdo clínico.</summary>
/// <param name="DataPrevista">Data prevista.</param>
/// <param name="Status">Status do controle.</param>
public sealed record ProximoControlePacienteDto(DateOnly DataPrevista, string Status);

/// <summary>Controle da consulta geral (API-19), só com paciente, médico, datas e status (RNF-01).</summary>
/// <param name="Id">Identificador do controle.</param>
/// <param name="PacienteId">Paciente.</param>
/// <param name="PacienteNome">Nome completo do paciente.</param>
/// <param name="MedicoId">Médico.</param>
/// <param name="MedicoNome">Nome do médico.</param>
/// <param name="DataPrevista">Data prevista.</param>
/// <param name="Status">Status atual.</param>
/// <param name="TurnoId">Turno vinculado, quando houver.</param>
/// <param name="MotivoCancelamento">Motivo, quando cancelado.</param>
public sealed record ControleDto(
    Guid Id, Guid PacienteId, string PacienteNome, Guid MedicoId, string MedicoNome, DateOnly DataPrevista, string Status,
    Guid? TurnoId, string? MotivoCancelamento);

/// <summary>Item da lista de trabalho da Recepção (API-18) com os contatos do paciente.</summary>
/// <param name="ControleId">Controle.</param>
/// <param name="PacienteId">Paciente.</param>
/// <param name="PacienteNome">Nome completo do paciente.</param>
/// <param name="MedicoId">Médico.</param>
/// <param name="MedicoNome">Nome do médico.</param>
/// <param name="DataPrevista">Data prevista.</param>
/// <param name="Status">NaJanela ou Contatado.</param>
/// <param name="Vencido">Data prevista anterior a hoje (RF-15).</param>
/// <param name="Telefone">Telefone do paciente.</param>
/// <param name="Email">E-mail do paciente.</param>
/// <param name="TelefoneFamiliar">Telefone de familiar.</param>
/// <param name="TotalTentativas">Quantidade de tentativas de contato já registradas.</param>
public sealed record ItemListaTrabalhoDto(
    Guid ControleId, Guid PacienteId, string PacienteNome, Guid MedicoId, string MedicoNome, DateOnly DataPrevista, string Status,
    bool Vencido, string Telefone, string Email, string? TelefoneFamiliar, int TotalTentativas);

/// <summary>Tentativa de contato listada (da mais antiga à mais recente).</summary>
/// <param name="Id">Tentativa.</param>
/// <param name="RealizadaEm">Instante no fuso da clínica.</param>
/// <param name="FuncionarioNome">Nome de quem registrou.</param>
/// <param name="Canal">Canal usado.</param>
/// <param name="Resultado">Resultado obtido.</param>
/// <param name="Observacao">Observação opcional.</param>
public sealed record TentativaContatoDto(Guid Id, DateTimeOffset RealizadaEm, string FuncionarioNome, string Canal, string Resultado, string? Observacao);

/// <summary>Resposta de cancelamento e de registro de tentativa.</summary>
/// <param name="Id">Controle.</param>
/// <param name="Status">Status após a operação.</param>
public sealed record ControleResumoDto(Guid Id, string Status);

/// <summary>Indicadores de acompanhamento dos controles (API-22), sem dados de pacientes.</summary>
/// <param name="NaJanela">Controles em <c>NaJanela</c>.</param>
/// <param name="Contatados">Controles <c>Contatado</c>.</param>
/// <param name="Agendados">Controles <c>Agendado</c>.</param>
/// <param name="VencidosSemTurno"><c>NaJanela</c> ou <c>Contatado</c> com data prevista anterior a hoje.</param>
public sealed record IndicadoresControlesDto(int NaJanela, int Contatados, int Agendados, int VencidosSemTurno);

/// <summary>Filtros da consulta geral (API-19).</summary>
/// <param name="MedicoId">Médico.</param>
/// <param name="Status">Status.</param>
/// <param name="De">Data prevista inicial (inclusive).</param>
/// <param name="Ate">Data prevista final (inclusive).</param>
public sealed record FiltroControles(Guid? MedicoId, StatusControle? Status, DateOnly? De, DateOnly? Ate);

/// <summary>Persistência de controles e tentativas; as alterações são gravadas pela transação do comando.</summary>
public interface IControles
{
    /// <summary>Obtém o controle rastreado.</summary>
    Task<ControleFuturo?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Obtém o controle vinculado ao turno, rastreado.</summary>
    Task<ControleFuturo?> ObterPorTurnoAsync(Guid turnoId, CancellationToken ct);

    /// <summary>Controle <c>NaJanela</c>/<c>Contatado</c> mais antigo do par paciente e médico, rastreado.</summary>
    Task<ControleFuturo?> ObterElegivelAsync(Guid pacienteId, Guid medicoId, CancellationToken ct);

    /// <summary>Marca o controle para inserção.</summary>
    void Adicionar(ControleFuturo controle);

    /// <summary>Marca a tentativa para inserção.</summary>
    void Adicionar(TentativaContato tentativa);

    /// <summary>Controle ativo mais próximo do paciente (Pendente, NaJanela, Contatado ou Agendado).</summary>
    Task<ProximoControlePacienteDto?> ProximoDoPacienteAsync(Guid pacienteId, CancellationToken ct);

    /// <summary>NaJanela/Contatado sem turno, por data prevista; <c>Vencido</c> é calculado contra <paramref name="hoje"/>.</summary>
    Task<IReadOnlyList<ItemListaTrabalhoDto>> ListaTrabalhoAsync(DateOnly hoje, CancellationToken ct);

    /// <summary>Contagens por situação em uma consulta; <c>vencido</c> é calculado contra <paramref name="hoje"/>.</summary>
    Task<IndicadoresControlesDto> IndicadoresAsync(DateOnly hoje, CancellationToken ct);

    /// <summary>Consulta paginada por data prevista.</summary>
    Task<(IReadOnlyList<ControleDto> Itens, int Total)> ListarAsync(FiltroControles filtro, int pagina, int tamanho, CancellationToken ct);

    /// <summary>Tentativas do controle, da mais antiga à mais recente.</summary>
    Task<IReadOnlyList<TentativaContatoDto>> TentativasAsync(Guid controleId, CancellationToken ct);
}

/// <summary>Quantidade máxima de horários sugeridos (RF-08).</summary>
public static class SugestaoAgendamento
{
    /// <summary>Máximo de horários devolvidos na API-16.</summary>
    public const int Maximo = 5;
}

/// <summary>Sugere horários livres do médico a partir da data prevista, dentro da janela (RF-08).</summary>
public sealed class SugestorHorarios(IMedicos medicos, ITurnos turnos, IParametros parametros, RelogioClinica relogio)
{
    /// <summary>Até <see cref="SugestaoAgendamento.Maximo"/> horários livres entre a data prevista (ou hoje) e o fim da janela.</summary>
    public async Task<IReadOnlyList<DateTimeOffset>> SugerirAsync(Guid medicoId, DateOnly dataPrevista, CancellationToken ct)
    {
        var medico = await medicos.ObterAsync(medicoId, comAgenda: true, ct);
        if (medico is null || !medico.Ativo)
        {
            return [];
        }

        var hoje = relogio.Hoje;
        var inicio = dataPrevista > hoje ? dataPrevista : hoje;
        var fim = hoje.AddMonths((await parametros.ObterAsync(ct)).JanelaAgendaMeses);
        if (inicio > fim)
        {
            return [];
        }

        var ocupados = (await turnos.InicioDosOcupadosAsync(
                medicoId, RelogioClinica.ParaUtc(inicio.ToDateTime(TimeOnly.MinValue)), RelogioClinica.ParaUtc(fim.AddDays(1).ToDateTime(TimeOnly.MinValue)), ct))
            .Select(o => RelogioClinica.ParaLocal(o).DateTime).ToHashSet();
        var sugestoes = new List<DateTimeOffset>();
        for (var dia = inicio; dia <= fim && sugestoes.Count < SugestaoAgendamento.Maximo; dia = dia.AddDays(1))
        {
            var ocupadosDoDia = ocupados.Where(o => DateOnly.FromDateTime(o) == dia).Select(o => TimeOnly.FromDateTime(o)).ToHashSet();
            foreach (var hora in CalculadoraHorarios.HorariosLivres(medico.Agenda, dia, ocupadosDoDia, relogio.Agora.DateTime))
            {
                if (sugestoes.Count < SugestaoAgendamento.Maximo)
                {
                    sugestoes.Add(RelogioClinica.ParaLocal(RelogioClinica.ParaUtc(dia.ToDateTime(hora))));
                }
            }
        }

        return sugestoes;
    }
}

/// <summary>Cria o controle a partir do que o médico indicou na evolução; usado pelo handler da API-16.</summary>
public sealed class CriadorDeControle(IControles controles, IParametros parametros, RelogioClinica relogio, SugestorHorarios sugestor)
{
    /// <summary>Cria o controle e devolve a sugestão de horários quando ele já nasce na janela.</summary>
    public async Task<(ControleCriadoDto Controle, IReadOnlyList<DateTimeOffset>? Sugestao)> CriarAsync(
        Guid pacienteId, Guid medicoId, Guid evolucaoId, ProximoControleDto proximo, CancellationToken ct)
    {
        var hoje = relogio.Hoje;
        var janela = (await parametros.ObterAsync(ct)).JanelaAgendaMeses;
        var controle = proximo.Prazo is { } prazo
            ? ControleFuturo.PorPrazo(pacienteId, medicoId, evolucaoId, prazo, hoje, hoje, janela)
            : ControleFuturo.PorData(pacienteId, medicoId, evolucaoId, proximo.DataAproximada!.Value, hoje, janela);
        controles.Adicionar(controle);
        var sugestao = controle.Status == StatusControle.NaJanela ? await sugestor.SugerirAsync(medicoId, controle.DataPrevista, ct) : null;
        return (new ControleCriadoDto(controle.Id, controle.DataPrevista, controle.Status.ToString()), sugestao);
    }
}

/// <summary>API-21: cancela o controle com motivo obrigatório.</summary>
/// <param name="Id">Controle (vem da rota).</param>
/// <param name="Motivo">Motivo (até 250 caracteres).</param>
public sealed record CancelarControleCommand(Guid Id, string? Motivo) : ICommand<ControleResumoDto>;

/// <summary>Valida o motivo.</summary>
public sealed class CancelarControleValidator : AbstractValidator<CancelarControleCommand>
{
    /// <summary>Cria o validador.</summary>
    public CancelarControleValidator() =>
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("Informe o motivo.").MaximumLength(ControleFuturo.MotivoMaximo);
}

/// <summary>Aplica o cancelamento; a concorrência é protegida por <c>xmin</c> (409).</summary>
public sealed class CancelarControleHandler(IControles controles) : IRequestHandler<CancelarControleCommand, ControleResumoDto>
{
    /// <inheritdoc />
    public async Task<ControleResumoDto> Handle(CancelarControleCommand r, CancellationToken ct)
    {
        var controle = await controles.ObterAsync(r.Id, ct) ?? throw new NaoEncontradoException("Controle não encontrado.");
        controle.Cancelar(r.Motivo!);
        return new ControleResumoDto(controle.Id, controle.Status.ToString());
    }
}

/// <summary>API-19: consulta geral paginada, ordenada por data prevista.</summary>
/// <param name="MedicoId">Filtro por médico.</param>
/// <param name="Status">Filtro por status.</param>
/// <param name="De">Data prevista inicial.</param>
/// <param name="Ate">Data prevista final.</param>
/// <param name="Page">Página, a partir de 1.</param>
/// <param name="PageSize">Itens por página, de 1 a 100.</param>
public sealed record ListarControlesQuery(Guid? MedicoId, string? Status, DateOnly? De, DateOnly? Ate, int Page = 1, int PageSize = 20)
    : IQuery<PaginaDto<ControleDto>>;

/// <summary>Valida status, intervalo e paginação.</summary>
public sealed class ListarControlesValidator : AbstractValidator<ListarControlesQuery>
{
    /// <summary>Cria o validador.</summary>
    public ListarControlesValidator()
    {
        RuleFor(x => x.Status).Must(s => s is null || Enum.GetNames<StatusControle>().Contains(s)).WithMessage("Status inválido.");
        RuleFor(x => x.Ate).GreaterThanOrEqualTo(x => x.De!.Value).When(x => x.De is not null && x.Ate is not null)
            .WithMessage("A data final deve ser igual ou posterior à inicial.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

/// <summary>Consulta os controles com os filtros informados.</summary>
public sealed class ListarControlesHandler(IControles controles) : IRequestHandler<ListarControlesQuery, PaginaDto<ControleDto>>
{
    /// <inheritdoc />
    public async Task<PaginaDto<ControleDto>> Handle(ListarControlesQuery r, CancellationToken ct)
    {
        var status = r.Status is null ? (StatusControle?)null : Enum.Parse<StatusControle>(r.Status);
        var (itens, total) = await controles.ListarAsync(new FiltroControles(r.MedicoId, status, r.De, r.Ate), r.Page, r.PageSize, ct);
        return new PaginaDto<ControleDto>(itens, r.Page, r.PageSize, total);
    }
}

/// <summary>API-18: lista de trabalho da Recepção.</summary>
public sealed record ListaTrabalhoQuery : IQuery<IReadOnlyList<ItemListaTrabalhoDto>>;

/// <summary>Controles NaJanela/Contatado sem turno, com vencidos marcados.</summary>
public sealed class ListaTrabalhoHandler(IControles controles, RelogioClinica relogio) : IRequestHandler<ListaTrabalhoQuery, IReadOnlyList<ItemListaTrabalhoDto>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ItemListaTrabalhoDto>> Handle(ListaTrabalhoQuery r, CancellationToken ct) =>
        controles.ListaTrabalhoAsync(relogio.Hoje, ct);
}

/// <summary>API-22: indicadores dos controles.</summary>
public sealed record IndicadoresControlesQuery : IQuery<IndicadoresControlesDto>;

/// <summary>Usa a mesma regra de vencido da lista de trabalho (data prevista anterior a hoje).</summary>
public sealed class IndicadoresControlesHandler(IControles controles, RelogioClinica relogio) : IRequestHandler<IndicadoresControlesQuery, IndicadoresControlesDto>
{
    /// <inheritdoc />
    public Task<IndicadoresControlesDto> Handle(IndicadoresControlesQuery r, CancellationToken ct) => controles.IndicadoresAsync(relogio.Hoje, ct);
}

/// <summary>Histórico de tentativas de um controle (da mais antiga à mais recente).</summary>
/// <param name="ControleId">Controle consultado.</param>
public sealed record ListarTentativasQuery(Guid ControleId) : IQuery<IReadOnlyList<TentativaContatoDto>>;

/// <summary>Lista as tentativas e converte o horário para o fuso da clínica.</summary>
public sealed class ListarTentativasHandler(IControles controles) : IRequestHandler<ListarTentativasQuery, IReadOnlyList<TentativaContatoDto>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TentativaContatoDto>> Handle(ListarTentativasQuery r, CancellationToken ct)
    {
        _ = await controles.ObterAsync(r.ControleId, ct) ?? throw new NaoEncontradoException("Controle não encontrado.");
        return [.. (await controles.TentativasAsync(r.ControleId, ct)).Select(t => t with { RealizadaEm = RelogioClinica.ParaLocal(t.RealizadaEm) })];
    }
}

/// <summary>API-20: registra uma tentativa de contato.</summary>
/// <param name="ControleId">Controle (vem da rota).</param>
/// <param name="Canal">Telefone, WhatsApp, Email ou Presencial.</param>
/// <param name="Resultado">Agendou, NaoAtendeu, RetornarDepois, NumeroInvalido ou Recusou.</param>
/// <param name="Observacao">Observação opcional (até 500 caracteres).</param>
public sealed record RegistrarTentativaContatoCommand(Guid ControleId, string? Canal, string? Resultado, string? Observacao) : ICommand<ControleResumoDto>;

/// <summary>Valida canal, resultado e observação.</summary>
public sealed class RegistrarTentativaContatoValidator : AbstractValidator<RegistrarTentativaContatoCommand>
{
    /// <summary>Cria o validador.</summary>
    public RegistrarTentativaContatoValidator()
    {
        RuleFor(x => x.Canal).Must(c => c is not null && Enum.GetNames<CanalContato>().Contains(c))
            .WithMessage("Canal inválido (Telefone, WhatsApp, Email ou Presencial).");
        RuleFor(x => x.Resultado).Must(c => c is not null && Enum.GetNames<ResultadoContato>().Contains(c))
            .WithMessage("Resultado inválido.");
        RuleFor(x => x.Observacao).MaximumLength(TentativaContato.ObservacaoMaxima);
    }
}

/// <summary>Grava a tentativa com o funcionário da sessão; a primeira leva o controle a <c>Contatado</c>.</summary>
public sealed class RegistrarTentativaContatoHandler(IControles controles, IUsuarioAtual atual, RelogioClinica relogio)
    : IRequestHandler<RegistrarTentativaContatoCommand, ControleResumoDto>
{
    /// <inheritdoc />
    public async Task<ControleResumoDto> Handle(RegistrarTentativaContatoCommand r, CancellationToken ct)
    {
        var controle = await controles.ObterAsync(r.ControleId, ct) ?? throw new NaoEncontradoException("Controle não encontrado.");
        controle.RegistrarContato();
        controles.Adicionar(new TentativaContato(
            controle.Id, atual.Id ?? Guid.Empty, relogio.AgoraUtc, Enum.Parse<CanalContato>(r.Canal!), Enum.Parse<ResultadoContato>(r.Resultado!), r.Observacao));
        return new ControleResumoDto(controle.Id, controle.Status.ToString());
    }
}

/// <summary>
/// Reage aos eventos de turno dentro da transação do turno (DT-53): marcar leva o controle a <c>Agendado</c>,
/// cancelar o devolve a <c>NaJanela</c> e atender o leva a <c>Realizado</c>. Falha aqui desfaz o turno (RF-13).
/// </summary>
public sealed class ControleEmEventosDeTurno(IControles controles)
    : INotificationHandler<EventoPublicado<TurnoAgendado>>,
      INotificationHandler<EventoPublicado<TurnoCancelado>>,
      INotificationHandler<EventoPublicado<TurnoAtendido>>
{
    /// <inheritdoc />
    public async Task Handle(EventoPublicado<TurnoAgendado> notificacao, CancellationToken ct)
    {
        var e = notificacao.Evento;
        var controle = e.ControleId is { } id
            ? await controles.ObterAsync(id, ct)
            : await controles.ObterElegivelAsync(e.PacienteId, e.MedicoId, ct);
        if (controle is null)
        {
            if (e.ControleId is not null)
            {
                throw new DomainException("controle.nao_vinculavel", "O controle informado não existe.");
            }

            return;
        }

        if (controle.PacienteId != e.PacienteId)
        {
            throw new DomainException("controle.nao_vinculavel", "O controle informado pertence a outro paciente.");
        }

        controle.Agendar(e.TurnoId);
    }

    /// <inheritdoc />
    public async Task Handle(EventoPublicado<TurnoCancelado> notificacao, CancellationToken ct) =>
        (await controles.ObterPorTurnoAsync(notificacao.Evento.TurnoId, ct))?.DesfazerAgendamento();

    /// <inheritdoc />
    public async Task Handle(EventoPublicado<TurnoAtendido> notificacao, CancellationToken ct) =>
        (await controles.ObterPorTurnoAsync(notificacao.Evento.TurnoId, ct))?.Realizar();
}
