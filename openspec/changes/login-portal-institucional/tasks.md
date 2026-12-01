## 1. Cartão de autenticação

- [x] 1.1 Adicionar a `CartaoAutenticacao` os inputs `subtitulo` e `comPainel` e o slot `[painel]` (D1, D2): com `comPainel`, grade `lg` de duas colunas, cartão `max-w-md`, `h1` `sm:text-3xl` e botão de largura total; sem ele, saída idêntica à atual. Teste em `ui.spec.ts`: sem `comPainel` não há `aside` nem subtítulo; com ele, subtítulo e painel projetado após o `main`. Verificar com `npx ng test --watch=false`

## 2. Login do portal

- [x] 2.1 Em `Entrar`, com `area() === 'portal'`: passar `subtitulo` e `comPainel`, projetar o painel (foto `portal/consulta-1200.jpg`/`consulta-2400.jpg` como fundo CSS com `image-set`, título, traço, missão, visão e valores com ícones `aria-hidden`), centralizar os links e inserir o divisor antes de "Acesso da clínica" (D3, D4, D5). Testes em `entrar.spec.ts`: painel, subtítulo e `hr` existem no portal e não em `/entrar`; o painel não tem `<img>` (foto só como fundo); um único `h1`. Verificar com Vitest
- [x] 2.2 Conferir no navegador `/portal/entrar` em 1280 px e 360 px contra a referência (screenshots) e `/entrar` sem mudança visual

## 3. Verificação final

- [x] 3.1 Rodar `npm run format:check`, `ng lint`, `ng build`, a suíte Vitest e os E2E `login`, `acessibilidade` e `csp`; todos verdes
