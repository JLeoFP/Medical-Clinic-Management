import { Component, inject } from '@angular/core';
import { AuthStore } from '../../core/auth/auth.store';

/** Início do paciente (`/portal/inicio`). Os turnos entram no incremento `portal-turnos`. */
@Component({
  selector: 'app-inicio-portal',
  template: `
    <section aria-labelledby="titulo-inicio">
      <h1 id="titulo-inicio" class="text-2xl font-semibold">Olá, {{ auth.usuario()?.nome }}</h1>
      <p class="mt-2">Sua conta está pronta. Em breve você poderá marcar e acompanhar seus turnos por aqui.</p>
    </section>
  `,
})
export class InicioPortal {
  protected readonly auth = inject(AuthStore);
}
