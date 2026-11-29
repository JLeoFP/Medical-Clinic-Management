import { afterNextRender, Component, ElementRef, inject, Injector, input, OnInit, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { formatarData, horaDe } from '../agenda/datas';
import { PacientesApi } from '../pacientes/pacientes.api';
import { CorrecaoEvolucao } from './correcao-evolucao';
import { ProntuarioStore } from './prontuario.api';

const CAMPOS = ['motivo', 'observacoes', 'medicamentos', 'indicacoes'] as const;
const VAZIO = { turnoId: '', motivo: '', observacoes: '', medicamentos: '', indicacoes: '' };
const opcional = (v: string) => (v.trim() === '' ? null : v.trim());

/** Prontuário do paciente (`/app/pacientes/:id/prontuario`): história clínica e nova evolução; só o Médico (RF-04 a RF-06). */
@Component({
  selector: 'app-prontuario',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, CorrecaoEvolucao],
  providers: [ProntuarioStore],
  template: `
    <a [routerLink]="['/app/pacientes', id()]" class="underline">← Voltar à ficha</a>
    <h1 class="mt-4 text-2xl font-semibold">Prontuário{{ nome() ? ' de ' + nome() : '' }}</h1>
    <app-aviso [mensagem]="store.erro()" />

    <section aria-labelledby="titulo-historia" class="mt-6">
      <h2 id="titulo-historia" class="text-xl font-semibold">História clínica</h2>
      <!-- A lista permanece durante as recargas: destruí-la descartaria o formulário de correção antes de ele emitir "salvo". -->
      @if (store.carregando() && store.evolucoes().length === 0) {
        <p role="status">Carregando…</p>
      } @else if (store.evolucoes().length === 0) {
        <p>Nenhuma evolução registrada.</p>
      } @else {
        <ol class="mt-2 flex flex-col gap-4">
          @for (e of store.evolucoes(); track e.id) {
            <li class="rounded-campo border border-borda bg-superficie p-3">
              <p class="font-medium">
                <time [attr.datetime]="e.dataAtendimento">{{ dataHora(e.dataAtendimento) }}</time>
                · {{ e.medicoNome }}
              </p>
              @if (editandoId() === e.id) {
                <app-correcao-evolucao
                  [evolucao]="e"
                  [pacienteId]="id()"
                  (salvo)="aoCorrigir()"
                  (cancelado)="editandoId.set(null)"
                />
              } @else {
                <p class="mt-1"><span class="font-medium">Motivo:</span> {{ e.motivo }}</p>
                @if (e.observacoes) {
                  <p><span class="font-medium">Observações:</span> {{ e.observacoes }}</p>
                }
                @if (e.medicamentos) {
                  <p><span class="font-medium">Medicamentos:</span> {{ e.medicamentos }}</p>
                }
                @if (e.indicacoes) {
                  <p><span class="font-medium">Indicações:</span> {{ e.indicacoes }}</p>
                }
                @if (ehAutor(e.medicoId)) {
                  <div class="mt-2">
                    <app-botao variante="secundario" (clicar)="editandoId.set(e.id)">
                      Corrigir<span class="sr-only"> evolução de {{ dataHora(e.dataAtendimento) }}</span>
                    </app-botao>
                  </div>
                }
              }
            </li>
          }
        </ol>
      }
    </section>

    <form
      [formRoot]="formulario"
      class="mt-8 flex max-w-3xl flex-col gap-4"
      novalidate
      (submit)="aoEnviar()"
      aria-labelledby="titulo-nova"
    >
      <h2 id="titulo-nova" class="text-xl font-semibold">Nova evolução</h2>
      @if (store.turnosDeHoje().length > 0) {
        <app-campo para="turnoId" rotulo="Turno de hoje (opcional)" [erros]="mensagens(formulario.turnoId())">
          <select
            id="turnoId"
            [formField]="formulario.turnoId"
            aria-describedby="turnoId-erro"
            class="rounded-campo border border-borda p-2"
          >
            <option value="">Sem vínculo com turno</option>
            @for (t of store.turnosDeHoje(); track t.id) {
              <option [value]="t.id">{{ horaDe(t.inicio) }} · {{ t.tipoAtendimentoNome }}</option>
            }
          </select>
        </app-campo>
      }
      <app-campo para="motivo" rotulo="Motivo da consulta" [erros]="mensagens(formulario.motivo())">
        <input
          id="motivo"
          type="text"
          autocomplete="off"
          [formField]="formulario.motivo"
          aria-describedby="motivo-erro"
          class="rounded-campo border border-borda p-2"
        />
      </app-campo>
      <app-campo para="observacoes" rotulo="Observações (opcional)" [erros]="mensagens(formulario.observacoes())">
        <textarea
          id="observacoes"
          rows="3"
          [formField]="formulario.observacoes"
          aria-describedby="observacoes-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-campo para="medicamentos" rotulo="Medicamentos (opcional)" [erros]="mensagens(formulario.medicamentos())">
        <textarea
          id="medicamentos"
          rows="2"
          [formField]="formulario.medicamentos"
          aria-describedby="medicamentos-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-campo para="indicacoes" rotulo="Indicações (opcional)" [erros]="mensagens(formulario.indicacoes())">
        <textarea
          id="indicacoes"
          rows="2"
          [formField]="formulario.indicacoes"
          aria-describedby="indicacoes-erro"
          class="rounded-campo border border-borda p-2"
        ></textarea>
      </app-campo>
      <app-aviso [mensagem]="erroGeral()" />
      <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
      <div><app-botao tipo="submit" [carregando]="formulario().submitting()">Registrar evolução</app-botao></div>
    </form>
  `,
})
export class Prontuario implements OnInit {
  protected readonly store = inject(ProntuarioStore);
  private readonly pacientes = inject(PacientesApi);
  private readonly auth = inject(AuthStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Id do paciente da rota (`withComponentInputBinding`). */
  readonly id = input.required<string>();

  protected readonly nome = signal('');
  protected readonly erroGeral = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);
  /** Evolução em correção (uma por vez). */
  protected readonly editandoId = signal<string | null>(null);
  protected readonly horaDe = horaDe;

