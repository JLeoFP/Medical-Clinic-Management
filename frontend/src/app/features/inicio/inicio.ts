import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { Aviso } from '../../shared/ui/aviso';
import { hojeIso, horaDe } from '../agenda/datas';
import { IndicadoresControlesBloco } from '../controles/indicadores-controles';
import { ListaTrabalho } from '../controles/lista-trabalho';
import { mensagem, Turno, TurnosApi } from '../agenda/turnos.api';

/** Página inicial: o Médico vê os turnos de hoje com acesso ao prontuário; a Recepção, a lista de trabalho de controles; o Administrador, os indicadores dos controles. */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, Aviso, IndicadoresControlesBloco, ListaTrabalho],
  template: `
    <h1 class="text-2xl font-semibold">Início</h1>
    @if (medicoId()) {
      <section aria-labelledby="titulo-turnos" class="mt-4">
        <h2 id="titulo-turnos" class="text-xl font-semibold">Seus turnos de hoje</h2>
        <app-aviso [mensagem]="erro()" />
        @if (carregando()) {
          <p role="status">Carregando…</p>
        } @else if (turnos().length === 0 && !erro()) {
          <p>Nenhum turno para hoje.</p>
        } @else {
          <ul class="mt-2 flex flex-col gap-2">
            @for (t of turnos(); track t.id) {
              <li class="flex items-center justify-between gap-3 rounded-campo border border-borda bg-superficie p-3">
                <span>
                  <span class="font-medium">{{ horaDe(t.inicio) }}</span> · {{ t.pacienteNome }} ·
                  {{ t.tipoAtendimentoNome }}
                  @if (t.status !== 'Agendado') {
                    <span class="text-sm">({{ t.status }})</span>
                  }
                </span>
                @if (t.status !== 'Cancelado') {
                  <a [routerLink]="['/app/pacientes', t.pacienteId, 'prontuario']" class="underline"
                    >Abrir prontuário</a
                  >
                }
              </li>
            }
          </ul>
        }
      </section>
    }
    @if (ehAdministrador()) {
      <div class="mt-4"><app-indicadores-controles /></div>
    }
    @if (ehRecepcao()) {
      <div class="mt-4"><app-lista-trabalho /></div>
    }
  `,
})
export class Inicio implements OnInit {
  private readonly api = inject(TurnosApi);
  private readonly auth = inject(AuthStore);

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
