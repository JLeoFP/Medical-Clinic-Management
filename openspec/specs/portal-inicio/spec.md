# portal-inicio Specification

## Purpose
Definir o que o início do paciente mostra em cada situação da consulta de turnos e como saúda o usuário, para que nunca afirme algo que não sabe.

## Requirements

### Requirement: Estados do próximo turno no início do paciente
O início do paciente (`/portal/inicio`) SHALL mostrar o próximo turno agendado, ou a ausência de turnos, somente depois de a consulta dos turnos do paciente (API-33) responder. Enquanto a consulta não responde, SHALL mostrar "Carregando seus turnos…" anunciado a leitores de tela. Se a consulta falhar, SHALL mostrar um aviso de erro e SHALL NOT afirmar que o paciente não tem turnos. Em todos os estados, os atalhos "Marcar um turno" e "Meus turnos" SHALL ficar visíveis. Origem: RF-22, RF-23, HU-06, HU-11, RNF-04.

#### Scenario: Carregando
- **WHEN** o paciente abre `/portal/inicio` e a API-33 ainda não respondeu
- **THEN** a tela mostra "Carregando seus turnos…" e não mostra "Você não tem turnos agendados."

#### Scenario: Com turno
- **WHEN** a API-33 responde com um turno `Agendado` que ainda não terminou
- **THEN** a tela mostra a data, a hora e o médico do próximo turno

#### Scenario: Sem turnos
- **WHEN** a API-33 responde sem nenhum turno `Agendado` futuro
- **THEN** a tela mostra "Você não tem turnos agendados."

#### Scenario: Falha na consulta
- **WHEN** a API-33 falha (sem rede ou erro do servidor)
- **THEN** a tela mostra o aviso "Não foi possível carregar seus turnos. Tente novamente.", não mostra "Você não tem turnos agendados." e mantém os atalhos "Marcar um turno" e "Meus turnos"

### Requirement: Saudação do início do paciente
O título do início do paciente SHALL saudar pelo primeiro nome ("Olá, Maria"), ignorando espaços antes e entre os nomes, e SHALL mostrar apenas "Olá" quando o nome não estiver disponível ou estiver vazio, sem exibir "undefined". Origem: RNF-04, RNF-05, RNF-09.

#### Scenario: Nome composto
- **WHEN** o usuário se chama "Maria Aparecida dos Santos"
- **THEN** o título é "Olá, Maria"

#### Scenario: Nome indisponível
- **WHEN** a sessão não traz o nome do usuário ou ele está vazio
- **THEN** o título é "Olá"
