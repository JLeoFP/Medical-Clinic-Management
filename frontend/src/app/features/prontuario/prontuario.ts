import { afterNextRender, Component, ElementRef, inject, Injector, input, OnInit, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { errosDeCampo } from '../../core/erros/erros-formulario';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { LinkBotao } from '../../shared/ui/link-botao';
import { Campo } from '../../shared/ui/campo';
import { focarPrimeiroErro } from '../../shared/ui/foco';
import { formatarData, hojeIso, horaDe } from '../agenda/datas';
import { rotuloStatus } from '../controles/controles.api';
import { PacientesApi } from '../pacientes/pacientes.api';
import { CorrecaoEvolucao } from './correcao-evolucao';
import { EvolucaoRegistrada, ProntuarioStore, ProximoControle } from './prontuario.api';

const CAMPOS = ['motivo', 'observacoes', 'medicamentos', 'indicacoes'] as const;
const VAZIO = {
  turnoId: '',
  motivo: '',
  observacoes: '',
  medicamentos: '',
  indicacoes: '',
  controle: 'nenhum',
  quantidade: '',
  unidade: 'Meses',
  dataAproximada: '',
};
const opcional = (v: string) => (v.trim() === '' ? null : v.trim());

/** Prontuário do paciente (`/app/pacientes/:id/prontuario`): história clínica e nova evolução; só o Médico (RF-04 a RF-06). */
@Component({
  selector: 'app-prontuario',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, CabecalhoPagina, LinkBotao, CorrecaoEvolucao],
  providers: [ProntuarioStore],
  template: `
    <a appLinkBotao="fantasma" [routerLink]="['/app/pacientes', id()]">← Voltar à ficha</a>
    <app-cabecalho-pagina [titulo]="'Prontuário' + (nome() ? ' de ' + nome() : '')" />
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
      <fieldset class="flex flex-col gap-3">
        <legend class="font-medium">Próximo controle</legend>
        <app-campo para="controle" rotulo="Indicar próximo controle?" [erros]="erroControle() ? [erroControle()!] : []">
          <select
            id="controle"
            [formField]="formulario.controle"
            aria-describedby="controle-erro"
            class="rounded-campo border border-borda p-2"
          >
            <option value="nenhum">Sem próximo controle</option>
            <option value="prazo">Em um prazo (semanas ou meses)</option>
            <option value="data">Em uma data aproximada</option>
          </select>
        </app-campo>
        @if (formulario.controle().value() === 'prazo') {
          <div class="flex flex-wrap gap-3">
            <app-campo para="quantidade" rotulo="Quantidade (1 a 60)">
              <input
                id="quantidade"
                type="text"
                inputmode="numeric"
                autocomplete="off"
                [formField]="formulario.quantidade"
                class="w-24 rounded-campo border border-borda p-2"
              />
            </app-campo>
            <app-campo para="unidade" rotulo="Unidade">
              <select id="unidade" [formField]="formulario.unidade" class="rounded-campo border border-borda p-2">
                <option value="Semanas">Semanas</option>
                <option value="Meses">Meses</option>
              </select>
            </app-campo>
          </div>
        }
        @if (formulario.controle().value() === 'data') {
          <app-campo para="dataAproximada" rotulo="Data aproximada">
            <input
              id="dataAproximada"
              type="date"
              [formField]="formulario.dataAproximada"
              class="rounded-campo border border-borda p-2"
            />
          </app-campo>
        }
      </fieldset>
      <app-aviso [mensagem]="erroGeral()" />
      <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
      @if (registrada(); as r) {
        @if (r.controle; as c) {
          <section aria-labelledby="titulo-controle" class="rounded-campo border border-borda bg-superficie p-3">
            <h3 id="titulo-controle" class="font-medium">Próximo controle registrado</h3>
            <p>Previsto para {{ data(c.dataPrevista) }} · {{ rotuloStatus(c.status) }}</p>
            @if (r.sugestaoAgendamento !== null) {
              @if (r.sugestaoAgendamento.length === 0) {
                <p>Não há horários livres na janela da agenda; a Recepção entrará em contato.</p>
              } @else {
                <p class="mt-1">Sugestão de horários para a Recepção marcar:</p>
                <ul class="list-disc pl-5">
                  @for (h of r.sugestaoAgendamento; track h) {
                    <li>{{ data(h.slice(0, 10)) }} às {{ horaDe(h) }}</li>
                  }
                </ul>
              }
            }
          </section>
        }
      }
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
  /** Erro do bloco "Próximo controle" (validação local ou `proximoControle` da API). */
  protected readonly erroControle = signal<string | null>(null);
  /** Resposta do último registro, com o controle criado e a sugestão de horários. */
  protected readonly registrada = signal<EvolucaoRegistrada | null>(null);
  protected readonly rotuloStatus = rotuloStatus;
  protected readonly data = formatarData;
  /** Evolução em correção (uma por vez). */
  protected readonly editandoId = signal<string | null>(null);
  protected readonly horaDe = horaDe;

  private readonly modelo = signal({ ...VAZIO });

  protected readonly formulario = form(this.modelo, (c) => required(c.motivo, { message: 'Informe o motivo.' }), {
    submission: {
      action: async (campo) => {
        this.erroGeral.set(null);
        this.erroControle.set(null);
        this.sucesso.set(null);
        this.registrada.set(null);
        const v = campo().value();
        const proximo = this.proximoControle(v);
        if (proximo === 'invalido') {
          this.focarErro();
          return undefined;
        }

        try {
          this.registrada.set(
            await this.store.registrar(this.id(), this.auth.usuario()?.medicoId ?? null, {
              turnoId: opcional(v.turnoId),
              motivo: v.motivo.trim(),
              observacoes: opcional(v.observacoes),
              medicamentos: opcional(v.medicamentos),
              indicacoes: opcional(v.indicacoes),
              proximoControle: proximo,
            }),
          );
        } catch (e) {
          const erro = e instanceof ErroApi ? e : new ErroApi(0, null, 'Ocorreu um erro inesperado. Tente novamente.');
          const porCampo = errosDeCampo(erro, CAMPOS, { 'evolucao.turno_invalido': 'turnoId' });
          const doControle = erro.erros['proximoControle']?.[0];
          if (doControle) this.erroControle.set(doControle);
          else if (porCampo.length === 0) this.erroGeral.set(erro.message);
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

  /** Monta o `proximoControle` do formulário; `'invalido'` quando a validação local falha (a mensagem fica em `erroControle`). */
  private proximoControle(v: typeof VAZIO): ProximoControle | null | 'invalido' {
    if (v.controle === 'prazo') {
      const quantidade = Number(v.quantidade);
      if (!Number.isInteger(quantidade) || quantidade < 1 || quantidade > 60) {
        this.erroControle.set('Informe a quantidade do prazo, de 1 a 60.');
        return 'invalido';
      }
      return { quantidade, unidade: v.unidade === 'Semanas' ? 'Semanas' : 'Meses', dataAproximada: null };
    }
    if (v.controle === 'data') {
      if (!v.dataAproximada || v.dataAproximada < hojeIso()) {
        this.erroControle.set('Informe uma data aproximada de hoje em diante.');
        return 'invalido';
      }
      return { quantidade: null, unidade: null, dataAproximada: v.dataAproximada };
    }
    return null;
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
