## Context

`InicioPortal` carrega os turnos em `ngOnInit` e guarda só o próximo (`proximo`, `TurnoPortal | null`); `null` serve a "carregando", "sem turnos" e "erro" ao mesmo tempo, e o `catch` é vazio. `MeusTurnos` já resolve o mesmo problema com os sinais `carregando` e `erro`, `app-aviso` e `<p role="status">`; a tela nova segue esse padrão. O título passa `'Olá, ' + auth.usuario()?.nome` ao `CabecalhoPagina`.

## Goals / Non-Goals

**Goals:** nunca afirmar "sem turnos" sem resposta da API; manter os atalhos sempre visíveis; saudação curta e sem `undefined`.

**Non-Goals:** botão "Tentar novamente"; compartilhar estado com `MeusTurnos`; mudar `AuthStore` ou o formato do nome.

## Decisions

- **D1 — Dois sinais, `carregando` e `erro`, como em `MeusTurnos`**, em vez de um tipo de união de estados: é o padrão do módulo e custa uma linha por estado. `carregando` começa `true` e vira `false` no `finally`. O erro mostra a frase fixa "Não foi possível carregar seus turnos. Tente novamente.", sem expor a mensagem do servidor (o `mensagem(e)` de `agenda/turnos.api` é usado em `MeusTurnos`, onde o detalhe orienta o paciente; aqui a causa não muda o que ele pode fazer).
- **D2 — Template:** `<app-aviso [mensagem]="erro()" />` acima do cartão; no cartão, `@if (carregando()) { <p role="status">Carregando seus turnos…</p> } @else if (proximo(); as t) {…} @else if (!erro()) { <p>Você não tem turnos agendados.</p> }`; o `nav` de atalhos fica fora dos `@if`.
- **D3 — Primeiro nome** em um `computed`: `nome?.trim().split(/\s+/)[0]`; vazio ou ausente gera o título "Olá". Sem biblioteca; nomes com partícula inicial ("De Souza") ficam só com a primeira palavra, aceito.
- **D4 — Testes e E2E:** o bloco `InicioPortal` de `portal-turnos.spec.ts` ganha carregando (promessa pendente), erro com atalhos e nome composto/vazio; os E2E de `portal-conta.spec.ts` passam a esperar "Olá, Bruno" (hoje esperam "Olá, Bruno Lima").

## Risks / Trade-offs

- [Troca visível do título nos E2E de `portal-conta`] → ajustados na mesma tarefa; `getByRole` casa por substring, então "Olá, Bruno Lima" deixaria de casar com "Olá, Bruno".
- [Erro sem botão de nova tentativa] → o paciente tem "Meus turnos" e recarregar; se a prática mostrar necessidade, vira outra change.
