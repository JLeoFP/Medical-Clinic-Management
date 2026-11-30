import { Component } from '@angular/core';
import { CabecalhoPagina } from '../../shared/ui/cabecalho-pagina';
import { ListaTrabalho } from './lista-trabalho';

/** Página `/app/controles`: a lista de trabalho sob um título de página. */
@Component({
  selector: 'app-pagina-lista-trabalho',
  imports: [CabecalhoPagina, ListaTrabalho],
  template: `
    <app-cabecalho-pagina titulo="Controles" />
    <app-lista-trabalho />
  `,
})
export class PaginaListaTrabalho {}
