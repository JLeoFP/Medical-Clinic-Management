import { Component, inject, input, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { LucideLogIn } from '@lucide/angular';
import { AuthStore } from '../../core/auth/auth.store';
import { areaDoUsuario, destinoInicial } from '../../core/auth/destino';
import { ErroApi } from '../../core/erros/erro-api';
import { Aviso } from '../../shared/ui/aviso';
import { Botao } from '../../shared/ui/botao';
import { Campo } from '../../shared/ui/campo';

/**
 * Tela de login (`/entrar` e `/portal/entrar`). Qualquer perfil pode entrar por qualquer uma: o destino é o início
 * da área do perfil, e o `returnUrl` só vale dentro dela.
 */
@Component({
  selector: 'app-entrar',
  imports: [FormField, FormRoot, RouterLink, Campo, Botao, Aviso, LucideLogIn],
  template: `
    <main
      class="mx-auto mt-6 w-[calc(100%-2rem)] max-w-sm rounded-cartao bg-superficie p-6 shadow-cartao sm:mt-16 sm:p-8"
    >
      <p class="font-titulo text-lg leading-tight font-bold text-marca-700">
        Clínica Médica <span class="text-marca-600">Futura</span>
      </p>
      <h1 class="mt-4 mb-6 text-2xl font-bold">{{ area() === 'portal' ? 'Portal do paciente' : 'Entrar' }}</h1>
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
      <p class="mt-4 flex flex-col text-sm">
        <a routerLink="/recuperar-senha" class="inline-flex min-h-11 items-center text-marca-700 underline"
          >Esqueci minha senha</a
        >
        @if (area() === 'portal') {
          <a routerLink="/portal/cadastro" class="inline-flex min-h-11 items-center text-marca-700 underline"
            >Ainda não tenho conta</a
          >
        }
      </p>
    </main>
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
