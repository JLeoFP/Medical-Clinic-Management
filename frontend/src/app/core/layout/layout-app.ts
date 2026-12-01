import { BreakpointObserver } from '@angular/cdk/layout';
import { afterNextRender, Component, computed, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  LucideCalendarDays,
  LucideChartColumn,
  LucideClipboardList,
  LucideHouse,
  LucideIcon,
  LucideListChecks,
  LucideLogOut,
  LucideMenu,
  LucideReceipt,
  LucideSettings,
  LucideStethoscope,
  LucideTags,
  LucideUserCog,
  LucideUsers,
  LucideWallet,
  LucideDynamicIcon,
} from '@lucide/angular';
import { filter, map } from 'rxjs';
import { AuthStore } from '../auth/auth.store';

/** Item de navegação visível apenas aos perfis informados. */
export interface ItemNavegacao {
  rota: string;
  rotulo: string;
  perfis: readonly string[];
  /** Frase curta exibida no atalho do início. */
  descricao: string;
  /** Ícone decorativo (`aria-hidden`); o item é anunciado pelo rótulo. */
  icone: LucideIcon;
  /** Agrupa os atalhos do início. */
  grupo: 'operacao' | 'administracao';
  /** Só fica ativo na rota exata (evita `/app/controles` ativo em `/app/controles/todos`). */
  exato?: boolean;
}

const INTERNOS = ['Administrador', 'Medico', 'Recepcao'] as const;

/** Navegação por perfil (a API reaplica a autorização; aqui é só UX). */
export const NAVEGACAO: readonly ItemNavegacao[] = [
  {
    rota: '/app/inicio',
    descricao: 'Resumo do seu dia na clínica',
    rotulo: 'Início',
    perfis: INTERNOS,
    grupo: 'operacao',
    icone: LucideHouse,
  },
  {
    rota: '/app/pacientes',
    descricao: 'Buscar e cadastrar pacientes',
    rotulo: 'Pacientes',
    perfis: INTERNOS,
    grupo: 'operacao',
    icone: LucideUsers,
  },
  {
    rota: '/app/agenda',
    descricao: 'Marcar e acompanhar turnos',
    rotulo: 'Agenda',
    perfis: INTERNOS,
    grupo: 'operacao',
    icone: LucideCalendarDays,
  },
  {
    rota: '/app/controles',
    descricao: 'Contatar pacientes com controle a vencer',
    rotulo: 'Controles',
    perfis: ['Administrador', 'Recepcao'],
    grupo: 'operacao',
    icone: LucideClipboardList,
    exato: true,
  },
  {
    rota: '/app/controles/todos',
    descricao: 'Consultar todos os controles futuros',
    rotulo: 'Todos os controles',
    perfis: INTERNOS,
    grupo: 'operacao',
    icone: LucideListChecks,
  },
  {
    rota: '/app/cobrancas',
    descricao: 'Cobrar turnos e estornar pagamentos',
    rotulo: 'Cobranças',
    perfis: ['Administrador', 'Recepcao'],
    grupo: 'operacao',
    icone: LucideReceipt,
  },
  {
    rota: '/app/caixa',
    descricao: 'Conferir e fechar o caixa do dia',
    rotulo: 'Caixa',
    perfis: ['Administrador', 'Recepcao'],
    grupo: 'operacao',
    icone: LucideWallet,
  },
  {
    rota: '/app/relatorios',
    descricao: 'Faturamento e indicadores',
    rotulo: 'Relatórios',
    perfis: ['Administrador'],
    grupo: 'operacao',
    icone: LucideChartColumn,
  },
  {
    rota: '/app/admin/usuarios',
    descricao: 'Gerenciar usuários internos',
    rotulo: 'Usuários',
    perfis: ['Administrador'],
    grupo: 'administracao',
    icone: LucideUserCog,
  },
  {
    rota: '/app/admin/medicos',
    descricao: 'Médicos e agendas',
    rotulo: 'Médicos',
    perfis: ['Administrador'],
    grupo: 'administracao',
    icone: LucideStethoscope,
  },
  {
    rota: '/app/admin/tipos-atendimento',
    descricao: 'Tipos de atendimento e valores',
    rotulo: 'Tipos de atendimento',
    perfis: ['Administrador'],
    grupo: 'administracao',
    icone: LucideTags,
  },
  {
    rota: '/app/admin/parametros',
    descricao: 'Parâmetros da clínica',
    rotulo: 'Parâmetros',
    perfis: ['Administrador'],
    grupo: 'administracao',
    icone: LucideSettings,
  },
];

const ROTULOS_PERFIL: Record<string, string> = {
  Administrador: 'Administrador',
  Medico: 'Médico',
  Recepcao: 'Recepção',
};

/**
 * Layout base da área interna (`/app`), carregado sob demanda: menu lateral escuro fixo a partir de 768 px e
 * gaveta abaixo disso (DT-50). Fechada, a gaveta fica `inert` para sair da ordem de tabulação.
 */
