import { email, required, SchemaPathTree } from '@angular/forms/signals';
import { validarCpf, validarDataNaoFutura, validarTelefone } from '../../shared/validacao/validadores';
import { DadosPaciente } from './pacientes.api';

/** Campos de texto do cadastro de paciente (RF-01); o formulário interno e o autocadastro do portal os compartilham. */
export type CampoTexto =
  | 'nome'
  | 'sobrenome'
  | 'dataNascimento'
  | 'cpf'
  | 'email'
  | 'telefone'
  | 'telefoneFamiliar'
  | 'obraSocial'
  | 'bairro'
  | 'logradouro'
  | 'numero'
  | 'complemento';

/** Como desenhar um campo de texto. */
export interface DescritorCampo {
  id: CampoTexto;
  rotulo: string;
  tipo: string;
  autocomplete: string;
}

/** Campos na ordem de exibição (o sexo, um `select`, entra depois do sobrenome). */
export const CAMPOS: readonly DescritorCampo[] = [
  { id: 'nome', rotulo: 'Nome', tipo: 'text', autocomplete: 'given-name' },
  { id: 'sobrenome', rotulo: 'Sobrenome', tipo: 'text', autocomplete: 'family-name' },
  { id: 'dataNascimento', rotulo: 'Data de nascimento', tipo: 'date', autocomplete: 'bday' },
  { id: 'cpf', rotulo: 'CPF', tipo: 'text', autocomplete: 'off' },
  { id: 'email', rotulo: 'E-mail', tipo: 'email', autocomplete: 'email' },
  { id: 'telefone', rotulo: 'Telefone', tipo: 'tel', autocomplete: 'tel' },
  { id: 'telefoneFamiliar', rotulo: 'Telefone de familiar (opcional)', tipo: 'tel', autocomplete: 'off' },
  { id: 'obraSocial', rotulo: 'Obra social (opcional)', tipo: 'text', autocomplete: 'off' },
  { id: 'bairro', rotulo: 'Bairro', tipo: 'text', autocomplete: 'address-level3' },
  { id: 'logradouro', rotulo: 'Logradouro', tipo: 'text', autocomplete: 'street-address' },
  { id: 'numero', rotulo: 'Número', tipo: 'text', autocomplete: 'off' },
  { id: 'complemento', rotulo: 'Complemento (opcional)', tipo: 'text', autocomplete: 'off' },
];

/** Código de domínio de duplicidade → campo do formulário. */
export const CODIGOS = { 'paciente.cpf_duplicado': 'cpf', 'paciente.email_duplicado': 'email' };

/** Modelo vazio do formulário. */
export const VAZIO = {
  nome: '',
  sobrenome: '',
  sexo: '',
  dataNascimento: '',
  cpf: '',
  email: '',
  telefone: '',
  telefoneFamiliar: '',
  obraSocial: '',
  bairro: '',
  logradouro: '',
  numero: '',
  complemento: '',
};

/** Modelo do formulário de paciente. */
export type ModeloPaciente = typeof VAZIO;

/** Nomes de todos os campos, para mapear erros do servidor. */
export const NOMES_DE_CAMPO: readonly string[] = [...CAMPOS.map((c) => c.id), 'sexo'];

export const soDigitos = (v: string): string => v.replace(/\D/g, '');
const opcional = (v: string) => (v.trim() === '' ? null : v.trim());

/** Regras de validação do RF-01, iguais no cadastro pela equipe e no autocadastro. */
export function regrasDoPaciente(c: SchemaPathTree<ModeloPaciente>): void {
  required(c.nome, { message: 'Informe o nome.' });
  required(c.sobrenome, { message: 'Informe o sobrenome.' });
  required(c.sexo, { message: 'Informe o sexo.' });
  required(c.dataNascimento, { message: 'Informe a data de nascimento.' });
  validarDataNaoFutura(c.dataNascimento, 'A data de nascimento não pode ser futura.');
  required(c.cpf, { message: 'Informe o CPF.' });
  validarCpf(c.cpf, 'CPF inválido.');
  required(c.email, { message: 'Informe o e-mail.' });
  email(c.email, { message: 'Informe um e-mail válido.' });
  required(c.telefone, { message: 'Informe o telefone.' });
  validarTelefone(c.telefone, 'Telefone inválido.');
  validarTelefone(c.telefoneFamiliar, 'Telefone inválido.');
  required(c.bairro, { message: 'Informe o bairro.' });
  required(c.logradouro, { message: 'Informe o logradouro.' });
  required(c.numero, { message: 'Informe o número.' });
}

/** Converte o modelo do formulário nos dados da API (CPF e telefones só com dígitos). */
export function dadosDoModelo(v: ModeloPaciente): DadosPaciente {
  return {
    nome: v.nome.trim(),
    sobrenome: v.sobrenome.trim(),
    sexo: v.sexo as DadosPaciente['sexo'],
    dataNascimento: v.dataNascimento,
    cpf: soDigitos(v.cpf),
    email: v.email.trim(),
    telefone: soDigitos(v.telefone),
    telefoneFamiliar: opcional(soDigitos(v.telefoneFamiliar)),
    obraSocial: opcional(v.obraSocial),
    bairro: v.bairro.trim(),
    logradouro: v.logradouro.trim(),
    numero: v.numero.trim(),
    complemento: opcional(v.complemento),
  };
}
