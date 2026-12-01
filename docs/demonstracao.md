# Roteiro da demonstração

Roteiro passo a passo da apresentação, sobre um banco com o seed de demonstração (DT-43, TDD §22.6). Todos os dados são fictícios
(e-mails `@exemplo.invalid`, CPFs de teste).

## Preparação

1. Subir o ambiente: `docker compose up -d` (a SPA fica em `http://localhost:4200`; os e-mails do portal, em `http://localhost:8025`).
2. Semear os dados de demonstração (idempotente; a senha vem do ambiente e nunca é versionada):

   ```bash
   docker compose run --rm --no-deps -e DEMO_SENHA=<senha-da-demonstracao> api --seed-demo
   ```

   A senha precisa ter ao menos 8 caracteres, com letra e número. Rodar de novo não duplica nada. Sem o esquema migrado, o comando
   falha com mensagem clara (rode o `migrador` antes).
3. O administrador é o da instalação (`ADMIN_EMAIL` / `ADMIN_SENHA_INICIAL` do `.env`).

## Usuários e dados semeados

| Perfil | E-mail | Observação |
|---|---|---|
| Recepção | `recepcao.demo@exemplo.invalid` | Senha: `DEMO_SENHA` |
| Médico | `medico.demo@exemplo.invalid` | Dra. Helena Demonstração, agenda de segunda a sexta, 08:00–12:00, turnos de 30 min |
| Paciente (portal) | `bruno.portal@exemplo.invalid` | Bruno Portal, com conta no portal |
| Administrador | o do `.env` | Relatórios e cadastros |

- **Pacientes:** Ana Almeida, Carla Cardoso e Diego Dias (sem conta no portal) e Bruno Portal (com conta).
- **Tipos de atendimento:** Consulta clínica (R$ 200,00) e Retorno (R$ 120,00).
- **Turnos** (dias úteis relativos a hoje): atendidos 3 dias úteis atrás (Ana, Bruno, Carla, Diego) e ontem (Ana, Diego, Bruno);
  agendados (Bruno, no próximo dia útil, pelo portal; Diego, daqui a 2 dias úteis); cancelado (Carla, daqui a 3 dias úteis).
- **Controles:** um em cada estado — Pendente (Ana), Na janela (Bruno), Contatado (Carla, com uma tentativa de contato),
  Agendado (Diego), Realizado (Ana) e Cancelado (Bruno).
- **Cobranças:** 3 dias úteis atrás, em dinheiro (Ana), crédito (Bruno) e débito (Diego), mais uma estornada (Carla), com o **caixa
  desse dia já fechado**; ontem, uma em dinheiro (Ana). Os turnos atendidos de Diego e Bruno, ontem, ficam **sem cobrança**.
- **Evoluções:** uma por atendimento, visíveis só ao Médico.

## Roteiro

1. **Entrar como Recepção.** Em `/entrar`, usuário `recepcao.demo@exemplo.invalid`. Resultado: o Início mostra os atalhos da
   Recepção (Pacientes, Agenda, Controles, Cobranças, Caixa); não aparecem Relatórios nem Cadastros.
2. **Marcar um turno (RNF-04: até 3 telas).** Início → Agenda; escolher *Dra. Helena Demonstração*, a data do próximo dia útil
   e **Marcar turno**. Buscar *Ana*, escolher *Ana Almeida*, tipo *Consulta clínica* e um horário livre. Resultado: aviso
   "Turno marcado."; o horário das 08:00 já aparece ocupado por Bruno Portal.
3. **Cobrar um atendimento.** Cobranças → data de ontem (dia útil anterior). Resultado: Ana aparece como cobrada em dinheiro
   (R$ 108,00 se o desconto for de 10%), Diego e Bruno como *Não cobrado*. Cobrar Diego em **Crédito**: a prévia mostra
   R$ 120,00 sem desconto.
4. **Estornar e fechar o caixa.** Estornar a cobrança de Ana informando a justificativa. Em Caixa, escolher ontem e fechar. Em seguida
   consultar o caixa de 3 dias úteis atrás: já está **fechado**, com dinheiro, crédito e débito e um estorno.
5. **Controles.** Controles (lista de trabalho): Bruno (*Na janela*) e Carla (*Contatado*). Registrar um contato com Bruno
   (canal *Telefone*, resultado *Não atendeu*). Em *Todos os controles*, filtrar por status: existe ao menos um de cada estado.
6. **Portal do paciente.** Sair e entrar em `/portal/entrar` com `bruno.portal@exemplo.invalid`. Em *Meus turnos*, o turno do
   próximo dia útil (08:00) aparece como agendado; reprogramar ou cancelar. Para o cadastro, abrir `/portal/cadastro` com um
   e-mail novo e confirmar pelo link recebido no Mailpit (`http://localhost:8025`).
7. **Prontuário do Médico.** Entrar como `medico.demo@exemplo.invalid`. Em Pacientes → *Ana
   Almeida* → Prontuário, as duas evoluções (3 dias úteis atrás e ontem), do mais recente ao mais antigo; registrar uma nova
   evolução com próximo controle. A Recepção, na mesma ficha, não vê conteúdo clínico.
8. **Relatórios do Administrador.** Entrar como Administrador: Relatórios → período dos últimos 7 dias. Resultado: cobrado, estornos e
   faturamento líquido por dia, médico ou tipo de atendimento (no dia do caixa fechado: cobrado R$ 700,00, estornos R$ 120,00 e
   faturamento R$ 580,00); exportar em CSV ou XLSX.

## Verificação do roteiro

Cada passo depende apenas do que o seed cria. Para reconferir depois de alterar o seed: rodar `SeedDemonstracaoTests`
(`dotnet test`) e percorrer os passos 1 a 8 sobre um banco recém-semeado.
