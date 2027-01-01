# OmniCommander AI

**0.1.0 · Pré-visualização para Windows 10 e 11 x64 · Interface em português**

Controla uma janela pelo microfone, organiza ficheiros e usa ferramentas MCP na mesma aplicação. O OmniCommander combina o motor visual do Freefall com o servidor local Desktop Commander MCP. Usa a tua conta ChatGPT através do Codex para interpretar pedidos. Não precisas de abrir as duas interfaces para trabalhar localmente.

![Comando com um exemplo de pedido combinado](assets/preview.png)

*Interface no Windows com dados de demonstração. O pedido na imagem não foi executado.*

## Começar

1. Compila o projeto com o [guia abaixo](#compilar-no-windows) ou extrai um pacote Windows de origem verificada. Esta versão de desenvolvimento ainda não está assinada.
2. Abre `OmniCommanderAI.exe` com a conta habitual do Windows. O gestor de ficheiros, a lista de processos e o terminal funcionam sem conta de IA.
3. Para preparar os motores, abre **Ligações MCP → Instalar tudo**. O instalador pode reutilizar o Freefall, o Freefall Voz e o Node.js existentes. Se for esse o caso, conserva as respetivas pastas. A transferência inicial de todos os motores exige internet e centenas de MB. Consulta os [componentes e a utilização de disco](docs/modules.md).
4. Para usar o assistente e o controlo visual, inicia sessão no Codex da Microsoft Store com a tua conta do ChatGPT. Em **Preferências**, escolhe **Verificar conta Codex**. O fornecedor visual herda o modelo e o nível de raciocínio que o Codex aplicar à sessão.
5. Experimenta primeiro **Simular** com uma janela sem dados confidenciais. Usa **Executar** para permitir ações reais.

**Já tens os módulos opcionais instalados?** A preparação mantém as versões reconhecidas. Em instalações de raiz, este ramo usa o Freefall 0.6.0 e o Desktop Commander MCP 0.3.9. Consulta como [atualizar o Freefall](docs/modules.md#atualizar-o-motor-privado) ou o [Desktop Commander MCP](docs/modules.md#desktop-commander-mcp) com cópia de segurança.

A aplicação inicia manualmente. A escuta e o botão flutuante começam desligados. Para instalar um atalho no menu Iniciar, segue o [guia de instalação](docs/updates.md).

## Uma caixa para voz e texto

| Objetivo | Como usar |
| --- | --- |
| Organizar ficheiros | Em **Comando**, escolhe **Assistente**, seleciona **Pasta de trabalho** e pede «Cria uma pasta chamada Revisão e copia notas.txt para Revisão/notas.txt». Revê os passos antes de confirmar. |
| Controlar o Brave | Seleciona a janela exata do navegador. Escolhe **Falar** ou usa Ctrl + Alt + F9. Ao executar, a aplicação tenta trazer a janela para a frente e maximizá-la. Se o foco não for confirmado, interrompe o pedido. |
| Combinar ações | Seleciona a janela e marca **Combinar ações com IA**. Experimenta «Lista os ficheiros desta pasta e depois clica em Ajuda no Brave». Os planos têm até seis passos. **Simular** e **Orientar** mostram o plano sem o executar. |
| Organizar transferências | Ativa **Rever e copiar novos ficheiros**. Escolhe as pastas de origem e destino. Confirma os ficheiros a copiar após o pedido. Podem aparecer transferências feitas por outros programas. A operação não substitui ficheiros existentes. |
| Editar texto e gerir processos | Abre [Ficheiros e processos](docs/workspace.md) para procurar por nome ou conteúdo, editar, copiar, mover, iniciar aplicações ou pedir o encerramento de uma janela. |
| Executar um comando local | No **Terminal**, verifica o comando PowerShell, a pasta e a confirmação. Cada execução tem uma sessão própria. A função recusa privilégios de administrador. |
| Usar uma operação avançada | Abre [Ferramentas](docs/tools.md). Consulta o esquema e os exemplos da operação, revê os argumentos e confirma cada chamada. A mesma ligação permite continuar pesquisas e sessões de processos. |

O assistente planeia operações locais de listagem, pesquisa, leitura, criação de pastas e texto, cópia, movimento e consulta de processos. Os nomes são relativos à pasta escolhida. O plano não executa comandos de terminal, não elimina ficheiros nem substitui destinos. Os resultados de um passo local não são enviados automaticamente ao modelo para calcular o seguinte. Perante uma falha, os passos concluídos mantêm-se.

### Conversa contínua

Com **Executar após ditado** e **Conversa contínua** ativos, a escuta regressa depois de uma tarefa bem-sucedida. No Brave, com o Freefall 0.6.0, também pode regressar quando o cliente confirma o envio de um clique e o efeito na página fica por verificar. **Confere a página antes de repetir a ordem.** O OmniCommander mantém a tarefa por confirmar e não avança para outros passos do plano.

A pausa entre frases é configurável. Não há limite de silêncio entre comandos. Uma frase com 30 segundos fica para revisão. A voz direta numa janela autorizada pode executar ações sem novo clique. Os planos combinados mantêm uma confirmação explícita.

O sinal ascendente indica que podes voltar a falar. Diz **«Terminar conversa»** para desligar a escuta. Se os sinais estiverem ativos, ouves o sinal descendente.

Se o texto mencionar o microfone e a aplicação não identificar uma ordem de paragem, a escuta para e o pedido fica no ecrã para revisão. Podes corrigir o texto antes de escolher **Executar**, ou apagá-lo. Esta proteção só se aplica ao ditado.

**Confirma que a escuta parou.** Se ainda vires **A ouvir**, clica em **Parar**. Nos [ensaios com voz sintética](docs/validation.md#voz-e-brave) houve frases de paragem e pedidos de clique que a aplicação não reconheceu. Antes de ativares **Executar após ditado**, experimenta os teus comandos em **Simular** e lê o texto que aparece.

Durante a execução visual podes premir Esc duas vezes. **Parar tarefas** cancela as tarefas locais ativas e revoga a autorização da janela. Não desfaz ações já efetuadas e não controla instâncias MCP iniciadas por outros programas.

## Clientes de inteligência artificial

Em **Ligações MCP**, seleciona o cliente e copia a configuração. Inclui perfis para Codex, Claude Desktop, Claude Code, Gemini CLI, Cursor, VS Code, Windsurf, Zed, OpenCode e um formato JSON genérico. O [guia MCP](docs/mcp.md) explica onde os colocar. A compatibilidade depende da versão e das permissões do cliente.

- `--mcp` publica ferramentas nativas e as dos módulos locais disponíveis por stdio.
- `--mcp-lite` só publica ferramentas nativas de leitura. A consulta de ficheiros depende de uma pasta autorizada.
- `--http` é um [transporte opcional autenticado](docs/http.md) restrito ao próprio computador. A interface gráfica não o inicia.

O MCP disponibiliza ferramentas a outros assistentes. O planeamento e o controlo visual desta versão usam o ChatGPT via Codex. Clientes alojados que exigem HTTPS ou OAuth precisam de uma integração remota adicional. A página **Dispositivos remotos** abre o serviço existente do Remote Desktop Commander. Esta versão ainda não substitui o serviço alojado de gestão remota, emparelhamento e acesso fora da rede.

## Privacidade e limites

- O microfone é processado localmente pelo Whisper e pelo Silero. Quando pedes um plano, o texto segue para o ChatGPT. No controlo visual podem ser enviadas imagens da aplicação e de outras janelas do mesmo processo.
- A autorização para uma janela não limita as ferramentas de outros clientes MCP. O Desktop Commander completo pode ler ficheiros, executar comandos e terminar processos. Mantém as confirmações do cliente e instala apenas componentes de confiança.
- A atividade mostrada no painel é temporária. Os componentes externos têm os seus próprios registos e políticas. Os scripts e as preferências locais ficam em `%LOCALAPPDATA%\OmniCommanderAI`.
- A lista de ferramentas visuais pode estar disponível sem uma janela ligada. O motor estabelece a sessão visual ao executar uma tarefa. Sem sessão, a captura automática de todo o ambiente de trabalho está desativada.
- A atualização automática exige versões assinadas com o mesmo certificado. O [guia de atualização](docs/updates.md) descreve os testes, a cópia de segurança e a reposição.

## Compilar no Windows

É necessário o .NET Framework 4.8 com o compilador C# do Windows e o Windows PowerShell 5.1. A bateria alargada usa Python 3.10+ sem pacotes adicionais. Numa pasta de trabalho de confiança, executa um dos comandos seguintes.

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

O executável fica em `out\OmniCommanderAI.exe` e o pacote em `dist\OmniCommanderAI-0.1.0-win-x64.zip`. A compilação normal inclui um autoteste local. A bateria alargada exercita fornecedores simulados, autenticação HTTP, isolamento de ficheiros, instalação e atualização com respostas e certificados simulados. A política do Windows pode limitar o registo do endereço HTTP local. O transporte stdio não o requer.

Consulta os [avisos de componentes externos](NOTICE.md) e a [matriz de validação](docs/validation.md).
