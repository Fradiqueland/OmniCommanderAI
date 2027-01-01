# Ligar o OmniCommander AI a um cliente de IA

A versão 0.1.0 junta as ferramentas dos servidores locais Freefall e Desktop Commander MCP numa ligação **MCP por stdio**. O cliente de IA inicia uma instância do executável e comunica por canais de entrada e saída. Esta instância funciona sem abrir a janela gráfica e sem iniciar o microfone.

## 1. Preparar e testar

No perfil completo podes instalar os [módulos compatíveis](modules.md). A voz é opcional. **Ao testar ou ligar o Desktop Commander MCP 0.3.9, o próprio módulo pode descarregar o Chrome** se não encontrar Chrome ou Chromium para produzir ficheiros PDF. Isto também se aplica à instalação global do npm.

Numa instalação normal, executa no PowerShell do Windows.

```powershell
$exe = Join-Path $env:LOCALAPPDATA 'OmniCommanderAI\app\OmniCommanderAI.exe'
& $exe --probe | ConvertFrom-Json
```

O resultado inclui o número de ferramentas por servidor (`freefall`, `commander`, `native`), o total sem repetições (`total`) e os respetivos nomes (`tools`). O diagnóstico inicia os servidores e pede a lista de ferramentas. Não executa operações nessas ferramentas.

### Modo leve

Marca **Modo leve** para gerar um perfil com `--mcp-lite`. O servidor oferece `omni_status` de raiz e dispensa processos externos. Escolhe **Pasta de leitura** para adicionar `OMNI_WORKSPACE` ao perfil. Usa uma pasta local dedicada com cópias de ficheiros não confidenciais. Reinicia o cliente após aplicar o perfil. Para retirar a autorização, remove a variável na configuração do próprio cliente e reinicia a sessão.

| Ferramenta | Acesso |
| --- | --- |
| `omni_list` | Até 200 nomes e tamanhos de ficheiros visíveis na raiz |
| `omni_find` | Pesquisa pelo fragmento de nome indicado em `query` |
| `omni_read_text` | Leitura UTF-8 de um nome exato em `name`, até 256 KiB e apenas extensões de texto admitidas |

O servidor rejeita caminhos de subpastas, ligações simbólicas, ficheiros ocultos e referências ao diretório superior. Usa uma pasta controlada por ti, sem ligações físicas a dados sensíveis nem modificações em simultâneo. Estes limites só abrangem as ferramentas nativas. O modo completo com `--mcp` ativa os módulos externos disponíveis, que seguem as suas próprias permissões. Para diagnóstico local usa `--probe-lite` ou `--probe`.

## 2. Escolher o cliente

Copia o perfil da aplicação para o cliente correspondente. O caminho aponta para a cópia do OmniCommander AI em execução. Coloca-a na pasta definitiva primeiro. Se o ficheiro de configuração já tiver outros servidores, acrescenta apenas a entrada `omnicommander` na secção indicada. Preserva as outras definições, sobretudo credenciais e políticas de aprovação.

