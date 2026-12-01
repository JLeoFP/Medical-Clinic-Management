# Design

## Context

Fase 4a do roadmap (TDD §22.6). Observado no código:

- **Autorização:** 8 policies em `ConfiguracaoApi` (`Administrador`, `Medico`, `Recepcao`, `Paciente`, `AdministradorOuRecepcao`, `HorariosLivres`, `Interno`, `ConteudoClinico`); os grupos de endpoints usam `RequireAuthorization(policy)`; 2 endpoints usam `RequireAuthorization()` sem policy (`/auth/me` e listar médicos, qualquer autenticado) e 6 são `AllowAnonymous` (auth e portal, com rate limiting) mais `/dev` só em Development. Os testes de 403 existem por tela (agenda, cobranças, prontuário etc.), sem varredura única.
- **Auditoria:** `AuditoriaInterceptor` grava `Criacao`/`Alteracao` das entidades `IAuditavel` (Turno, Medico, Cobranca, Parametro, ControleFuturo, Paciente, Evolucao, FechamentoCaixa, TentativaContato); `[AuditarLeitura]` só em `Paciente` e `Evolucao`; nenhum código grava `AcaoAuditoria.Estorno`, embora o TDD §13.4 o descreva.
- **Cabeçalhos:** a API só tem `UseExceptionHandler`/`UseStatusCodePages`; nenhum `UseHsts` nem cabeçalhos. O HTML é servido pelo `ng serve` em dev e será servido pelo Nginx na 4b (TDD §13.5). O `index.html` compilado tem um `<script type="module">` externo, um `<script>` inline e `<style>` inline.
- **Seed:** só `SeedAdministrador`, chamado na inicialização em `Program.cs`. Não há `--seed-demo`.
- **Frontend:** sem `@axe-core/playwright`; Playwright com `workers: 1`.

## Goals / Non-Goals

**Goals:** provar por teste a matriz e a auditoria; enviar cabeçalhos de segurança e fixar uma CSP funcional; medir RNF-04 e acessibilidade; entregar o seed e o roteiro da demonstração.

**Non-Goals:** `Dockerfile`s de produção, `nginx.conf`, `deploy.yml`, HSTS e `ForwardedHeaders` (dependem do proxy da 4b/5); CORS (continua desabilitado, mesma origem); mudança de regra, API pública ou dados.

## Decisions

### D1. Varredura da matriz por reflexão sobre os endpoints
Um teste de integração enumera `EndpointDataSource` (rotas `/api/v1`), lê os metadados de autorização e confronta com uma tabela `rota × perfil → esperado` mantida no próprio teste (cópia do TDD §13.2). Para cada rota: sem sessão → 401; cada perfil ❌ → 403; perfil ✅ → diferente de 401/403 (corpo vazio ou inválido basta, o alvo é a autorização). Uma segunda asserção falha se uma rota não tiver policy nem `AllowAnonymous` (ignorando `/dev`, que só existe em Development). *Alternativa:* mais testes por endpoint — descartada: não detecta rota nova esquecida.

### D2. Guards do frontend conferidos pela navegação
Um spec Vitest compara `NAVEGACAO[].perfis` com a tabela da matriz (as áreas de `/app`), sem tocar nas rotas. A API segue como autoridade.

### D3. Auditoria: teste de cobertura e correção do `Estorno`
Teste que lista por reflexão as entidades `IAuditavel` e exige as 8 do §13.4 (mais `Medico`, já auditada). O estorno passa a gravar `Estorno`: o interceptor classifica como `Estorno` a alteração de `Cobranca` que define `estornada_em`, em vez de `Alteracao`. Verificar primeiro o que o estorno grava hoje e ajustar só o necessário (sem novo código de aplicação). *Alternativa:* gravar `Estorno` no caso de uso — descartada: o TDD quer auditoria sem código nos casos de uso (DT-19).

