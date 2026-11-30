import { LiveAnnouncer } from '@angular/cdk/a11y';
import { Component, inject, OnInit, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ErroApi } from '../../core/erros/erro-api';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { formatarData, horaDe } from '../agenda/datas';
import { mensagem, OpcaoMedico, TurnosApi } from '../agenda/turnos.api';
import { PortalApi, TipoPortal } from './portal.api';
import { SeletorHorario } from './seletor-horario';

type Passo = 'escolha' | 'horario' | 'confirmacao';

/**
 * Marcação de turno (`/portal/turnos/novo`, RF-22, HU-06) em três passos: médico e tipo, data e horário, confirmação.
 * A SPA só reflete as regras; janela, grade e unicidade do horário são validadas no servidor.
 */
@Component({
  selector: 'app-novo-turno',
  imports: [RouterLink, Aviso, Botao, Campo, SeletorHorario, CabecalhoPagina, Cartao, LinkBotao],
  template: `
    <section aria-labelledby="titulo-novo">
      <app-cabecalho-pagina titulo="Marcar turno" idTitulo="titulo-novo" [subtitulo]="'Passo ' + numero() + ' de 3'" />
      <app-aviso [mensagem]="erro()" />

      <app-cartao>
        @switch (passo()) {
          @case ('escolha') {
            <div class="flex flex-col gap-4">
              <app-campo para="medico" rotulo="Médico">
                <select
                  id="medico"
                  class="rounded-campo border border-borda p-2"
                  (change)="medicoId.set($any($event.target).value)"
                >
                  <option value="">Selecione…</option>
                  @for (m of medicos(); track m.id) {
                    <option [value]="m.id" [selected]="m.id === medicoId()">
                      {{ m.nome }} — {{ m.especialidade }}
                    </option>
                  }
                </select>
              </app-campo>
              <app-campo para="tipo" rotulo="Tipo de atendimento">
                <select
                  id="tipo"
                  class="rounded-campo border border-borda p-2"
                  (change)="tipoId.set($any($event.target).value)"
                >
                  <option value="">Selecione…</option>
                  @for (t of tipos(); track t.id) {
                    <option [value]="t.id" [selected]="t.id === tipoId()">{{ t.nome }}</option>
                  }
                </select>
              </app-campo>
              <div class="flex gap-2">
                <a routerLink="/portal/turnos" appLinkBotao="secundario">Voltar</a>
                <app-botao [desabilitado]="!medicoId() || !tipoId()" (clicar)="ir('horario')">Continuar</app-botao>
              </div>
            </div>
          }
          @case ('confirmacao') {
            <dl class="mb-4 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1">
              <dt class="font-medium">Médico</dt>
              <dd>{{ nomeMedico() }}</dd>
              <dt class="font-medium">Atendimento</dt>
              <dd>{{ nomeTipo() }}</dd>
              <dt class="font-medium">Quando</dt>
              <dd>{{ quando() }}</dd>
            </dl>
            <div class="flex gap-2">
              <app-botao variante="secundario" (clicar)="ir('horario')">Voltar</app-botao>
              <app-botao [carregando]="enviando()" (clicar)="confirmar()">Confirmar turno</app-botao>
            </div>
          }
        }

        <!-- Fica no DOM entre os passos para a data escolhida sobreviver a "Voltar" e ao recarregar após um 409. -->
        <div [hidden]="passo() !== 'horario'">
          <div class="flex flex-col gap-4">
            <app-seletor-horario #seletor [medicoId]="medicoId()" (horario)="inicio.set($event)" />
            <div class="flex gap-2">
              <app-botao variante="secundario" (clicar)="ir('escolha')">Voltar</app-botao>
              <app-botao [desabilitado]="!inicio()" (clicar)="ir('confirmacao')">Continuar</app-botao>
            </div>
          </div>
        </div>
      </app-cartao>
    </section>
  `,
})
export class NovoTurno implements OnInit {
  private readonly turnosApi = inject(TurnosApi);
  private readonly portal = inject(PortalApi);
  private readonly router = inject(Router);
  private readonly anunciador = inject(LiveAnnouncer);
  private readonly titulo = viewChild(CabecalhoPagina);
  private readonly seletor = viewChild<SeletorHorario>('seletor');

  protected readonly passo = signal<Passo>('escolha');
  protected readonly medicos = signal<OpcaoMedico[]>([]);
  protected readonly tipos = signal<TipoPortal[]>([]);
  protected readonly medicoId = signal('');
  protected readonly tipoId = signal('');
  protected readonly inicio = signal<string | null>(null);
  protected readonly erro = signal<string | null>(null);
  protected readonly enviando = signal(false);

  async ngOnInit(): Promise<void> {
    try {
      const [medicos, tipos] = await Promise.all([this.turnosApi.medicos(), this.portal.tipos()]);
      this.medicos.set(medicos);
      this.tipos.set(tipos);
    } catch (e) {
      this.erro.set(mensagem(e));
    }
  }

  protected numero = () => ({ escolha: 1, horario: 2, confirmacao: 3 })[this.passo()];
  protected nomeMedico = () => this.medicos().find((m) => m.id === this.medicoId())?.nome ?? '';
  protected nomeTipo = () => this.tipos().find((t) => t.id === this.tipoId())?.nome ?? '';
  protected quando = () => {
    const i = this.inicio();
    return i ? `${formatarData(i.slice(0, 10))} às ${horaDe(i)}` : '';
  };

  /** Troca de passo, devolve o foco ao título e anuncia a mudança a leitores de tela. */
  protected ir(passo: Passo): void {
    this.erro.set(null);
    this.passo.set(passo);
    void this.anunciador.announce(`Passo ${this.numero()} de 3`, 'polite');
    setTimeout(() => this.titulo()?.focar());
  }

  protected async confirmar(): Promise<void> {
    const inicio = this.inicio();
    if (!inicio) return;
    this.enviando.set(true);
    this.erro.set(null);
    try {
      await this.portal.marcar(this.medicoId(), this.tipoId(), inicio);
      await this.router.navigate(['/portal/turnos']);
    } catch (e) {
      if (e instanceof ErroApi && e.code === 'turno.horario_ocupado') {
        // Alguém tomou o horário: volta à escolha e recarrega os horários livres.
        this.inicio.set(null);
        this.ir('horario');
        this.erro.set('Esse horário acabou de ser ocupado. Escolha outro.');
        setTimeout(() => void this.seletor()?.recarregar());
      } else {
        this.erro.set(mensagem(e));
      }
    } finally {
      this.enviando.set(false);
    }
  }
}