| Cliente local | Onde aplicar o perfil |
| --- | --- |
| [Codex](https://developers.openai.com/codex/mcp/) | Secção `[mcp_servers.omnicommander]` em `%USERPROFILE%\.codex\config.toml` |
| [Claude Desktop](https://modelcontextprotocol.io/docs/develop/connect-local-servers) | `mcpServers` em `claude_desktop_config.json`, nas opções de programador |
| [Gemini CLI](https://geminicli.com/docs/tools/mcp-server/) | `mcpServers` em `%USERPROFILE%\.gemini\settings.json` |
| [Cursor](https://cursor.com/docs/context/mcp) | `mcpServers` em `%USERPROFILE%\.cursor\mcp.json` |
| [VS Code](https://code.visualstudio.com/docs/copilot/chat/mcp-servers) | `servers` no ficheiro MCP do utilizador, acessível pela paleta de comandos |
| [Claude Code](https://code.claude.com/docs/en/mcp) | `mcpServers` no `.mcp.json` do projeto de confiança. Evita publicar caminhos pessoais |
| [Windsurf](https://docs.windsurf.com/windsurf/cascade/mcp) | `mcpServers` nas definições MCP do Cascade |
| [Zed](https://zed.dev/docs/ai/mcp) | `context_servers` em `settings.json` |
| [OpenCode](https://opencode.ai/docs/mcp-servers/) | `mcp` no `opencode.json`. O perfil usa a sintaxe direta, também aceite por versões anteriores |
| Outro cliente local | Perfil JSON com `mcpServers` ou formulário manual com o executável em `command`, o argumento único `--mcp` e o transporte `stdio` |

Estes perfis são modelos de configuração. As versões dos clientes e as regras da organização podem impor outros requisitos. Se existirem opções de tempo limite, usa pelo menos 35 segundos para iniciar e 150 segundos por pedido. Reinicia a ligação depois de alterar definições ou instalar módulos.

**Os clientes que só admitem um endereço HTTPS não conseguem iniciar este executável local.** Uma conversa na nuvem, incluindo o ChatGPT no navegador, precisa de um conector próprio ou de um serviço remoto autenticado compatível. A instalação local não associa uma conta Remote Desktop Commander. O modo stdio não cria uma porta de rede. Para um cliente no próprio PC que só aceita URLs locais, consulta o [modo HTTP opcional](http.md). Ligar um cliente MCP fornece ferramentas ao assistente desse cliente. A escolha do modelo que interpreta uma ação visual no Freefall continua independente.

## 3. Confirmar as permissões e a primeira chamada

- Usa apenas clientes de confiança e mantém a aprovação por operação. As ferramentas do Desktop Commander podem alterar ficheiros, executar comandos e terminar processos com os privilégios da tua conta. As permissões e os limites das operações MCP são os do cliente e dos servidores. Não dependem do estado dos controlos na janela do OmniCommander AI.
- O cliente pode enviar resultados de ferramentas, incluindo ficheiros e capturas, ao fornecedor do modelo. Verifica as regras de privacidade antes de abrir dados confidenciais.
- Com Freefall, pede «Chama apenas freefall_status e mostra o resultado». É normal obter `connected=false` sem uma janela ligada. O cliente visual liga-se durante uma tarefa. Sem uma sessão única ativa, o adaptador bloqueia a captura automática de todo o ambiente de trabalho.
- Com Desktop Commander, testa `get_file_info` sobre um ficheiro de exemplo. Se já tens integrações ligadas diretamente ao mesmo servidor, evita enviar comandos simultâneos para a mesma janela ou ficheiro.
- Para desligar, remove apenas a entrada `omnicommander` do cliente e reinicia a ligação.

## Diagnóstico avançado

O adaptador procura o Python do Freefall primeiro em `%LOCALAPPDATA%\OmniCommanderAI\runtime-freefall\Freefall\brain\python` e depois em `%ProgramFiles%\Freefall\brain\python`. Usa o servidor Python incorporado no OmniCommander. Para o Desktop Commander procura o Node.js privado em `%LOCALAPPDATA%\OmniCommanderAI\node` e depois em `%ProgramFiles%\nodejs`. Procura o pacote `@wonderwhy-er/desktop-commander` em `%LOCALAPPDATA%\OmniCommanderAI\modules\node_modules`, seguido de `%APPDATA%\npm\node_modules`.

Se `freefall_status` indicar que há várias sessões, deixa ativa apenas a que pretendes usar. A deteção cruza o ficheiro de controlo do Freefall com as ligações locais e verifica o processo na mesma sessão do Windows. Se o processo mudar durante a ligação, o adaptador recusa o pedido antes de enviar as credenciais. Em caso de erro, confirma que o cliente e o servidor usam o mesmo Python e que o Windows permite a consulta local. A deteção usa o módulo `_wmi` do CPython incluído nas seis imagens testadas.

Para instalações personalizadas podes indicar caminhos absolutos de confiança no ambiente do cliente.

| Variável | Ficheiro a indicar |
| --- | --- |
| `OMNI_FREEFALL_PYTHON` | `python.exe` com os módulos Freefall e MCP |
| `OMNI_FREEFALL_SERVER` | Servidor MCP Freefall compatível, em Python |
| `OMNI_NODE` | `node.exe` |
| `OMNI_COMMANDER_SERVER` | `dist\index.js` do Desktop Commander MCP |

A lista de ferramentas é obtida em cada arranque, incluindo todas as páginas. Se um fornecedor falhar, o outro pode continuar. Em caso de nomes duplicados, prevalece o Freefall. Os pedidos são sequenciais. Um pedido sem resposta durante 135 segundos desliga esse fornecedor. Confirma o resultado antes de repetir porque a operação pode ter ocorrido. Não há repetição automática. A versão 0.1.0 cobre ferramentas, sem encaminhar recursos, prompts, pedidos de amostragem ou notificações de progresso e cancelamento.

Para testar o protocolo sem ligar os servidores reais, executa `python tests/gateway.py <caminho-do-executável>` na pasta do código-fonte. O teste usa dois servidores temporários, exercita pedidos UTF-8 e verifica a resposta quando um ou ambos ficam indisponíveis.
