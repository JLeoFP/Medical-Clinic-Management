using Clinica.Domain.Shared;
using MediatR;

namespace Clinica.Application.Common;

/// <summary>
/// Notificação MediatR que embrulha um <see cref="IDomainEvent"/> (o domínio não depende do MediatR).
/// Os handlers de outros módulos implementam <c>INotificationHandler&lt;EventoPublicado&lt;TurnoAgendado&gt;&gt;</c>;
/// rodam dentro da transação do comando, antes do commit, e não podem fazer I/O externo (DT-50).
/// </summary>
/// <param name="Evento">Evento de domínio publicado.</param>
/// <typeparam name="TEvento">Tipo concreto do evento.</typeparam>
public sealed record EventoPublicado<TEvento>(TEvento Evento) : INotification where TEvento : IDomainEvent;

/// <summary>Cria a notificação <see cref="EventoPublicado{TEvento}"/> do tipo concreto de um evento.</summary>
public static class EventoPublicado
{
    /// <summary>Embrulha <paramref name="evento"/> na notificação do seu tipo concreto.</summary>
    public static INotification De(IDomainEvent evento) =>
        (INotification)Activator.CreateInstance(typeof(EventoPublicado<>).MakeGenericType(evento.GetType()), evento)!;
}
