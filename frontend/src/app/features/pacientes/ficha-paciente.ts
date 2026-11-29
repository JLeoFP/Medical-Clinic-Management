import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { ErroApi } from '../../core/erros/erro-api';
import { CpfPipe, TelefonePipe } from '../../shared/pipes/formatos';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { rotuloStatus } from '../controles/controles.api';
import { PacienteFicha, PacientesApi } from './pacientes.api';
import { PacienteForm } from './paciente-form';

/** Ficha do paciente (`/app/pacientes/:id`): dados pessoais e idade, sem conteúdo clínico (RF-02a, RNF-01). */
@Component({
  selector: 'app-ficha-paciente',
  imports: [RouterLink, DatePipe, CpfPipe, TelefonePipe, Aviso, Botao, PacienteForm],
  template: `
    <a routerLink="/app/pacientes" class="underline">← Voltar à busca</a>
    <app-aviso [mensagem]="erro()" />
    @if (ficha(); as f) {
      @if (editando()) {
        <app-paciente-form [paciente]="f" (salvo)="aoSalvar($event)" (cancelado)="editando.set(false)" />
      } @else {
        <div class="mt-4 flex items-center justify-between gap-3">
          <h1 class="text-2xl font-semibold">{{ f.nome }} {{ f.sobrenome }}</h1>
          <div class="flex gap-2">
            @if (ehMedico()) {
              <a
                [routerLink]="['/app/pacientes', f.id, 'prontuario']"
                class="rounded-campo bg-marca-600 px-4 py-2 font-medium text-white"
              >
                Prontuário
              </a>
            }
            @if (podeEditar()) {
              <app-botao (clicar)="editando.set(true)">Editar dados</app-botao>
            }
          </div>
        </div>
        <app-aviso tipo="sucesso" [mensagem]="sucesso()" />
        <dl class="mt-4 grid grid-cols-1 gap-x-8 gap-y-2 md:grid-cols-2">
          <div>
            <dt class="font-medium">Idade</dt>
            <dd>{{ f.idade }} {{ f.idade === 1 ? 'ano' : 'anos' }}</dd>
          </div>
          <div>
            <dt class="font-medium">Data de nascimento</dt>
            <dd>{{ f.dataNascimento | date: 'dd/MM/yyyy' }}</dd>
          </div>
          <div>
            <dt class="font-medium">Sexo</dt>
            <dd>{{ f.sexo }}</dd>
          </div>
          <div>
            <dt class="font-medium">CPF</dt>
            <dd>{{ f.cpf | cpf }}</dd>
          </div>
          <div>
            <dt class="font-medium">E-mail</dt>
            <dd>{{ f.email }}</dd>
          </div>
          <div>
            <dt class="font-medium">Telefone</dt>
            <dd>{{ f.telefone | telefone }}</dd>
          </div>
          <div>
            <dt class="font-medium">Telefone de familiar</dt>
            <dd>{{ f.telefoneFamiliar ? (f.telefoneFamiliar | telefone) : '—' }}</dd>
          </div>
          <div>
            <dt class="font-medium">Obra social</dt>
            <dd>{{ f.obraSocial ?? '—' }}</dd>
          </div>
          <div>
            <dt class="font-medium">Endereço</dt>
            <dd>{{ f.logradouro }}, {{ f.numero }}{{ f.complemento ? ' — ' + f.complemento : '' }} · {{ f.bairro }}</dd>
          </div>
          <div>
            <dt class="font-medium">Próximo controle</dt>
            <dd>
              @if (f.proximoControle; as c) {
                {{ c.dataPrevista | date: 'dd/MM/yyyy' }} · {{ rotuloStatus(c.status) }}
              } @else {
                Nenhum controle futuro registrado.
              }
            </dd>
          </div>
        </dl>
      }
    }
  `,
})
export class FichaPaciente implements OnInit {
  private readonly api = inject(PacientesApi);
  private readonly auth = inject(AuthStore);

  /** Id da rota (`withComponentInputBinding`). */
  readonly id = input.required<string>();

  protected readonly ficha = signal<PacienteFicha | null>(null);
  protected readonly editando = signal(false);
  protected readonly erro = signal<string | null>(null);
  protected readonly sucesso = signal<string | null>(null);
  protected readonly podeEditar = computed(() =>
    (this.auth.usuario()?.perfis ?? []).some((p) => p === 'Administrador' || p === 'Recepcao'),
  );

  protected readonly rotuloStatus = rotuloStatus;
  protected readonly ehMedico = computed(() => (this.auth.usuario()?.perfis ?? []).includes('Medico'));

  async ngOnInit(): Promise<void> {
    try {
      this.ficha.set(await this.api.obter(this.id()));
    } catch (e) {
      this.erro.set(e instanceof ErroApi ? e.message : 'Ocorreu um erro inesperado. Tente novamente.');
    }
  }

  protected aoSalvar(ficha: PacienteFicha): void {
    this.ficha.set(ficha);
    this.editando.set(false);
    this.sucesso.set('Dados do paciente atualizados.');
  }
}
