## Context

`Entrar` serve `/entrar` e `/portal/entrar` (input `area`) e se monta dentro de `CartaoAutenticacao`, que também enquadra recuperar/redefinir senha, cadastro e confirmação: um `<main>` `max-w-sm` centralizado com marca, `h1` e conteúdo projetado, e o botão do formulário fica `w-auto` a partir de `sm`. A DT-50 vetava fotos; a DT-52 abre a exceção para esta tela. CSP com `img-src 'self'`.

## Goals / Non-Goals

**Goals:** chegar à referência sem mudar as outras telas de autenticação e sem dependências novas.

**Non-Goals:** foto em outras telas; conteúdo institucional vindo da API; animações.

## Decisions

- **D1 — Painel opcional no `CartaoAutenticacao` por slot `[painel]`** e input `subtitulo`. Sem conteúdo no slot, o layout atual não muda. Alternativa descartada: componente de layout novo só para o portal, que duplicaria marca, `h1` e `<main>`. Detectar o slot exige consulta de conteúdo; mais simples é um input booleano `comPainel` que liga a grade de duas colunas, e o `Entrar` projeta o painel só quando `area() === 'portal'`.
- **D2 — Ordem do DOM:** `<main>` (cartão) primeiro, painel (`<aside>`) depois, com `lg:order-first` para ficar à esquerda visualmente. Painel `hidden lg:flex`.
- **D3 — Foto como fundo CSS decorativo** do `aside` (`image-set` 1x → `consulta-1200.jpg`, 2x → `consulta-2400.jpg`, `bg-cover bg-right`), com véu em gradiente `from-marca-50` opaco à esquerda, na região do texto, garantindo AA sem depender da foto. Alternativa descartada: `<img srcset loading="lazy">`, que o navegador baixava mesmo com o painel oculto em 360 px (o Angular cria o elemento antes de inseri-lo); fundo CSS de elemento com `display:none` não é baixado. Sendo fundo, não há `alt` nem anúncio por leitor de tela.
- **D4 — Ajustes do cartão do portal ficam no `Entrar`**: botão `w-full` via classe no próprio componente quando portal (o `sm:w-auto` do cartão só é desativado quando `comPainel`), links `items-center` e `<hr class="border-borda">` antes de "Acesso da clínica". Cartão `max-w-md` e `h1` `sm:text-3xl` apenas com `comPainel`.
- **D5 — Textos fixos no template**, em pt-BR, com a redação da referência; ícones Lucide `HeartPulse`, `Eye`, `Users` com `aria-hidden`.

## Risks / Trade-offs

- [Peso da foto em telas grandes] → `srcset` entrega 1200w (~85 KB) na maioria dos monitores e 2400w só em alta densidade.
- [Contraste do texto sobre a foto] → texto só sobre o véu opaco; o E2E de acessibilidade (axe) de `/portal/entrar` valida.
- [E2E dependentes da posição dos links] → rodar `login.spec.ts` e `acessibilidade.spec.ts`.
