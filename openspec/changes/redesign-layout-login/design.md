# Design

## Context

`LayoutApp` (`core/layout/layout-app.ts`) tem cabeçalho `bg-marca-700` e `<nav>` horizontal gerado de `NAVEGACAO` filtrada por perfil; `Entrar` (`features/entrar/entrar.ts`) é um cartão `max-w-sm`. Os tokens `menu*`, `marca-300`, `radius-cartao` e `shadow-cartao` já existem (fase 1). Os E2E localizam por `link {name}`, `button 'Sair'` e `button 'Entrar'`; os de 768 px usam a área interna e os de 360 px usam só o portal (`LayoutPortal`, fora desta change). Ver `proposal.md` e DT-50 (TDD §12.3).

## Goals / Non-Goals

**Goals:**
- Trocar a navegação horizontal por menu lateral sem mudar rotas, perfis nem rótulos.
- Gaveta acessível abaixo de 768 px.
- Login com a nova identidade, sem alterar o fluxo de autenticação.

**Non-Goals:** início e telas (fase 3), portal e recuperar senha (fase 4), logo em imagem, submenus, colapso do menu em telas largas.

## Decisions

### D1. Ponto de quebra em 768 px (`md`)
Menu fixo a partir de `md`, gaveta abaixo. Os E2E de 768 px (agenda, pacientes, prontuário) continuam vendo os links sem abrir gaveta. *Alternativa:* `lg` (1024 px) — descartada: quebraria esses E2E e o uso em tablet.

### D2. Gaveta sem nova biblioteca
O mesmo `<nav>` é reposicionado por CSS (`fixed`, `-translate-x-full` → `translate-x-0`) abaixo de `md`; um `signal` `aberto` controla a classe. O botão "Menu" tem `aria-expanded` e `aria-controls`; Esc e o clique no fundo fecham; a navegação (`NavigationEnd`) fecha e o foco volta ao botão. Fechada em tela estreita, o menu recebe `inert` para sair da ordem de tabulação. Aberta, o foco vai ao primeiro item e o restante da página (barra superior e `main`) fica `inert` como armadilha de foco; ao fechar, o foco volta ao botão depois da renderização. No menu escuro o anel de foco usa `marca-300` (o `marca-600` quase some sobre `menu`). *Alternativa:* CDK `Overlay`/`Dialog` — descartada: o menu é o mesmo elemento da versão larga e um segundo menu duplicaria os links (e os roles nos E2E).

### D3. Ícones por item
`ItemNavegacao` ganha o campo `icone` com o componente Lucide, renderizado com `LucideDynamicIcon` (`svg[lucideIcon]`) e `aria-hidden`. Ícones: Início `House`, Pacientes `Users`, Agenda `CalendarDays`, Controles `ClipboardList`, Todos os controles `ListChecks`, Cobranças `Receipt`, Caixa `Wallet`, Relatórios `ChartColumn`, Usuários `UserCog`, Médicos `Stethoscope`, Tipos de atendimento `Tags`, Parâmetros `Settings`. *Alternativa:* só texto — descartada, contraria as referências.

### D4. Item ativo
`routerLinkActive` aplica fundo `marca-600`, texto branco e barra de 4 px em `marca-300`, com `ariaCurrentWhenActive="page"`. `Controles` usa correspondência exata para não ficar ativo junto com "Todos os controles" (`/app/controles/todos`). Contrastes: branco/`marca-600` 6,2; `menu-texto`/`menu` 12,0 (D1 da fase 1).

### D5. Barra superior e rodapé do menu
Barra superior com o botão "Menu" (só abaixo de `md`), a marca em telas estreitas e, à direita, nome e perfil. "Sair" fica no rodapé do menu, com estilo para fundo escuro, mantendo o texto e o role `button` dos E2E. O perfil exibido vem de `AuthStore.usuario().perfis` (primeiro perfil, com rótulo legível).

### D6. Login
Mesmo componente e formulário (Signal Forms); muda só o template: fundo `fundo`, cartão `rounded-cartao shadow-cartao`, marca textual "Clínica Médica Futura" acima do `h1` (Manrope) e links de apoio com alvo de 44 px. `Campo`, `Aviso` e `Botao` da fase 1 já trazem borda, ícone e alvo. Rótulos, `autocomplete` e `aria-describedby` não mudam. O `<title>` do `index.html` passa a "Clínica Médica Futura".

## Risks / Trade-offs

- [Foco perdido ao fechar a gaveta] → devolver o foco ao botão "Menu" e testar em Vitest.
- [Menu oculto ainda focável] → `inert` quando fechado em tela estreita.
- [E2E que dependam do layout antigo] → a auditoria mostra que usam só roles e rótulos; rodar a suíte completa.
- [Rótulos longos ("Tipos de atendimento") quebram o menu] → permitir quebra de linha e conferir em 768 px.
- [11 itens exigem rolagem em telas baixas] → o menu rola na vertical, com "Sair" fixo ao final.

## Migration Plan

Sem migração de dados. Rollback: reverter o PR. As fases 3 e 4 reutilizam o layout; o `LayoutPortal` segue como está até a fase 4.
