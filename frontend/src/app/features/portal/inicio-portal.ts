import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../core/auth/auth.store';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { Cartao } from '../../shared/ui/cartao';
import { LinkBotao } from '../../shared/ui/link-botao';
import { formatarData, horaDe } from '../agenda/datas';
import { PortalApi, TurnoPortal } from './portal.api';

/** Início do paciente (`/portal/inicio`): próximo turno e atalhos para marcar e acompanhar turnos. */
@Component({
  selector: 'app-inicio-portal',
  imports: [RouterLink, CabecalhoPagina, Cartao, LinkBotao],
  template: `
    <section aria-labelledby="titulo-inicio">
      <app-cabecalho-pagina [titulo]="'Olá, ' + auth.usuario()?.nome" idTitulo="titulo-inicio" />
      <app-cartao>
        @if (proximo(); as t) {
          <p>
            Seu próximo turno: <strong>{{ formatarData(t.inicio.slice(0, 10)) }} às {{ hora(t.inicio) }}</strong> com
            {{ t.medicoNome }}.
          </p>
        } @else {
          <p>Você não tem turnos agendados.</p>
        }
        <nav aria-label="Atalhos" class="mt-4 flex flex-wrap gap-2">
          <a routerLink="/portal/turnos/novo" appLinkBotao>Marcar um turno</a>
          <a routerLink="/portal/turnos" appLinkBotao="secundario">Meus turnos</a>
        </nav>
      </app-cartao>
    </section>
  `,
})
export class InicioPortal implements OnInit {
  protected readonly auth = inject(AuthStore);
  private readonly api = inject(PortalApi);

  protected readonly proximo = signal<TurnoPortal | null>(null);
  protected readonly formatarData = formatarData;
  protected readonly hora = horaDe;

  async ngOnInit(): Promise<void> {
    try {
      const agora = new Date();
      this.proximo.set(
        (await this.api.meusTurnos()).find((t) => t.status === 'Agendado' && new Date(t.fim) >= agora) ?? null,
      );
    } catch {
      // Os atalhos continuam úteis sem o próximo turno; a lista completa mostra o erro.
    }
  }
}
