import { Component, inject, input, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { LucideEye, LucideHeartPulse, LucideLogIn, LucideUsers } from '@lucide/angular';
import { AuthStore } from '../../core/auth/auth.store';
import { areaDoUsuario, destinoInicial } from '../../core/auth/destino';
import { ErroApi } from '../../core/erros/erro-api';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';
import { CartaoAutenticacao } from '../../shared/ui/cartao-autenticacao';

/**
 * Tela de login (`/entrar` e `/portal/entrar`). Qualquer perfil pode entrar por qualquer uma: o destino é o início
 * da área do perfil, e o `returnUrl` só vale dentro dela.
 */
@Component({
  selector: 'app-entrar',
  imports: [
    FormField,
    FormRoot,
    RouterLink,
    Campo,
    Botao,
    Aviso,
    LucideLogIn,
    LucideHeartPulse,
    LucideEye,
    LucideUsers,
    CartaoAutenticacao,
  ],
  template: `
    <app-cartao-autenticacao
      [titulo]="area() === 'portal' ? 'Portal do paciente' : 'Entrar'"
      [subtitulo]="area() === 'portal' ? 'Bem-vindo à sua área de atendimento.' : undefined"
      [comPainel]="area() === 'portal'"
    >
      <form [formRoot]="formulario" class="flex flex-col gap-4" novalidate>
        <app-campo para="email" rotulo="E-mail" [erros]="mensagens(formulario.email())">
          <input
            id="email"
            type="email"
            autocomplete="username"
            [formField]="formulario.email"
            aria-describedby="email-erro"
            class="rounded-campo border border-borda p-2"
          />
        </app-campo>
        <app-campo para="senha" rotulo="Senha" [erros]="mensagens(formulario.senha())">
          <input
            id="senha"
            type="password"
            autocomplete="current-password"
            [formField]="formulario.senha"
            aria-describedby="senha-erro"
            class="rounded-campo border border-borda p-2"
          />
        </app-campo>
        <app-aviso [mensagem]="erroGeral()" />
        <app-botao tipo="submit" [carregando]="formulario().submitting()">
          <svg lucideLogIn aria-hidden="true" class="size-4"></svg>
          Entrar
        </app-botao>
      </form>
      <p class="mt-4 flex flex-col text-sm" [class.items-center]="area() === 'portal'">
        <a routerLink="/recuperar-senha" class="inline-flex min-h-11 items-center text-marca-700 underline"
          >Esqueci minha senha</a
        >
        @if (area() === 'portal') {
          <a routerLink="/portal/cadastro" class="inline-flex min-h-11 items-center text-marca-700 underline"
            >Ainda não tenho conta</a
          >
          <hr class="my-2 w-full border-borda" />
          <a routerLink="/entrar" class="inline-flex min-h-11 items-center text-marca-700 underline"
            >Acesso da clínica</a
          >
        }
      </p>
      @if (area() === 'portal') {
        <!-- Foto decorativa como fundo CSS: oculta abaixo de lg, o navegador não a baixa (DT-52). -->
        <aside
          painel
          aria-label="Sobre a clínica"
          class="relative h-full overflow-hidden bg-[image:image-set(url(/portal/consulta-1200.jpg)_1x,url(/portal/consulta-2400.jpg)_2x)] bg-cover bg-right"
        >
          <div
            class="absolute inset-0 bg-linear-to-r from-marca-50 from-30% via-marca-50/60 via-45% to-transparent to-60%"
          ></div>
          <div class="relative flex h-full max-w-[30rem] flex-col justify-center gap-8 p-12">
            <div>
              <p class="font-titulo text-4xl leading-tight font-bold text-balance text-marca-700">
                Cuidar de pessoas é o que nos move.
              </p>
              <span class="mt-6 block h-1 w-16 rounded-full bg-marca-600" aria-hidden="true"></span>
            </div>
            <ul class="flex flex-col gap-4">
              <li class="flex items-start gap-4 rounded-cartao bg-superficie/90 p-5 shadow-cartao">
                <span class="grid size-12 shrink-0 place-items-center rounded-full bg-marca-50 text-marca-700">
                  <svg lucideHeartPulse aria-hidden="true" class="size-6"></svg>
                </span>
                <div>
                  <h2 class="font-titulo text-lg font-bold text-marca-700">Nossa missão</h2>
                  <p class="text-sm">Oferecer cuidado humanizado, seguro e de qualidade em todas as etapas da vida.</p>
                </div>
              </li>
              <li class="flex items-start gap-4 rounded-cartao bg-superficie/90 p-5 shadow-cartao">
                <span class="grid size-12 shrink-0 place-items-center rounded-full bg-marca-50 text-marca-700">
                  <svg lucideEye aria-hidden="true" class="size-6"></svg>
                </span>
                <div>
                  <h2 class="font-titulo text-lg font-bold text-marca-700">Nossa visão</h2>
                  <p class="text-sm">
                    Ser referência em saúde, confiança e inovação, transformando a experiência de cuidar.
                  </p>
                </div>
              </li>
              <li class="flex items-start gap-4 rounded-cartao bg-superficie/90 p-5 shadow-cartao">
                <span class="grid size-12 shrink-0 place-items-center rounded-full bg-marca-50 text-marca-700">
                  <svg lucideUsers aria-hidden="true" class="size-6"></svg>
                </span>
                <div>
                  <h2 class="font-titulo text-lg font-bold text-marca-700">Nossos valores</h2>
                  <p class="text-sm">Acolhimento · Ética · Respeito · Excelência · Inovação</p>
                </div>
              </li>
            </ul>
          </div>
        </aside>
      }
    </app-cartao-autenticacao>
  `,
})
export class Entrar {
  private readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  /** Destino após o login (query param `returnUrl`, ligado por `withComponentInputBinding`). */
  readonly returnUrl = input<string | undefined>();
  /** Área de origem, definida em `data` da rota: só muda o título e os links de apoio. */
  readonly area = input<'app' | 'portal'>('app');
  protected readonly erroGeral = signal<string | null>(null);

  private readonly modelo = signal({ email: '', senha: '' });

  protected readonly formulario = form(
    this.modelo,
    (c) => {
      required(c.email, { message: 'Informe o e-mail.' });
      email(c.email, { message: 'Informe um e-mail válido.' });
      required(c.senha, { message: 'Informe a senha.' });
    },
    {
      submission: {
        action: async (campo) => {
          this.erroGeral.set(null);
          const { email: e, senha } = campo().value();
          let usuario;
          try {
            usuario = await this.auth.entrar(e, senha);
          } catch (erro) {
            const ea = erro instanceof ErroApi ? erro : null;
            // 401 mantém o e-mail digitado: o modelo não é reiniciado.
            this.erroGeral.set(ea?.message ?? 'Ocorreu um erro inesperado. Tente novamente.');
            const porCampo = Object.entries(ea?.erros ?? {}).flatMap(([nome, msgs]) =>
              nome === 'email' || nome === 'senha'
                ? msgs.map((message) => ({ fieldTree: campo[nome], kind: 'server', message }))
                : [],
            );
            return porCampo.length > 0 ? porCampo : undefined;
          }
          const destino = this.returnUrl();
          const raiz = areaDoUsuario(usuario);
          await this.router.navigateByUrl(
            destino && (destino === raiz || destino.startsWith(raiz + '/')) ? destino : destinoInicial(usuario),
          );
          return undefined;
        },
      },
    },
  );

  /** Mensagens do campo; só aparecem depois que o usuário interage ou tenta enviar. */
  protected mensagens(estado: { touched(): boolean; errors(): readonly { message?: string }[] }): string[] {
    return estado.touched()
      ? estado
          .errors()
          .map((e) => e.message ?? '')
          .filter(Boolean)
      : [];
  }
}