  private readonly modelo = signal({ ...VAZIO });

  protected readonly formulario = form(this.modelo, (c) => required(c.motivo, { message: 'Informe o motivo.' }), {
    submission: {
      action: async (campo) => {
        this.erroGeral.set(null);
        this.sucesso.set(null);
        const v = campo().value();
        try {
          await this.store.registrar(this.id(), this.auth.usuario()?.medicoId ?? null, {
            turnoId: opcional(v.turnoId),
            motivo: v.motivo.trim(),
            observacoes: opcional(v.observacoes),
            medicamentos: opcional(v.medicamentos),
            indicacoes: opcional(v.indicacoes),
          });
        } catch (e) {
          const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
          const porCampo = errosDeCampo(erro, CAMPOS, { 'evolucao.turno_invalido': 'turnoId' });
          if (porCampo.length === 0) this.erroGeral.set(erro.message);
          this.focarErro();
          return porCampo.length > 0
            ? porCampo.map((x) => ({
                fieldTree: (campo as unknown as Record<string, never>)[x.campo],
                kind: 'server',
                message: x.message,
              }))
            : undefined;
        }
        this.modelo.set({ ...VAZIO });
        campo().reset();
        this.sucesso.set('Evolução registrada.');
        return undefined;
      },
    },
  });

  async ngOnInit(): Promise<void> {
    const carregarNome = this.pacientes
      .obter(this.id())
      .then((p) => this.nome.set(`${p.nome} ${p.sobrenome}`))
      .catch(() => undefined); // o nome é só contexto; a falha relevante aparece na história
    await Promise.all([this.store.carregar(this.id(), this.auth.usuario()?.medicoId ?? null), carregarNome]);
  }

  /** Só o médico autor corrige a própria evolução (a API reaplica a regra). */
  protected ehAutor(medicoId: string): boolean {
    return medicoId === this.auth.usuario()?.medicoId;
  }

  protected aoCorrigir(): void {
    this.editandoId.set(null);
    this.sucesso.set('Evolução corrigida.');
  }

  /** `2026-11-23T08:30:00-03:00` → `23/11/2026 08:30` (já no fuso da clínica). */
  protected dataHora(iso: string): string {
    return `${formatarData(iso.slice(0, 10))} ${horaDe(iso)}`;
  }

  /** Após um envio inválido, leva o foco ao primeiro campo com erro. */
  protected aoEnviar(): void {
    this.focarErro();
  }

  private focarErro(): void {
    afterNextRender(() => focarPrimeiroErro(this.host.nativeElement), { injector: this.injector });
  }

  /** Mensagens do campo; só aparecem depois que o usuário interage ou tenta enviar. */
  protected mensagens(estado: { touched(): boolean; errors(): readonly { message?: string }[] }): string[] {
    return estado.touched()
      ? estado
          .errors()
          .map((e) => e.message ?? '')
          .filter(Boolean)
      : [];
  }
}
