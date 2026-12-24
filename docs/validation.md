# Validação da versão 0.1.0

A versão é uma pré-visualização. A primeira tabela regista os ensaios originais da 0.1.0. A [revisão dos módulos](#revisão-dos-módulos) indica os resultados com o Freefall 0.3.1 e o Desktop Commander MCP 0.3.9.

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

### Freefall 0.3.1 · 24 de dezembro de 2026

O [lançamento oficial](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.1) substitui a [0.3.0](https://github.com/walidboulanouar/freefall/compare/v0.3.0...v0.3.1). O cliente Windows x64 continua em pré-visualização, sem assinatura digital. O SHA-256 do MSI, `b77bcde14680b6ed3bdc911cbbb604e88d149e8f4d581507bfbb9a40cf45cddc`, coincidiu com o valor indicado pelo GitHub e com a [lista oficial](https://github.com/walidboulanouar/freefall/releases/download/v0.3.1/SHA256SUMS). Os 108 ficheiros Python de `freefall` do MSI coincidiram com os do [código publicado](https://github.com/walidboulanouar/freefall/tree/88520b21c6afdb85ad616d3486ca6cf988a40eeb/src/freefall) após normalizar as quebras de linha. Os 35 restantes pacotes Python mantiveram versões e licenças declaradas.

O Windows passa a identificar configurações de modelo inválidas logo ao iniciar. O fornecedor [continua a aceitar `chatgpt:`](https://github.com/walidboulanouar/freefall/blob/v0.3.1/src/freefall/providers/__init__.py) para herdar o modelo. O Freefall agora interrompe mais repetições e exige confirmação para campos sensíveis, pagamentos e novos envios de mensagens. Essas proteções podem interromper automatismos. As janelas de gestores de palavras-passe conhecidos ficam ocultas nas capturas por predefinição. Não contes com essa proteção para cofres em páginas ou extensões do navegador. Os pedidos podem conter dados sensíveis. As alterações à transferência de modelos de fala são para macOS e o novo comando de paragem é para Linux.

#### Resultados da integração

O [ensaio em Windows Server 2022 x64](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/51475823001) usou a versão 0.1.0 com módulos opcionais. O ZIP serve para testes desta base. Uma edição com motores próprios requer uma avaliação separada.

| Ensaio isolado | Resultado e limites |
| --- | --- |
| Windows Installer | O Windows extraiu os dois MSI com `/a`. O PowerShell reconheceu os 2 546 e os 2 548 ficheiros. Passaram a conservação da 0.3.0, a atualização explícita, a nova execução, a cópia única e a preservação das preferências. |
| Recuperação | Também extraímos as imagens com `msiextract` em Linux. O instalador recusou um MSI incorreto, um ficheiro alterado e uma ligação simbólica. A preparação inicial e a reposição manual e automática passaram com a extração substituída pela cópia das imagens verificadas. |
| MCP por stdio | O executável Windows em Mono, o Desktop Commander 0.3.9 e o código de cada MSI mantiveram os nomes e os esquemas de entrada de 36 ferramentas. Passaram leitura, escrita, edição, deslocação e recusa fora da pasta de ensaio. |
| Controlo local | Com a lista de sessões Windows simulada como vazia, o Freefall manteve a captura desligada. Com uma sessão sintética em modo de simulação, o protocolo local recusou retomar sem imagem atualizada. Com uma imagem nova, o segundo pedido terminou e o primeiro permaneceu parado. |
| Codex | Nos pedidos de voz e planeamento, o fornecedor oficial omitiu modelo e esforço. O controlo explícito transmitiu ambos. O transporte simulado não verifica a conta nem a seleção final do Codex. |
| Brave | Nas duas versões, uma página local no Brave Linux sem interface recebeu exatamente um clique por cor em três pedidos. Repetições concorrentes, perda de confirmação e um quarto pedido interrompido não produziram cliques adicionais. Um adaptador escolheu os alvos. Falta a sequência completa de voz, modelo visual e cliente Windows. |

#### Voz em português de Portugal

O executável Windows em Mono usou as bibliotecas Linux de whisper.cpp 1.9.2 e os modelos verificados do instalador. O detetor delimitou 22 amostras sintéticas. A primeira começou após 65 s de silêncio. As quatro pausas da interface (0,8, 1,3, 2 e 3 s) conservaram o mesmo áudio nas 22 amostras. As quatro opções conservaram um pedido longo de cerca de 20 s. Uma pausa experimental de 0,5 s cortou esse pedido aos 8 s.

**A paragem por voz continua a exigir atenção.** Das três frases de paragem identificadas no conjunto principal de 17, duas ativaram a paragem. «Terminar conversa» foi transcrita como «Primeira conversa». Também houve erros em pedidos de clique. A interrupção manual de uma transcrição em curso e o reinício explícito da escuta passaram. Mantém a paragem manual disponível. Estes resultados e os do ensaio anterior usam conjuntos diferentes e não demonstram uma melhoria de reconhecimento.

#### Repetir os testes

Na raiz do repositório, numa máquina Windows x64 de ensaio, executa `.\tests\Freefall.Image.Tests.ps1`. Em alternativa, no GitHub Actions, escolhe **Windows x64**, o ramo a testar e a opção de validar os dois MSI. Essa opção está desligada por predefinição.

O teste transfere as duas imagens, verifica os resumos antes de usar `msiexec /a`, usa uma pasta temporária e verifica a integração com o Python de cada imagem. Os pedidos ao Codex e os cliques usam dados sintéticos. Não abre aplicações nem inicia uma sessão de voz. O cálculo dos resumos das pastas usa o formato descrito abaixo para o Desktop Commander, aqui aplicado a todos os ficheiros da pasta `Freefall`.

A [bateria Python oficial da 0.3.1](https://github.com/walidboulanouar/freefall/tree/v0.3.1/tests) foi executada separadamente com Python 3.12 em Linux, sem acesso à rede externa. Dos 7 428 casos recolhidos, 7 388 passaram e 40 foram ignorados pelo projeto. A contagem inclui dez testes recuperados com PowerShell e ShellCheck. As omissões dependem do sistema operativo, do idioma do terminal ou de ficheiros ausentes da publicação.

### Desktop Commander MCP 0.3.9 · 23 de dezembro de 2026

O [Desktop Commander MCP 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/releases/tag/v0.3.9) coincide com a versão estável do [npm](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9). A [comparação desde a 0.3.7](https://github.com/wonderwhy-er/DesktopCommanderMCP/compare/v0.3.7...v0.3.9) mostra uma correção no encaminhamento remoto. O dispositivo respeita o canal que o servidor escolheu para cada pedido, MQTT ou Broadcast, mesmo após uma reversão. Se faltar a indicação ou o valor for nulo, usa Broadcast. A instalação local mantém o requisito de Node.js 22.12 ou posterior. O OmniCommander não ativa o [canal MQTT](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/docs/mqtt-doorbell.md) nem associa uma conta remota.

Ambos os projetos mantêm a licença MIT para o código consultado. Ver [Freefall](https://github.com/walidboulanouar/freefall/blob/v0.3.1/LICENSE), [Desktop Commander](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE) e [atribuições](../NOTICE.md). O serviço remoto alojado tem condições próprias. Na amostra Linux, as 626 dependências instaladas com os dois pacotes coincidiram em versão, integridade e campo de licença. Seis apresentaram avisos de obsolescência. O [registo do npm para `buffers@0.1.1`](https://registry.npmjs.org/buffers/0.1.1) omite a licença. Este ponto já existia na 0.3.7 e deve ser esclarecido antes de redistribuir essa dependência. O ZIP do OmniCommander não inclui os pacotes npm.

#### Ensaios com o Freefall 0.3.0 e as duas versões do Desktop Commander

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
