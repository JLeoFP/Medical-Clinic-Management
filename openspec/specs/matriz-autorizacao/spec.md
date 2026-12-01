# matriz-autorizacao Specification

## Purpose
Garantir, por teste automatizado, que a matriz de autorização perfil × recurso do TDD §13.2 vale em todos os endpoints da API e nos guards do frontend.

## Requirements

### Requirement: Cobertura completa da matriz na API
A API SHALL responder 401 a toda requisição sem sessão a endpoint protegido e 403 a todo perfil não permitido pela matriz, e uma verificação automatizada SHALL percorrer todos os endpoints de `/api/v1` para confirmar isso. Origem: RNF-01, TDD §13.2, DT-30.

#### Scenario: Sem sessão
- **WHEN** qualquer endpoint protegido recebe uma requisição sem cookie de sessão
- **THEN** a resposta é 401

#### Scenario: Perfil não permitido
- **WHEN** um perfil chama um endpoint cuja célula da matriz é ❌ para ele (por exemplo, a Recepção lendo o prontuário)
- **THEN** a resposta é 403 e nenhum dado clínico é devolvido

#### Scenario: Perfil permitido
- **WHEN** um perfil permitido chama o mesmo endpoint com dados válidos
- **THEN** a resposta não é 401 nem 403

### Requirement: Endpoint novo sem política é rejeitado pelos testes
Todo endpoint de `/api/v1` SHALL declarar uma policy de autorização ou ser explicitamente anônimo, e a suíte SHALL falhar se algum não o fizer. Origem: RNF-01, TDD §13.2.

#### Scenario: Endpoint esquecido
- **WHEN** um endpoint é registrado sem policy e sem `AllowAnonymous`
- **THEN** a verificação da suíte falha apontando a rota

### Requirement: Guards do frontend alinhados à matriz
Os guards de rota do frontend SHALL liberar cada área apenas aos perfis que a matriz permite, apenas como UX, e um teste SHALL comparar os perfis de cada item de navegação com a matriz. Origem: TDD §13.2, RNF-01.

#### Scenario: Recepção e relatórios
- **WHEN** um usuário de Recepção tenta abrir `/app/relatorios`
- **THEN** a SPA o leva ao início e a API continuaria respondendo 403
