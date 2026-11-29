import { Component } from '@angular/core';
import { ListaTrabalho } from './lista-trabalho';

/** Página `/app/controles`: a lista de trabalho sob um título de página. */
@Component({
  selector: 'app-pagina-lista-trabalho',
  imports: [ListaTrabalho],
  template: `
    <h1 class="mb-4 text-2xl font-semibold">Controles</h1>
    <app-lista-trabalho />
  `,
})
export class PaginaListaTrabalho {}
