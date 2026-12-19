# Instalação e atualizações no Windows

## Instalar

Extrai o ZIP de uma origem de confiança. A versão de desenvolvimento pode estar sem assinatura. O instalador manual executa o ficheiro local para o testar. Confirma a origem **antes** de o iniciar.

- Para usar a versão portátil, abre `OmniCommanderAI.exe` na pasta extraída. Mantém a subpasta `scripts` para usar as ferramentas de instalação e atualização.
- Para instalar só para o teu utilizador, abre o Windows PowerShell 5.1 na pasta extraída e executa `.\scripts\Install.ps1`. O instalador testa o executável, copia a aplicação para `%LOCALAPPDATA%\OmniCommanderAI\app` e cria um atalho no menu Iniciar.
- Acrescenta `-DesktopShortcut` para obter um atalho no ambiente de trabalho ou `-NoStartMenu` para dispensar o do menu Iniciar. A instalação não regista qualquer arranque com o Windows.

Para reinstalar manualmente, fecha a aplicação e os clientes MCP que a utilizam, muda o nome da pasta `app` para guardar a instalação anterior e instala o novo ZIP. Para desinstalar, elimina apenas a pasta `app` e os atalhos. Os dados guardados fora dessa pasta ficam preservados.

## Verificar e atualizar

A versão 0.1.0 de desenvolvimento ainda não tem um canal público de atualizações assinado. A consulta usa a API pública do GitHub sem credenciais. Um repositório privado exige instalação manual. A aplicação só pode atualizar automaticamente quando há uma origem configurada e versões assinadas.

Na pasta instalada, usa os comandos abaixo. O primeiro comando apenas consulta a versão estável mais recente. O segundo aplica a atualização com a aplicação fechada.

```powershell
.\scripts\Update.ps1 -Repository Fradiqueland/OmniCommanderAI
.\scripts\Update.ps1 -Repository Fradiqueland/OmniCommanderAI -Apply
```

O processo iniciado pela aplicação pode acrescentar `-WaitForProcessId <PID>` para aguardar o fecho normal desse executável após o primeiro teste. O atualizador nunca encerra a aplicação em uso. Se outros clientes mantiverem o ficheiro aberto, fecha-os e repete a atualização. Não é criada qualquer tarefa agendada.

O atualizador aceita exclusivamente um executável com assinatura Authenticode válida e o mesmo certificado que a versão instalada. Compara o nome da assembly e a versão com a etiqueta da versão estável. Executa `--self-test` antes e depois da substituição. Se o segundo teste falhar, tenta repor o ficheiro anterior. O teste cobre apenas os diagnósticos internos da aplicação. Depois de atualizar, confirma também a voz, os módulos e as definições antes de executar tarefas reais.

A última cópia fica em `app\OmniCommanderAI.previous.exe`. Para a repor, fecha a aplicação, guarda a versão atual com outro nome e muda o nome da cópia para `OmniCommanderAI.exe`. O atualizador apenas troca o executável. Preserva as definições e os scripts. Mudanças de certificado ou de scripts exigem uma instalação manual.

## Publicar uma versão compatível

Cria uma publicação estável com a etiqueta `vX.Y.Z`, o ZIP completo e o ficheiro individual `OmniCommanderAI.exe` assinado, até 16 MiB. A assembly tem de se chamar `OmniCommanderAI` com versão `X.Y.Z.0`. Assina antes de empacotar e mantém a chave privada fora do Git. O atualizador não executa scripts transferidos do GitHub.

O script devolve `0` quando a aplicação está atualizada, `2` quando existe uma atualização em modo de consulta e `1` em caso de erro.

## Testar localmente

Na raiz do código, executa `powershell.exe -NoProfile -File .\tests\Update.Tests.ps1`. O teste cria executáveis de exemplo numa pasta temporária e verifica a instalação, as versões, a cópia anterior e a reposição após falha. Simula as respostas do GitHub, a verificação de assinaturas e o processo de diagnóstico. Antes de lançar um canal de produção, testa também duas versões efetivamente assinadas no Windows.
