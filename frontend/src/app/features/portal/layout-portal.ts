import { Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { LucideLogOut } from '@lucide/angular';
import { AuthStore } from '../../core/auth/auth.store';
import { Botao } from '../../shared/ui/botao';

/** Layout do portal do paciente (`/portal`): coluna única, projetada a partir de 360 px (RNF-05). */
@Component({
  selector: 'app-layout-portal',
  imports: [RouterOutlet, Botao, LucideLogOut],
  template: `
    <a href="#conteudo" class="sr-only focus:not-sr-only focus:absolute focus:m-2 focus:bg-white focus:p-2">
      Ir para o conteúdo
    </a>
    <header class="flex flex-wrap items-center justify-between gap-2 bg-marca-700 px-4 py-3 text-white">
      <p class="leading-tight">
        <span class="font-titulo text-lg font-bold">Clínica Médica Futura</span>
        <span class="block text-sm">Portal do paciente</span>
      </p>
      @if (auth.usuario(); as u) {
        <div class="flex items-center gap-3">
          <span>{{ u.nome }}</span>
          <app-botao variante="secundario" (clicar)="sair()">
            <svg lucideLogOut aria-hidden="true" class="size-4"></svg>
            Sair
          </app-botao>
        </div>
      }
    </header>
    <main id="conteudo" class="mx-auto w-full max-w-xl p-4" tabindex="-1">
      <router-outlet />
    </main>
  `,
})
export class LayoutPortal {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected async sair(): Promise<void> {
    await this.auth.sair();
    await this.router.navigate(['/portal/entrar']);
  }
}
