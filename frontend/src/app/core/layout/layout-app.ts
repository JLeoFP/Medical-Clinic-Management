import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { LucideLogOut } from '@lucide/angular';
import { Botao } from '../../shared/ui/botao';
import { AuthStore } from '../auth/auth.store';

/** Item de navegação visível apenas aos perfis informados. */
export interface ItemNavegacao {
  rota: string;
  rotulo: string;
  perfis: readonly string[];
}

/** Navegação por perfil (a API reaplica a autorização; aqui é só UX). */
export const NAVEGACAO: readonly ItemNavegacao[] = [
  { rota: '/app/pacientes', rotulo: 'Pacientes', perfis: ['Administrador', 'Medico', 'Recepcao'] },
  { rota: '/app/agenda', rotulo: 'Agenda', perfis: ['Administrador', 'Medico', 'Recepcao'] },
  { rota: '/app/controles', rotulo: 'Controles', perfis: ['Administrador', 'Recepcao'] },
  { rota: '/app/controles/todos', rotulo: 'Todos os controles', perfis: ['Administrador', 'Medico', 'Recepcao'] },
  { rota: '/app/cobrancas', rotulo: 'Cobranças', perfis: ['Administrador', 'Recepcao'] },
  { rota: '/app/caixa', rotulo: 'Caixa', perfis: ['Administrador', 'Recepcao'] },
  { rota: '/app/relatorios', rotulo: 'Relatórios', perfis: ['Administrador'] },
  { rota: '/app/admin/usuarios', rotulo: 'Usuários', perfis: ['Administrador'] },
  { rota: '/app/admin/medicos', rotulo: 'Médicos', perfis: ['Administrador'] },
  { rota: '/app/admin/tipos-atendimento', rotulo: 'Tipos de atendimento', perfis: ['Administrador'] },
  { rota: '/app/admin/parametros', rotulo: 'Parâmetros', perfis: ['Administrador'] },
];

/** Layout base da área interna (`/app`), carregado sob demanda. */
@Component({
  selector: 'app-layout-app',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Botao, LucideLogOut],
  template: `
    <a href="#conteudo" class="sr-only focus:not-sr-only focus:absolute focus:m-2 focus:bg-white focus:p-2">
      Ir para o conteúdo
    </a>
    <header class="flex items-center justify-between bg-marca-700 px-4 py-3 text-white">
      <span class="text-lg font-semibold">Clínica</span>
      <div class="flex items-center gap-3">
        <span>{{ auth.usuario()?.nome }}</span>
        <app-botao variante="secundario" (clicar)="sair()">
          <svg lucideLogOut aria-hidden="true" class="size-4"></svg>
          Sair
        </app-botao>
      </div>
    </header>
    <nav aria-label="Principal" class="border-b border-borda bg-superficie px-4 py-2">
      <ul class="flex flex-wrap gap-4">
        <li><a routerLink="/app/inicio" routerLinkActive="font-semibold underline">Início</a></li>
        @for (item of itens(); track item.rota) {
          <li>
            <a [routerLink]="item.rota" routerLinkActive="font-semibold underline">{{ item.rotulo }}</a>
          </li>
        }
      </ul>
    </nav>
    <main id="conteudo" class="mx-auto max-w-5xl p-4" tabindex="-1">
      <router-outlet />
    </main>
  `,
})
export class LayoutApp {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  protected readonly itens = computed(() => {
    const perfis = this.auth.usuario()?.perfis ?? [];
    return NAVEGACAO.filter((i) => i.perfis.some((p) => perfis.includes(p)));
  });

  protected async sair(): Promise<void> {
    await this.auth.sair();
    await this.router.navigate(['/entrar']);
  }
}
