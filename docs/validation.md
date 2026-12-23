# Validação da versão 0.1.0

A versão é uma pré-visualização. A primeira tabela regista os ensaios originais da 0.1.0. A [revisão dos módulos](#revisão-dos-módulos) indica os resultados com o Desktop Commander MCP 0.3.9.

| Área | Verificação concluída | Limite |
| --- | --- | --- |
| Windows x64 | Compilação com o compilador do .NET Framework, criação da interface e autoteste do executável | A apresentação em todas as escalas e monitores não foi verificada |
| Ficheiros | Criar pasta e texto, procurar, ler, copiar, mover, recusar substituição, caminhos inválidos e cancelamento em pasta temporária | Não usar a pasta de ensaio enquanto outra aplicação altera os seus caminhos |
| Voz | Áudio sintético em memória, deteção de fala e de fim por pausa, transcrição «Terminar conversa» e deteção da frase de paragem | A acústica de um microfone real e os sinais sonoros precisam de validação pelo utilizador |
| Planeamento | Pedido de demonstração ao ChatGPT via Codex transformado em dois passos de pasta e janela | Os passos visuais desse plano não foram executados |
| Ferramentas MCP | Cliente Codex local e painel interno com 36 ferramentas na mesma sessão Windows, incluindo Freefall 0.3.0 e Desktop Commander MCP 0.3.7. Consultas de estado e leitura de um ficheiro de ensaio | A contagem depende das versões. A descoberta não garante o funcionamento de todas as operações |
| MCP por stdio | Paginação, isolamento, transporte de Unicode, ausência de um ou ambos os motores, leitura no modo leve, recusas de acesso fora da pasta | Os restantes perfis são configurações para testar nos respetivos clientes |
| HTTP local | Autenticação, origem, métodos, limite de tamanho, lista de permissões e isolamento com fornecedores simulados no Windows | Sem certificação de acesso via serviço externo |
| Instalação | Deteção e reutilização dos motores existentes no Windows, instalação do módulo npm. Instalador e dez cenários de atualização com componentes simulados | Falta testar instalação integral de raiz num Windows limpo e atualização real entre versões assinadas |

## Revisão dos módulos

Em 23 de dezembro de 2026, o [Freefall 0.3.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.0) continuava a ser a versão estável. O SHA-256 do MSI para Windows x64 coincidiu com a [lista oficial](https://github.com/walidboulanouar/freefall/releases/download/v0.3.0/SHA256SUMS) e com o instalador. O binário para Windows continua em pré-visualização e sem assinatura.

O [Desktop Commander MCP 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/releases/tag/v0.3.9) coincide com a versão estável do [npm](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9). A [comparação desde a 0.3.7](https://github.com/wonderwhy-er/DesktopCommanderMCP/compare/v0.3.7...v0.3.9) mostra uma correção no encaminhamento remoto. O dispositivo respeita o canal que o servidor escolheu para cada pedido, MQTT ou Broadcast, mesmo após uma reversão. Se faltar a indicação ou o valor for nulo, usa Broadcast. A instalação local mantém o requisito de Node.js 22.12 ou posterior. O OmniCommander não ativa o [canal MQTT](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/docs/mqtt-doorbell.md) nem associa uma conta remota.

Ambos os projetos mantêm a licença MIT para o código consultado. Ver [Freefall](https://github.com/walidboulanouar/freefall/blob/v0.3.0/LICENSE), [Desktop Commander](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE) e [atribuições](../NOTICE.md). O serviço remoto alojado tem condições próprias. Na amostra Linux, as 626 dependências instaladas com os dois pacotes coincidiram em versão, integridade e campo de licença. Seis apresentaram avisos de obsolescência. O [registo do npm para `buffers@0.1.1`](https://registry.npmjs.org/buffers/0.1.1) omite a licença. Este ponto já existia na 0.3.7 e deve ser esclarecido antes de redistribuir essa dependência. O ZIP do OmniCommander não inclui os pacotes npm.

### Ensaios isolados

O [teste em Windows x64](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/51212839117) compilou o executável e validou o núcleo, a comunicação MCP e HTTP, a instalação simulada, as definições e a compatibilidade dos módulos. Os ensaios complementares usaram perfis temporários em Linux x64, dados sintéticos e os pacotes reais do npm. Nenhum ensaio utilizou uma conta pessoal ou uma janela do utilizador.

| Área | Resultado | Limite |
| --- | --- | --- |
| MCP por stdio | As 25 ferramentas do Desktop Commander e a ferramenta nativa mantiveram nomes e esquemas de entrada. Verificámos listagem, criação, leitura simples e múltipla, escrita, edição, deslocação, metadados, definições e recusa fora da pasta autorizada. | O ensaio comparativo isolou o Desktop Commander. A descoberta das ferramentas não cobre todas as operações. |
| Encaminhamento remoto | Passaram 16 ficheiros de [testes oficiais](https://github.com/wonderwhy-er/DesktopCommanderMCP/tree/v0.3.9/test), sem verificações omitidas. Cobriram recuperação, rotas em falta, notificações concorrentes, registo do dispositivo, fim de sessão e MQTT com TLS mútuo. | Serviços simulados e servidor MQTT local, sem serviço alojado. |
| Instalação | Instalação de raiz, atualização explícita, preservação da 0.3.7, nova execução sem alterações e recusa após alteração de JavaScript. As preferências mantiveram-se. Os testes locais também cobriram a reposição após uma falha simulada. | As funções do instalador usaram o Node.js do ambiente isolado. Falta repetir a preparação completa num Windows limpo. |
| HTTP local | Uma execução em Linux ultrapassou 30 s durante a transcrição de voz. Passaram três repetições isoladas e nove sob carga, com dois processos de transcrição em paralelo. | Três repetições por executável sob carga, comparando a base, o ramo e o binário compilado em Windows. O atraso inicial não se repetiu e a causa continua por confirmar. |
| Codex | O fornecedor oficial do Freefall omitiu modelo e esforço nos pedidos de voz e planeamento. O controlo com valores explícitos transmitiu ambos. | Transporte simulado. A escolha final depende da configuração efetiva do Codex. |
| Deteção de fala | O detetor identificou o início e o fim das 17 amostras em português de Portugal após a correção, incluindo uma após 65 s de silêncio. As duas versões do módulo MCP deram os mesmos resultados. | Usámos uma voz sintética em memória e uma pausa de 1,3 s. Falta validar microfone e sinais sonoros no Windows. |
| Paragem e retoma | «Por favor, parar» acionou a paragem e, depois de reiniciar a escuta no ensaio, foram reconhecidos três pedidos de clique. A regra de paragem também aceitou «Terminar conversa» em texto e rejeitou a citação num pedido de escrita. | **Só uma das nove amostras de paragem foi transcrita de forma que acionasse a paragem.** Entre as falhas esteve «Terminar conversa». Mantém a paragem manual disponível. |
| Brave | Os três pedidos de clique com «Por favor» conservaram as cores na transcrição. A página local recebeu um clique no azul, um no vermelho e um no verde. Repetições concorrentes e perda da última confirmação não duplicaram cliques. | Brave Linux sem interface, com o código de proteção do OmniCommander e o envio de comandos do Freefall 0.3.0. Um adaptador de teste localizou os botões e enviou os cliques. Falta a sequência completa com o modelo visual e o cliente Windows. |

O problema observado antes da correção era independente do npm. O detetor perdeu a primeira frase após o silêncio. A [API do whisper.cpp 1.9.2](https://github.com/ggml-org/whisper.cpp/blob/v1.9.2/include/whisper.h#L719-L727) indica que é preciso reinicializar o estado entre frases. A correção fá-lo uma vez ao criar o detetor e conserva o estado durante cada gravação. O modelo Whisper Base e as regras de paragem mantêm-se.

Para verificar o [arquivo oficial](https://registry.npmjs.org/@wonderwhy-er/desktop-commander/-/desktop-commander-0.3.9.tgz) sem instalar o pacote, executa o comando seguinte com Python 3.12 a partir da raiz do projeto.

```powershell
python tests/commander_archive.py desktop-commander-0.3.9.tgz
```

O teste verifica o SHA-512, calcula o SHA-256 de cada ficheiro abrangido e ordena os caminhos relativos por ordem ordinal, com `/` como separador. Para reproduzir a soma final, calcula o SHA-256 das linhas em UTF-8, cada uma com o resumo hexadecimal em minúsculas, dois espaços, o caminho e um LF. No Windows, `.\Build.ps1 -Test` executa também os testes do instalador e da atualização com ficheiros sintéticos, sem instalar os módulos.

## Verificação manual antes de substituir o ambiente anterior

1. Cria uma pasta de ensaio e seleciona-a em **Comando → Pasta de trabalho**. Cria um ficheiro `notas.txt` com conteúdo fictício.
2. Escolhe **Assistente**, pede uma cópia com nome diferente e revê o plano. Confirma o resultado no gestor de ficheiros. Repete com o mesmo destino e verifica a recusa de substituição.
3. Abre uma página de teste sem contas privadas no Brave. Experimenta primeiro **Simular**, depois **Executar** com um botão inofensivo. Faz dois pedidos sucessivos e confirma que cada pedido produz um único clique.
4. Confirma a retoma da escuta, a pausa superior a um minuto e a paragem por voz. Confirma que o microfone fica desligado após bloquear o computador.
5. Testa cada cliente MCP necessário com `omni_status` antes de lhe confiar ferramentas que alterem o sistema. Verifica também as funções de acesso remoto das quais dependes. Mantém o serviço remoto se precisares de gerir dispositivos a partir da nuvem.
