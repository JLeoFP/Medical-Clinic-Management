import { TestBed } from '@angular/core/testing';
import { DialogoService } from './dialogo';

describe('DialogoService.confirmar', () => {
  afterEach(() => document.querySelectorAll('.cdk-overlay-container').forEach((o) => (o.innerHTML = '')));

  async function abrir(perigoso?: boolean): Promise<HTMLButtonElement> {
    const servico = TestBed.inject(DialogoService);
    void servico.confirmar({ titulo: 'Titulo', mensagem: 'Mensagem', confirmar: 'Sim', perigoso });
    await new Promise((r) => setTimeout(r, 50));
    const botoes = [...document.querySelectorAll('app-dialogo-confirmacao button')] as HTMLButtonElement[];
    return botoes.find((b) => b.textContent?.trim() === 'Sim')!;
  }

  it('sem perigoso, confirma com o botão primário', async () => {
    const b = await abrir();
    expect(b.className).toContain('bg-marca-600');
  });

  it('com perigoso, confirma com o preenchimento de perigo sem mudar o foco inicial', async () => {
    const semOpcao = await abrir();
    const focoSem = document.activeElement?.tagName;
    document.querySelectorAll('.cdk-overlay-container').forEach((o) => (o.innerHTML = ''));
    const b = await abrir(true);
    expect(b.className).toContain('bg-perigo');
    expect(semOpcao.className).not.toContain('bg-perigo');
    expect(document.activeElement?.tagName).toBe(focoSem);
  });
});
