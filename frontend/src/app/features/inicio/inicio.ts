import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideArrowRight, LucideDynamicIcon } from '@lucide/angular';
import { AuthStore } from '../../core/auth/auth.store';
import { NAVEGACAO } from '../../core/layout/layout-app';
import { Aviso } from '../../shared/ui/aviso';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { hojeIso, horaDe } from '../agenda/datas';
import { IndicadoresControlesBloco } from '../controles/indicadores-controles';
import { ListaTrabalho } from '../controles/lista-trabalho';
import { mensagem, Turno, TurnosApi } from '../agenda/turnos.api';

/**
 * Página inicial: boas-vindas, atalhos para as áreas do perfil e os blocos de trabalho. O Médico vê os turnos de
 * hoje com acesso ao prontuário; a Recepção, a lista de trabalho de controles; o Administrador, os indicadores.
 */
@Component({
  selector: 'app-inicio',
  imports: [
    RouterLink,
    LucideArrowRight,
    LucideDynamicIcon,
    Aviso,
    Cartao,
    LinkBotao,
    IndicadoresControlesBloco,
    ListaTrabalho,
  ],
  template: `
    <h1 class="sr-only">Início</h1>
    <section
      aria-labelledby="boas-vindas"
      class="mb-6 rounded-cartao border border-borda bg-gradient-to-r from-marca-50 to-superficie p-6 shadow-cartao sm:p-8"
    >
      <p id="boas-vindas" class="font-titulo text-2xl font-bold sm:text-3xl">
        Olá, <span class="text-marca-700">{{ nome() }}</span>
      </p>
      <div class="mt-3 h-1 w-16 rounded bg-marca-600"></div>
      <p class="mt-3 max-w-xl text-texto-suave">
        Na Clínica Médica Futura trabalhamos para oferecer sempre a melhor atenção aos pacientes, com cuidado e
        tecnologia.
      </p>
    </section>

    <nav aria-label="Atalhos" class="mb-6 flex flex-col gap-6">
      @for (g of grupos(); track g.chave) {
        <section>
          @if (g.titulo) {
            <h2 class="mb-2 font-titulo text-lg font-semibold">{{ g.titulo }}</h2>
          }
          <ul class="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            @for (a of g.itens; track a.rota) {
              <li>
                <a
                  [routerLink]="a.rota"
                  class="flex h-full min-h-11 items-center gap-3 rounded-cartao border border-borda bg-superficie p-4 shadow-cartao hover:bg-marca-50"
                >
                  <svg [lucideIcon]="a.icone" aria-hidden="true" class="size-8 shrink-0 text-marca-600"></svg>
                  <span class="grow">
                    <span class="block font-semibold">{{ a.rotulo }}</span>
                    <span class="block text-sm text-texto-suave">{{ a.descricao }}</span>
                  </span>
                  <svg lucideArrowRight aria-hidden="true" class="size-5 shrink-0 text-marca-700"></svg>
                </a>
              </li>
            }
          </ul>
        </section>
      }
    </nav>

    @if (medicoId()) {
      <app-cartao titulo="Seus turnos de hoje">
        <app-aviso [mensagem]="erro()" />
        @if (carregando()) {
          <p role="status">Carregando…</p>
        } @else if (turnos().length === 0 && !erro()) {
          <p>Nenhum turno para hoje.</p>
        } @else {
          <ul class="mt-2 flex flex-col gap-2">
            @for (t of turnos(); track t.id) {
              <li class="flex flex-wrap items-center justify-between gap-3 rounded-campo border border-borda p-3">
                <span>
                  <span class="font-medium">{{ horaDe(t.inicio) }}</span> · {{ t.pacienteNome }} ·
                  {{ t.tipoAtendimentoNome }}
                  @if (t.status !== 'Agendado') {
                    <span class="text-sm">({{ t.status }})</span>
                  }
                </span>
                @if (t.status !== 'Cancelado') {
                  <a appLinkBotao="secundario" [routerLink]="['/app/pacientes', t.pacienteId, 'prontuario']"
                    >Abrir prontuário</a
                  >
                }
              </li>
            }
          </ul>
        }
      </app-cartao>
    }
    @if (ehAdministrador()) {
      <app-cartao class="mt-4"><app-indicadores-controles /></app-cartao>
    }
    @if (ehRecepcao()) {
      <app-cartao class="mt-4"><app-lista-trabalho /></app-cartao>
    }
  `,
})
export class Inicio implements OnInit {
  private readonly api = inject(TurnosApi);
  private readonly auth = inject(AuthStore);

  protected readonly nome = computed(() => this.auth.usuario()?.nome ?? '');
  /** Atalhos: os itens do menu permitidos ao perfil, menos o próprio início (mesma regra do menu). */
  protected readonly atalhos = computed(() => {
    const perfis = this.auth.usuario()?.perfis ?? [];
    return NAVEGACAO.filter((i) => i.rota !== '/app/inicio' && i.perfis.some((p) => perfis.includes(p)));
  });
  /** Atalhos por grupo; os títulos "Operação" e "Administração" só aparecem quando há itens nos dois. */
  protected readonly grupos = computed(() => {
    const itens = this.atalhos();
    const operacao = itens.filter((i) => i.grupo === 'operacao');
    const administracao = itens.filter((i) => i.grupo === 'administracao');
    const ambos = operacao.length > 0 && administracao.length > 0;
    return [
      { chave: 'operacao', titulo: ambos ? 'Operação' : null, itens: operacao },
      { chave: 'administracao', titulo: ambos ? 'Administração' : null, itens: administracao },
    ].filter((g) => g.itens.length > 0);
  });
  protected readonly medicoId = computed(() => this.auth.usuario()?.medicoId ?? null);
  protected readonly ehRecepcao = computed(() => (this.auth.usuario()?.perfis ?? []).includes('Recepcao'));
  protected readonly ehAdministrador = computed(() => (this.auth.usuario()?.perfis ?? []).includes('Administrador'));
  protected readonly turnos = signal<Turno[]>([]);
  protected readonly carregando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly horaDe = horaDe;

  async ngOnInit(): Promise<void> {
    const medicoId = this.medicoId();
    if (!medicoId) return;
    this.carregando.set(true);
    try {
      const hoje = hojeIso();
      this.turnos.set(await this.api.listar(hoje, hoje, medicoId));
    } catch (e) {
      this.erro.set(mensagem(e));
    } finally {
      this.carregando.set(false);
    }
  }
}
