# Instalação completa no Windows x64

A instalação completa prepara o motor visual, o ditado em português e o servidor Desktop Commander MCP no perfil do utilizador. O OmniCommander AI reutiliza componentes compatíveis ou obtém cópias privadas. Dispensa instalar Freefall, Python, Whisper ou Node.js manualmente.

Para usar a tua conta ChatGPT nas ações visuais, inicia sessão no Codex oficial da Microsoft Store. Esta integração exige essa aplicação e a respetiva sessão. O instalador não cria contas nem altera a sessão. A gestão local de ficheiros e processos funciona sem conta.

Se precisares de repetir a preparação, abre o Windows PowerShell na pasta do OmniCommander AI com a tua conta habitual e executa o comando seguinte.

```powershell
.\scripts\Modules.ps1 -All
```

A primeira preparação requer internet. Numa máquina sem componentes anteriores, reserva cerca de **228 MB de transferências** e **354 MB em disco** só para Freefall, voz e Node.js. Acrescem as dependências do Desktop Commander, a cache do npm, os ficheiros temporários e, possivelmente, o Chrome. O servidor pode obter o Chrome ao iniciar para produzir PDF. Vê os detalhes abaixo antes de o ativar.

O processo preserva os módulos concluídos se um componente posterior falhar. Podes também repetir apenas a etapa em falta com `-Freefall`, `-Voice` ou `-Commander`. Fecha e volta a abrir o OmniCommander AI ou a ligação MCP depois da preparação.

## Ditado em português

```powershell
.\scripts\Modules.ps1 -Voice
```

O instalador procura primeiro o conjunto de voz próprio e depois os ficheiros compatíveis já presentes em `%LOCALAPPDATA%\FreefallVoz`. Se encontrares a mensagem de reutilização, conserva a pasta do Freefall Voz. O instalador procura os ficheiros e os nomes das funções de deteção de fala e reinicialização do detetor. Não volta a autenticar a origem de uma instalação existente.

Numa instalação nova, o script descarrega cerca de 157 MB e guarda **159 MB** em `%LOCALAPPDATA%\OmniCommanderAI\voice`. Reserva margem para a extração temporária. Os componentes ficam fora do executável e não exigem uma segunda cópia do modelo em cada atualização.