### D4. Cabeçalhos da API por middleware próprio
Um middleware `CabecalhosSegurancaMiddleware` (antes do pipeline de endpoints) acrescenta `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options` em toda resposta e `Cache-Control: no-store` nas rotas de `/api` (via `OnStarting`, para valer também em erros). HSTS fica com o CloudFront (DT-41). A SPA não herda esses cabeçalhos da API; os da SPA vêm do `ng serve` e, na 4b, do Nginx.

### D5. CSP única, validada por E2E
A política vive em um arquivo `frontend/csp.json` (diretivas por chave); o `angular.json` aplica os mesmos valores em `serve.options.headers` e a 4b os lê para gerar o `nginx.conf`. Política inicial: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`. O `<script>` inline do `index.html` compilado é tratado na implementação: medir quais violações aparecem e, se for o caso, ativar o `security.autoCsp` do builder (hashes) em vez de abrir `'unsafe-inline'` em scripts. O E2E de CSP registra os eventos `securitypolicyviolation` ao navegar pelas telas e exige zero.

### D6. Acessibilidade com axe e RNF-04 por E2E
`@axe-core/playwright` como dependência de desenvolvimento (a única nova); um E2E percorre as telas principais e falha em violações de impacto `serious` ou `critical`. Outro E2E mede o percurso da Recepção (início → agenda → diálogo "Marcar turno" → confirmação) contando as telas (mudanças de rota mais o diálogo) e o clique do início até os controles. O que falhar vira correção mínima de marcação, sem redesenho.

### D7. Seed de demonstração como serviço chamado por argumento
`SeedDemonstracao` em `Clinica.Infrastructure/Seed`, executado quando `args` contém `--seed-demo` (antes de `app.RunAsync`, encerrando o processo com 0 ou 1); sem o argumento nada muda. Idempotência por chaves naturais fictícias (e-mails `@exemplo.invalid`, documentos de teste fixos): cada item é "criar se não existe". Senha das contas de demonstração vem de `DEMO_SENHA` (obrigatória). Falha clara se o esquema não estiver migrado. Cobre: 1 Médico, 1 Recepção, pacientes com e sem conta de portal, turnos em todos os status, controles em todos os estados, cobranças registradas e estornadas e um caixa fechado. Usa o `TimeProvider` e os casos de uso/entidades de domínio para respeitar as regras (RN), não SQL direto.

### D8. Roteiro em `docs/demonstracao.md`
Passos numerados com usuário, tela e resultado esperado, ao menos: login interno, marcar turno, cobrança e caixa, controles (lista de trabalho e contato), portal (cadastro, marcar e cancelar), prontuário do Médico, relatórios do Administrador. Cada passo cita dados do seed.

## Risks / Trade-offs

- [Varredura por reflexão frágil a mudanças do framework] → o teste valida também que encontra um mínimo de rotas, para não passar vazio.
- [CSP quebra a SPA em produção] → o E2E sob CSP e o `ng serve` com a mesma política; `style-src 'unsafe-inline'` aceito pelo TDD (estilos de componentes).
- [`autoCsp` altera o build] → só se a medição exigir; verificado com `ng build` e o E2E.
- [Seed com dados parecidos com reais] → domínio `.invalid`, documentos fictícios e revisão no PR (§13.3: sem dados reais).
- [Ordem de testes e dados acumulados] → o seed e os E2E novos criam dados próprios com sufixo único; o E2E de controles existente continua dependente de banco limpo (conhecido).
- [Ambiente] → Vitest só com `npx ng test --watch=false`; reconstruir o `web` e esperar `/entrar` 200 antes do Playwright; Postgres do compose em 5433; scripts longos em arquivo.

## Migration Plan

Sem migration. O seed é opcional e manual. Rollback: reverter o PR.

## Open Questions

- Nenhuma que bloqueie a 4a. A leitura de cobranças e controles não é auditada (o §13.4 só marca ficha e prontuário); mantido assim.
