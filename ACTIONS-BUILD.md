# Build pelo GitHub Actions

O workflow [`.github/workflows/build-usbwebserver.yml`](.github/workflows/build-usbwebserver.yml) compila o launcher do USBWebServer no Windows e gera o pacote portátil em `.zip`, acompanhado do checksum SHA-256.

## O que o workflow faz

1. Baixa o código-fonte do repositório (`actions/checkout`).
2. Configura o MSBuild no runner `windows-latest` (`microsoft/setup-msbuild`).
3. Compila `launcher/USBWebServer.csproj` em `Release` (`Platform=AnyCPU`).
4. Confere se `USBWebServer.exe` foi gerado (o projeto grava o executável na raiz do repositório; a pasta `launcher/bin/Release` também é verificada).
5. Monta a pasta `USBWebServer` com o executável e os componentes de execução: `apache2`, `mysql`, `php`, `phpmyadmin`, `settings`, `root`, `lang`, `README.md` e `LICENSE`. Arquivos `.pdb`, `.log` e `.tmp` são removidos do pacote.
6. Compacta a pasta em `USBWebServer-<versão>.zip` e gera `USBWebServer-<versão>.zip.sha256`.
7. Publica o `.zip` e o checksum como artefato da execução (retido por 90 dias).
8. Com uma tag (enviada pelo Git ou digitada no campo **tag** do Run workflow), também cria a tag, se ela ainda não existir, e publica a release do GitHub com os dois arquivos anexados e notas geradas automaticamente.

## Executar manualmente (só o artefato)

1. Abra a aba **Actions** do repositório.
2. Selecione **Build USBWebServer** na lista de workflows.
3. Clique em **Run workflow**, escolha a branch (por exemplo, `master`), deixe o campo **tag** vazio e confirme.
4. Ao terminar, abra a execução concluída e baixe o artefato `USBWebServer-manual-<número>-<commit>` na seção **Artifacts**. Dentro dele estão o `.zip` do pacote e o arquivo `.sha256`. Baixar artefato exige estar logado no GitHub.

Com o campo **tag** vazio, a execução manual **não** cria tag nem release; serve para testar o build e baixar o pacote.

## Publicar uma release pelo Actions (campo tag)

1. Abra a aba **Actions** e selecione **Build USBWebServer**.
2. Clique em **Run workflow**.
3. No campo **tag**, escreva só a versão, por exemplo `v1.0.0` — sem nome antes e sem espaços.
4. Confirme em **Run workflow**.

O workflow compila, carimba a versão da tag no programa, gera `USBWebServer-v1.0.0.zip` (e o `.sha256`), cria a tag `v1.0.0` neste commit e publica a release `USBWebServer v1.0.0` com os arquivos anexados. O `.zip` da release pode ser baixado sem login. Se a tag já existir, a execução falha na hora pedindo a próxima versão (por exemplo, `v1.0.1`).

## Publicar uma release com tag pelo Git

Também funciona criar e enviar a tag pelo Git:

```bash
git tag v1.0.0
git push origin v1.0.0
```

O workflow é disparado automaticamente e publica os arquivos na release `USBWebServer v1.0.0`.

> A permissão `contents: write` declarada no workflow é o que permite criar/atualizar a release com o `GITHUB_TOKEN` padrão; nenhum segredo adicional é necessário.

## Usar o pacote gerado

1. Baixe o `.zip` do artefato ou da release.
2. (Opcional) Confira a integridade com o checksum, no PowerShell:

   ```powershell
   Get-FileHash .\USBWebServer-<versão>.zip -Algorithm SHA256
   Get-Content .\USBWebServer-<versão>.zip.sha256
   ```

   Os dois hashes devem ser iguais.
3. Extraia o `.zip` em qualquer pasta (inclusive em um pendrive).
4. Execute `USBWebServer.exe` dentro da pasta extraída.

## Solução de problemas

- **O workflow não aparece na aba Actions:** ele precisa estar na branch padrão (`master`) para execuções manuais; confirme que `.github/workflows/build-usbwebserver.yml` foi enviado.
- **Falha na compilação:** abra o passo **Compilar o launcher (Release)** no log da execução e veja o erro do MSBuild. O projeto usa .NET Framework 4.8 (WinForms), já presente no runner Windows.
- **Item obrigatório do pacote não encontrado:** alguma pasta de execução (`apache2`, `mysql`, `php`, `phpmyadmin`, `settings`, `root` ou `lang`) foi renomeada/removida; ajuste a lista `$items` no workflow.
- **Release sem arquivos:** confira se a tag é só a versão (ex.: `v1.0.0`); no Run workflow, nome ou espaço no campo **tag** faz a execução falhar na hora com mensagem clara.
## Versão carimbada e verificação de atualização

O programa mostra a versão no título da janela e, ao abrir,
verifica em silêncio se a última Release deste repositório é mais
nova; se for, oferece abrir a página de download. Para isso
funcionar, a versão precisa estar carimbada certa na compilação:

- **Build de tag** (`v1.0.1`, por exemplo): o workflow passa a
  versão da tag para a compilação e confere se a versão do
  `USBWebServer.exe` gerado bate com a tag. A tag precisa ser só
  a versão (`v1.0.1`), sem nome antes ou depois; tag fora do
  formato faz o build falhar na hora, com mensagem clara.
- **Execução manual com tag digitada** (`v1.0.1` no campo
  **tag**): igual ao build de tag — carimba a versão digitada,
  confere o executável, cria a tag e publica a Release. A tag
  digitada precisa ser só a versão e ainda não existir.
- **Execução manual** (campo **tag** vazio): carimba a tag de versão mais
  nova do repositório, ou a versão reserva do projeto
  (`USBWebServerFallbackVersion` em `launcher/USBWebServer.csproj`,
  hoje `1.0.0`) se ainda não houver tag.
- **Compilação no seu PC** (Visual Studio ou `compilar.bat`):
  carimba a tag mais nova do seu clone depois do `git pull`, com
  a mesma versão reserva como piso, então compilar local não
  dispara o aviso de versão antiga.

Ao publicar uma Release nova, atualize também a versão reserva
no `launcher/USBWebServer.csproj` e no `launcher/compilar.bat`
para ela acompanhar.