- [whisper.cpp 1.9.2](https://github.com/ggml-org/whisper.cpp/releases/tag/v1.9.2), pacote Windows x64 para CPU. Em caso de erro no carregamento de DLL, verifica o [Visual C++ Redistributable x64](https://learn.microsoft.com/pt-pt/cpp/windows/latest-supported-vc-redist).
- [Whisper Base multilingue](https://huggingface.co/ggerganov/whisper.cpp/tree/5359861c739e955e79d9a303bcbc70fb988958b1) para transcrever voz.
- [Silero VAD 5.1.2](https://huggingface.co/ggml-org/whisper-vad/tree/9ffd54a1e1ee413ddf265af9913beaf518d1639b) para detetar pausas.

Os três downloads têm SHA-256 fixado no script. O ditado é processado localmente. Quando uma ação visual é enviada ao ChatGPT, o pedido e imagens da aplicação selecionada podem sair do computador.

O ditado continua a usar o Whisper Base. O [ensaio opcional com Parakeet v3](validation.md#voz-e-brave) usa dependências próprias numa máquina de testes. A atualização do Freefall não muda o modelo de voz do OmniCommander.

**Como parar a escuta.** Usa **Parar** ou diz **«Terminar conversa»** e verifica o estado no ecrã. Desmarca **Executar após ditado** para rever cada frase antes de a enviar. Nos testes, o Whisper chegou a trocar «Desliga o microfone» por «Liga o microfone». Por isso, se a transcrição contiver «microfone» ou «microphone» sem uma ordem de paragem reconhecida, o modo automático interrompe a escuta e deixa o pedido para revisão local. Se a própria palavra desaparecer na transcrição, esta proteção pode não ser acionada.

## Automação visual

```powershell
.\scripts\Modules.ps1 -Freefall
```

O instalador procura primeiro o motor privado em `%LOCALAPPDATA%\OmniCommanderAI\runtime-freefall\Freefall`. Se existir apenas a instalação em `%ProgramFiles%\Freefall`, reutiliza-a quando encontra o cliente, o Python e a interface de comandos. A gestão e a verificação dessa instalação externa ficam a cargo do Freefall.

Numa instalação nova, o script transfere o [MSI oficial do Freefall 0.6.0 para Windows x64](https://github.com/walidboulanouar/freefall/releases/tag/v0.6.0). Confere o SHA-256, usa o Windows Installer para extrair uma imagem privada (`/a`) e verifica os 2 634 ficheiros antes de os colocar na pasta definitiva. O script mantém o PATH e os atalhos do Windows. Uma política empresarial pode bloquear a extração. O cliente Windows continua em pré-visualização e o MSI ainda não tem assinatura digital.

### Atualizar o motor privado

**Se já tiveres o Freefall 0.3.0, 0.3.1, 0.3.2, 0.4.0 ou 0.5.0**, as opções `-Freefall` e `-All` mantêm essa versão. Para atualizar só o motor privado, fecha o OmniCommander e os clientes MCP. Reserva espaço para a nova cópia, o MSI e a extração temporária. Executa o comando seguinte na pasta do OmniCommander.

```powershell
.\scripts\Modules.ps1 -UpdateFreefall
```

O script volta a verificar a pasta antiga depois de preparar a nova. Recusa versões desconhecidas, ficheiros em falta, modificados ou adicionais e ligações simbólicas na árvore verificada. Se já tiveres a 0.6.0, termina sem nova transferência. As preferências ficam fora da pasta substituída.

O instalador guarda a cópia anterior em `runtime-freefall\Freefall-backup-<versão>-…` e tenta repô-la se a troca falhar. Para recuperares a versão anterior, fecha a aplicação e os clientes, muda o nome da pasta privada `Freefall` para um nome livre e dá à cópia o nome `Freefall`. Volta a abrir o OmniCommander e confirma o funcionamento em modo **Simular**.

### O que muda na utilização

- **Abrir uma página.** Com o Freefall 0.6.0, se disseres «Abre https://example.org/guia», o OmniCommander também pede ao motor que confira o domínio e o caminho antes de dar a tarefa por concluída. A verificação precisa de conseguir identificar a página anterior e ler a nova. Aplica-se a uma ordem simples com um endereço explícito, sem credenciais, porta, parâmetros ou fragmento. Confere sempre o endereço antes de introduzires dados sensíveis.
- **Escrever e confirmar.** Se o Freefall avisar que não conseguiu verificar o texto, confirma o campo antes de repetir. Se uma etapa exigir autorização, o cliente de voz interrompe o pedido. Algumas etapas anteriores podem já ter terminado. O cliente de linha de comandos pode voltar a pedir consentimento ao mudares de fornecedor ou de servidor.
- **Dar vários comandos no Brave.** Depois de um pedido de clique único, podes voltar a ouvir o sinal de escuta mesmo que o verificador local não consiga observar o efeito. A aplicação exige que o recibo corresponda à sessão e ao comando, que a janela continue selecionada e que não haja um plano pendente. Se a aplicação indicar que o resultado ficou por confirmar, olha para a página antes de repetir. Um cancelamento, uma recusa ou a perda do recibo impedem esta retoma.
- **Captura bloqueada.** O OmniCommander distingue as mensagens de privacidade, de políticas do Windows e de sessão incompatível. Mantém as restrições do computador e evita repetir a ordem automaticamente.

O modo de controlo direto do rato e teclado continua desativado. O OmniCommander mantém o modelo e o nível de raciocínio que o Codex aplicar à sessão. Consulta os [resultados e limites dos testes](validation.md#revisão-dos-módulos) antes da atualização.

## Desktop Commander MCP

O servidor pode ler e alterar ficheiros e executar processos com os teus privilégios. Usa-o apenas com clientes de confiança. **Ao iniciar a ligação ou testar as ferramentas**, o servidor 0.3.9 pode descarregar o Chrome em segundo plano para produzir PDF se não encontrar Chrome ou Chromium. O Brave por si só pode não evitar este download.

A preparação procura o Node.js com npm na pasta privada e em `%ProgramFiles%\nodejs`. Reutiliza a versão 22.12.0 ou posterior. Caso contrário, obtém o [Node.js 24.24.0 LTS x64](https://nodejs.org/dist/v24.24.0/), verifica o SHA-256 do ZIP oficial e extrai o motor em `%LOCALAPPDATA%\OmniCommanderAI\node`. Para indicar uma instalação personalizada, define `OMNI_NODE` com o caminho absoluto para o `node.exe` no ambiente do instalador e do cliente MCP.

```powershell
.\scripts\Modules.ps1 -Commander
```

O script instala o [Desktop Commander MCP 0.3.9](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9) em `%LOCALAPPDATA%\OmniCommanderAI\modules`. **Se já tens a 0.3.7**, tanto `-Commander` como `-All` conservam essa versão. Para atualizares só este módulo, fecha o OmniCommander e os clientes MCP e executa o comando seguinte.

```powershell
.\scripts\Modules.ps1 -UpdateCommander
```

O instalador prepara a nova versão numa pasta temporária. Verifica a versão atual antes de a substituir e guarda uma cópia em `modules-backup-0.3.7-…`, ao lado de `modules`. Se a troca falhar, tenta repor a pasta anterior. Para regressares à 0.3.7 mais tarde, fecha os clientes, muda o nome de `modules` para um nome livre e dá o nome `modules` à cópia que o instalador indicou. Volta a abrir a ligação MCP.

O instalador recusa versões desconhecidas, ligações simbólicas nos caminhos verificados e ficheiros adicionais na raiz de `modules` durante a atualização. Uma instalação global ou indicada em `OMNI_COMMANDER_SERVER` fica intacta. O pacote mantém as suas próprias definições e ligações de rede.

### Origem e integridade

O script confere o SHA-512 do arquivo do npm e, após a extração, verifica `package.json` e todos os ficheiros de `dist`. O ficheiro de arranque é igual nas duas versões. A verificação dos 313 ficheiros também distingue os restantes componentes. A [atestação do npm](https://registry.npmjs.org/-/npm/v1/attestations/@wonderwhy-er%2fdesktop-commander@0.3.9) identifica [o código da versão 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/tree/71c34b2b79521643f6fbc40f9ee6bf831f03f796).

O npm resolve as dependências transitivas no momento da instalação, sem executar os scripts dos pacotes. Essas dependências podem mudar entre instalações e ficam fora da verificação dos 313 ficheiros. Reserva espaço para ambas as versões até confirmares que a atualização funciona.

Consulta [as instruções MCP](mcp.md) para ligar um cliente. A instalação local não associa uma conta remota.

## Remoção

Fecha a aplicação e os clientes MCP. Podes mover para a Reciclagem as pastas `runtime-freefall`, `voice`, `modules` e `node` dentro de `%LOCALAPPDATA%\OmniCommanderAI` para retirar os respetivos módulos. Uma instalação global ou do Freefall Voz já existente pode voltar a ser detetada. O instalador preserva as pastas existentes e interrompe a instalação se a pasta de destino estiver incompleta.