@Component({
  selector: 'app-layout-app',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, LucideDynamicIcon, LucideLogOut, LucideMenu],
  host: { '(document:keydown.escape)': 'fechar()' },
  template: `
    <a href="#conteudo" class="sr-only focus:not-sr-only focus:absolute focus:z-50 focus:m-2 focus:bg-white focus:p-2">
      Ir para o conteúdo
    </a>
    <div class="min-h-screen md:flex">
      @if (aberto()) {
        <div class="fixed inset-0 z-30 bg-texto/50 md:hidden" aria-hidden="true" (click)="fechar()"></div>
      }
      <aside
        #menu
        id="menu-principal"
        class="fixed inset-y-0 left-0 z-40 flex w-64 flex-col bg-menu text-menu-texto transition-transform md:sticky md:top-0 md:h-screen md:shrink-0 md:translate-x-0"
        [class.-translate-x-full]="!aberto()"
        [attr.inert]="estreito() && !aberto() ? '' : null"
      >
        <p class="px-5 py-6 font-titulo text-lg leading-tight font-bold">
          Clínica Médica <span class="block text-marca-300">Futura</span>
        </p>
        <nav aria-label="Principal" class="flex-1 overflow-y-auto px-3">
          <ul class="flex flex-col gap-1">
            @for (item of itens(); track item.rota) {
              <li>
                <a
                  [routerLink]="item.rota"
                  routerLinkActive="border-marca-300 bg-marca-600 font-semibold text-white"
                  ariaCurrentWhenActive="page"
                  [routerLinkActiveOptions]="{ exact: item.exato ?? false }"
                  class="flex min-h-11 items-center gap-3 rounded-botao border-l-4 border-transparent px-3 py-2 text-menu-texto hover:bg-white/10"
                >
                  <svg [lucideIcon]="item.icone" aria-hidden="true" class="size-5 shrink-0"></svg>
                  {{ item.rotulo }}
                </a>
              </li>
            }
          </ul>
        </nav>
        <div class="border-t border-menu-suave/30 p-3">
          <button
            type="button"
            class="flex min-h-11 w-full items-center gap-3 rounded-botao px-3 py-2 text-menu-suave hover:bg-white/10 hover:text-menu-texto"
            (click)="sair()"
          >
            <svg lucideLogOut aria-hidden="true" class="size-5 shrink-0"></svg>
            Sair
          </button>
        </div>
      </aside>
      <div class="min-w-0 flex-1" [attr.inert]="estreito() && aberto() ? '' : null">
        <header class="flex items-center gap-3 border-b border-borda bg-superficie px-4 py-2">
          <button
            #botaoMenu
            type="button"
            class="flex min-h-11 items-center gap-2 rounded-botao border border-borda-campo px-3 md:hidden"
            aria-controls="menu-principal"
            [attr.aria-expanded]="aberto()"
            (click)="abrir()"
          >
            <svg lucideMenu aria-hidden="true" class="size-5"></svg>
            Menu
          </button>
          <span class="font-titulo font-bold md:hidden">Clínica Médica Futura</span>
          <div class="ml-auto text-right leading-tight">
            <p class="font-medium">{{ auth.usuario()?.nome }}</p>
            @if (perfil() !== auth.usuario()?.nome) {
              <p class="text-sm text-texto-suave">{{ perfil() }}</p>
            }
          </div>
        </header>
        <main id="conteudo" class="mx-auto max-w-5xl p-4" tabindex="-1">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
})
export class LayoutApp {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly menu = viewChild<ElementRef<HTMLElement>>('menu');
  private readonly botaoMenu = viewChild<ElementRef<HTMLButtonElement>>('botaoMenu');

  /** Gaveta aberta (só tem efeito abaixo de 768 px). */
  protected readonly aberto = signal(false);
  protected readonly estreito = toSignal(
    inject(BreakpointObserver)
      .observe('(max-width: 767px)')
      .pipe(map((r) => r.matches)),
    { initialValue: false },
  );

  protected readonly itens = computed(() => {
    const perfis = this.auth.usuario()?.perfis ?? [];
    return NAVEGACAO.filter((i) => i.perfis.some((p) => perfis.includes(p)));
  });

  protected readonly perfil = computed(() => {
    const p = this.auth.usuario()?.perfis[0] ?? '';
    return ROTULOS_PERFIL[p] ?? p;
  });

  constructor() {
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd)).subscribe(() => this.fechar());
  }

  /** Abre a gaveta e leva o foco ao primeiro item (o restante da página fica `inert` enquanto ela está aberta). */
  protected abrir(): void {
    this.aberto.set(true);
    afterNextRender(() => this.menu()?.nativeElement.querySelector<HTMLElement>('a, button')?.focus(), {
      injector: this.injector,
    });
  }

  /** Fecha a gaveta e devolve o foco ao botão "Menu" (após renderizar, quando a página deixa de ser `inert`). */
  protected fechar(): void {
    if (!this.aberto()) return;
    this.aberto.set(false);
    afterNextRender(() => this.botaoMenu()?.nativeElement.focus(), { injector: this.injector });
  }

  protected async sair(): Promise<void> {
    await this.auth.sair();
    await this.router.navigate(['/entrar']);
  }
}
