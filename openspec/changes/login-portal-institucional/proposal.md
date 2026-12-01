## Why

`/portal/entrar` é a porta de entrada pública da aplicação (change `entrada-portal`), mas mostra só um cartão de login estreito, sem nada que apresente a clínica ao paciente. A referência visual fornecida pela usuária (mantida fora do repositório) define como essa entrada deve ficar (DT-52).

## What Changes

- **Painel institucional em `/portal/entrar`** (só de `lg` em diante): foto da consulta (`frontend/public/portal/consulta-1200.jpg` e `consulta-2400.jpg`, geradas a partir da foto fornecida pelo usuário, decorativa), título "Cuidar de pessoas é o que nos move.", traço de acento e três cartões com ícone: Nossa missão, Nossa visão e Nossos valores, com os textos da referência. Abaixo de `lg` o painel não é exibido; no DOM e na ordem de tabulação o formulário vem antes do painel.
- **Cartão de login do portal**: subtítulo "Bem-vindo à sua área de atendimento.", botão "Entrar" de largura total, links de apoio centralizados e divisor antes de "Acesso da clínica"; cartão e título um pouco maiores.
- **Sem mudança visual** em `/entrar`, recuperar/redefinir senha, cadastro e confirmação: o painel e os ajustes do cartão são opcionais no `CartaoAutenticacao`.

Fora desta change: backend, API, regras de autenticação, o início do portal com sessão (`/portal/inicio`) e textos institucionais editáveis por tela de administração.

## Capabilities

### New Capabilities
Nenhuma.

### Modified Capabilities
- `identidade-visual`: novo requisito do login do portal com painel institucional.

## Impact

- Frontend: `shared/ui/cartao-autenticacao.ts`, `features/entrar/entrar.ts`, `frontend/public/portal/consulta-*.jpg` e os testes `entrar.spec.ts` e `ui.spec.ts`; E2E de acessibilidade e login rodam sem alteração esperada.
- Documentação: PRD RF-40 e HU-11; TDD DT-52 e §22.9 (já registrados).
- Backend, banco, API e dependências: sem mudança.
- Rastreabilidade: RF-40, RF-24, RNF-04, RNF-05, RNF-09; DT-50, DT-52.
