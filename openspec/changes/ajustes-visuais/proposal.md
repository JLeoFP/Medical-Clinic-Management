## Why

Terminado o redesenho (DT-50, fases 1 a 4), o `design-reviewer` avaliou a aplicação em execução (18 telas, 360 px e 1280 px, com capturas). O achado crítico: nas telas com tabela, a rolagem horizontal fica presa no contêiner interno e esconde as ações (Cobrar, Abrir ficha, Editar, Desativar) em celular, sem pista visual nem acesso por teclado (RNF-04, RNF-05, RNF-09). Também há inconsistências de hierarquia, de layout das telas públicas do portal e de ênfase dos botões destrutivos.

## What Changes

Verificado no código (ver `design.md`): os pontos 1 a 8 do relatório se confirmam, com duas ressalvas (a barra com "Administrador / Administrador" é coincidência do dado semeado, e o menu lateral já é `sticky h-screen`).

- **Tabela responsiva (crítico):** abaixo de `md`, as linhas viram cartões empilhados (cada célula com seu rótulo, ações no fim do cartão); de `md` em diante, tabela como hoje. A semântica de tabela é mantida (papéis ARIA explícitos) e o contêiner ganha rolagem acessível por teclado como rede de segurança. Vale para cobranças, caixa, pacientes, agenda, relatórios, controles/todos e admin/usuários.
- **Estados vazios:** sem a tabela e o cabeçalho de colunas; bloco com ícone e frase ("Nenhum registro encontrado." mais uma dica opcional).
- **Cabeçalho de página:** `h1` maior a partir de `md` e ação sempre alinhada à direita do título; `h2` de seção com peso e tamanho próprios, distintos do `h1`.
- **Portal público:** `/portal/cadastro` e `/portal/confirmar` passam ao cartão de autenticação (mesmo layout, links de apoio e botão em largura total em 360 px, cartão centralizado na vertical em telas altas); `completar-cadastro` continua no layout do portal, por exigir sessão.
- **Início:** o `h1` "Início" fica visualmente oculto (a saudação é o título visível); atalhos agrupados em "Operação" e "Administração"; a barra superior mostra o perfil só quando difere do nome.
- **Indicadores de controles:** métricas com altura igual, número em destaque e rótulo abaixo; "Ver controles" como `LinkBotao` secundário.
- **Agenda em 360 px:** selector de médico sem corte, "Anterior / Hoje / Próximo" agrupados e "Marcar turno" em largura total no celular.
- **Botões destrutivos:** nova variante `perigo-contorno` (borda e texto vermelhos, fundo branco) nas linhas das tabelas e nos cartões ("Desativar", "Estornar", "Cancelar", "Cancelar turno"); o preenchimento vermelho fica só no botão de confirmação do diálogo, que ganha a opção `perigoso`.
- **Testes:** Vitest por componente e tela; E2E existentes continuam verdes; par de contraste novo no `paleta.spec`.

Fora desta change: os 8 itens menores do relatório (menu agrupado, barra superior em celular, título de Parâmetros, insignias de estado em Controles, textos de apoio, quebra de CPF/telefone), o portal com sessão de paciente, backend, API, rotas e textos de ação.

## Capabilities

### New Capabilities
Nenhuma.

### Modified Capabilities
- `identidade-visual`: tabelas em telas estreitas, estados vazios, hierarquia do cabeçalho, ações destrutivas e cartão de autenticação no cadastro e na confirmação.
- `inicio-painel`: título visualmente oculto, agrupamento dos atalhos e barra sem repetição.

## Impact

- Frontend: `shared/ui/{tabela,cabecalho-pagina,botao,dialogo}.ts`, `features/{agenda,cobrancas,pacientes,relatorios,controles,admin/usuarios,inicio,portal}`, `core/layout/layout-app.ts`, `portal.routes.ts`, `paleta` e seus specs.
- E2E: seletores por `row`, `link` e `heading` continuam válidos; revisão de `login.spec.ts` e `portal-conta.spec.ts` (rotas do cadastro e da confirmação).
- Backend, banco, API e dependências: sem mudança.
- Rastreabilidade: RNF-04, RNF-05, RNF-09; DT-46, DT-50; TDD §12.3 e §22.9.
