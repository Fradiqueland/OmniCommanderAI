# Validação da versão 0.1.0

A versão é uma pré-visualização. A primeira tabela regista os ensaios originais da 0.1.0. A [revisão dos módulos](#revisão-dos-módulos) indica os resultados com o Freefall 0.6.0 e o Desktop Commander MCP 0.3.9.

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

### Freefall 0.6.0 e Desktop Commander MCP 0.3.9 · 1 de janeiro de 2027

**Manter a proposta em rascunho.** Os módulos passaram os testes de instalação e comunicação. O ditado ainda falha em ordens de paragem. Usa **Parar** e mantém **Executar após ditado** desmarcado até validares o reconhecimento.

Esta revisão abrange a pré-visualização modular 0.1.0. A [versão de partida](https://github.com/Fradiqueland/OmniCommanderAI/blob/b7b017f3e77bb49f8d741f4ffc17fe12a26051bb/scripts/Modules.ps1) usa o Freefall 0.3.0 e o Desktop Commander MCP 0.3.7. A [preparação](modules.md) mantém as instalações existentes. A troca de um motor privado exige um pedido explícito e guarda uma cópia. As edições autónomas ficam fora desta proposta.

#### Alterações e riscos

- O [Freefall 0.5.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.5.0) passa a registar consentimento por fornecedor e origem. Envia alterações mais compactas da árvore de acessibilidade e verifica mais resultados antes de concluir uma tarefa. A primeira utilização de uma combinação nova pode exigir consentimento.
- O [Freefall 0.6.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.6.0) melhora a validação de endereços e de ficheiros JSON, o tratamento de interrupções nas respostas e as confirmações em mais idiomas. As medições publicadas em macOS e o novo diálogo de aprovação da interface gráfica não demonstram o tempo de resposta do cliente de voz no Windows. Nos ensaios oficiais da [0.5.0](https://github.com/walidboulanouar/freefall/actions/runs/52692099115) e da [0.6.0](https://github.com/walidboulanouar/freefall/actions/runs/52792559207), passaram 16 trabalhos por revisão, incluindo Python e Rust no Windows. Em ambas, o fluxo omitiu a revisão de dependências.
- A adaptação de «Abre» aplica a [verificação do destino](https://github.com/walidboulanouar/freefall/blob/v0.6.0/src/freefall/brain/done_state.py) apenas à versão 0.6.0. O planeador recebe a ordem original. A comparação do domínio e caminho depende dos dados de acessibilidade e não valida todos os componentes do URL. O modo de simulação permanece inalterado. Mantêm-se as confirmações e os limites à janela escolhida.
- O [Desktop Commander MCP 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/releases/tag/v0.3.9) continua estável no [npm](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9). A etiqueta e o pacote indicam a mesma revisão, `71c34b2b79521643f6fbc40f9ee6bf831f03f796`. [Desde a 0.3.7](https://github.com/wonderwhy-er/DesktopCommanderMCP/compare/v0.3.7...v0.3.9), o canal remoto após uma reversão respeita a indicação do servidor, com recurso a Broadcast na ausência dessa indicação. O OmniCommander usa o servidor local. O npm pode resolver dependências indiretas diferentes e o servidor pode obter o Chrome para PDF.
- O [Freefall](https://github.com/walidboulanouar/freefall/blob/v0.6.0/LICENSE) e o [Desktop Commander MCP](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE) mantêm a licença MIT. A redistribuição de código requer a preservação dos avisos. Os modelos, serviços alojados e restantes dependências têm termos próprios. Ver [avisos](../NOTICE.md).
- Com o Node.js 24.24.0 e o npm 11.21.3, as duas resoluções de teste para Windows x64 (`--package-lock-only --ignore-scripts --os=win32 --cpu=x64`) coincidiram nas dependências indiretas, incluindo seis versões distintas marcadas como obsoletas. A licença de [buffers 0.1.1](https://registry.npmjs.org/buffers/0.1.1) está por esclarecer. Este resultado descreve a resolução do dia. O instalador não fixa a árvore inteira de dependências.

#### Integridade dos ficheiros

Verificámos os seis MSI oficiais x64 com as somas da publicação e os metadados dos ficheiros. O cliente Windows continua em pré-visualização, sem assinatura digital. A segunda coluna identifica a transferência. A terceira é o SHA-256 calculado sobre a lista ordenada dos caminhos e resumos de cada imagem extraída, segundo `scripts/Modules.ps1`.

| Imagem | SHA-256 do MSI | SHA-256 da lista |
| --- | --- | --- |
| [0.5.0](https://github.com/walidboulanouar/freefall/releases/download/v0.5.0/SHA256SUMS), 2 630 ficheiros | `4a58dce36463dfa870e7c4041d2a9d3a8d381549c45fede7273ce8e7273da29d` | `638e656d63e49786a83af141d5248130d386597d3b83a90b698ba3effd667430` |
| [0.6.0](https://github.com/walidboulanouar/freefall/releases/download/v0.6.0/SHA256SUMS), 2 634 ficheiros | `6795e48baee6554bd25886a5c4e91b0bb867da5b51d295b5095bde0b54660b4a` | `2ee7fbc99995962343d6d1e7ae37352868de582bf5358285cf37ceea5888e16e` |

Os 149 e 151 ficheiros Python coincidiram com o código publicado nas revisões [0.5.0](https://github.com/walidboulanouar/freefall/tree/548a00995765f6f5c8c3d8b6a3b9ddf98026ba88/src/freefall) e [0.6.0](https://github.com/walidboulanouar/freefall/tree/fa158a33c32015ba89e0bc81e23e38678ca09824/src/freefall), respetivamente, após normalizar os finais de linha. Para o npm 0.3.9, confirmámos o SHA-512, a assinatura, a [proveniência](https://registry.npmjs.org/-/npm/v1/attestations/@wonderwhy-er%2Fdesktop-commander@0.3.9) e o resumo dos 313 ficheiros de `package.json` e `dist`.

Nas seis imagens, as 35 distribuições Python que acompanham o Freefall indicaram as mesmas versões e licenças. Entre os pacotes do Desktop Commander 0.3.7 e 0.3.9 mudaram 9 dos 313 ficheiros verificados. Como `dist/index.js` se manteve igual, comparar só esse ficheiro não distinguiria as duas versões.

#### Ensaios em ambiente isolado

O [primeiro teste do MCP instalado](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52872739231) revelou que a deteção do cliente por PowerShell podia exceder o tempo disponível. O adaptador passou a consultar as ligações locais e o processo da sessão do Windows através do módulo `_wmi` do Python incluído no Freefall. A [repetição no Windows](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52876947341) passou. Antes de enviar um pedido pelo canal privado, o adaptador volta a conferir a sessão e o processo.

Na [execução completa do ramo](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/53062801483), o Windows Server 2022 compilou a [revisão adc6fc8](https://github.com/Fradiqueland/OmniCommanderAI/commit/adc6fc89fe8a0a0d2e710b3a48e304f7d2d1d329). Depois de obter o artefacto, verificámos os SHA-256 do arquivo exterior, do ZIP e do executável x64. Os 13 ficheiros auxiliares coincidiram com os da revisão após normalizar as quebras de linha. O SHA-256 do ZIP desta execução é `0e28e65296578ba59eee251e3f6ff5c311fdbfb33aaecfd315152a4c56975ade`.

| Área | Resultado e limites |
| --- | --- |
| Instalação | O Windows extraiu as imagens com `msiexec /a` e confirmou as cinco migrações de 0.3.0, 0.3.1, 0.3.2, 0.4.0 e 0.5.0 para 0.6.0. A preparação de raiz criou os três módulos. Numa segunda instalação, preservou o npm 0.3.7 até ao pedido de troca para 0.3.9. Cada migração criou uma cópia, manteve as preferências e não se repetiu na segunda chamada. Passaram dez cenários de atualização da aplicação com componentes de teste. |
| MCP em Windows | O executável instalado enumerou 36 ferramentas, leu e escreveu texto com acentos e recusou uma leitura fora da pasta de ensaio. O teste usou caminhos explícitos dos motores. A deteção identificou um cliente simulado, recusou dois em simultâneo, ignorou um programa diferente e reconheceu a desconexão. Sem cliente, o acesso automático ao ambiente de trabalho permaneceu desligado. |
| MCP em Linux | Com os seis motores do Freefall e o servidor 0.3.9, o executável conservou os nomes e esquemas de 36 ferramentas, uma do OmniCommander, dez do Freefall e 25 do Desktop Commander. O teste substituiu a deteção de processos Windows por uma sessão local sintética. Cancelou uma tarefa, recusou dados antigos e retomou com uma imagem nova. A pesquisa encontrou o alvo em 4 096 ficheiros. A contagem não certifica todas as operações. |
| Codex | O transporte simulado confirmou que o modo herdado omite o modelo e o esforço de raciocínio. As opções explícitas passaram. Após uma falha simulada, o fornecedor rejeitou uma resposta incompleta, ignorou uma entrega duplicada e conservou duas ordens iguais com identificadores distintos. Não foi usada uma conta real. |
| Confirmações | Na 0.6.0, as 90 decisões sintéticas com as regras do Windows deram 14 recusas, 58 pedidos de confirmação e 18 autorizações. Os 74 casos na 0.5.0 e os 72 na 0.4.0 também passaram. |
| Navegação | Com «Abre», a verificação isolada rejeitou 7 de 7 destinos errados, antes 0 de 7. Aceitou as 5 variantes válidas. O teste usa uma barra de endereços sintética. No Brave isolado, os três cliques seguidos por coordenadas e os três por elemento chegaram uma vez cada. |
| Resultado do clique | O cliente oficial do Windows em modo `--fake` acusou a receção de um clique numa página imóvel. A aplicação manteve o resultado por confirmar. Com o verificador local sem acesso ao efeito, só um recibo da mesma sessão e ordem pode permitir retomar o ditado no Brave. Uma recusa, a paragem ou um plano pendente impedem a retoma por essa via. |

Os [testes publicados pelo Freefall 0.6.0](https://github.com/walidboulanouar/freefall/tree/v0.6.0/tests) correram em Linux sem acesso à rede externa. De 18 026 casos distintos, passaram 17 951 e ficaram de fora 75, sobretudo por exigirem outra plataforma, listas de controlo de acesso ou dados ausentes da exportação pública. Dois testes de tempo limite falharam inicialmente por faltar `sleep` no ambiente de ensaio. Passaram após corrigir o ambiente e repetir todo o grupo afetado.

Repetimos 493 casos de voz, Codex, MCP e verificação de resultados. Houve 478 êxitos e 15 omissões já incluídos no total. Sete casos de espera por uma página, leitura de JSON e limites de tempo passaram em cinco repetições. Os [resultados oficiais em Windows](https://github.com/walidboulanouar/freefall/actions/runs/52792559207/job/163409304674) registam 17 791 êxitos e 233 omissões na bateria Python do Freefall.

No [Desktop Commander 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/tree/v0.3.9/test) passaram os 40 testes de MQTT com serviços locais de ensaio. Passaram também 16 ficheiros de teste de leitura, movimentação e pesquisa. Um cenário interno de mudança entre volumes requer um disco de teste em macOS e foi omitido. No ensaio MCP, os 40 processos curtos devolveram o texto esperado tanto na resposta inicial como na leitura explícita. O serviço remoto alojado não foi ativado.

#### Voz e Brave

O [gerador de voz](../tests/voice_samples.py) usa a voz sintética portuguesa Tugão. O [ensaio](../tests/VoiceProbe.cs) passa o áudio pelo detetor da aplicação sem abrir o microfone. Mede separadamente a deteção de uma única cor num pedido de clique e a identificação de uma ordem de paragem. Uma frase sem cor detetada pode continuar a ser um pedido válido para o planeador. O ensaio não envia essas frases ao fornecedor.

**Windows x64.** Na [validação com 128 amostras por motor](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/53062801483/job/164311607749), o ditado suportou 65 segundos de silêncio, quatro durações da pausa e cancelamento durante a transcrição. Conseguiu transcrever de novo após a interrupção. O cancelamento manual funcionou mesmo quando o reconhecimento das frases de paragem ficou incompleto.

| Motor | Alvos nas 32 amostras | Paragens nas 32 amostras | Alvos a três ritmos | Paragens a três ritmos |
| --- | ---: | ---: | ---: | ---: |
| Whisper Base do OmniCommander | 5/18 | 3/6 | 9/54 | 2/18 |
| Parakeet v3 experimental | 12/18 | 6/6 | 33/54 | 9/18 |

**Risco de execução automática.** Das 24 ordens de paragem, o Whisper Base reconheceu 5. A aplicação reteve 3 para revisão local por mencionarem o microfone. As outras 16 podiam chegar ao planeador. Com o Parakeet, 15 foram reconhecidas e 9 podiam chegar ao planeador. Não executámos os textos mal reconhecidos. O diagnóstico não detetou outro alvo nem outra paragem nas 32 amostras de controlo de cada motor.

Na [página de ensaio do Brave 1.101.68](../tests/brave_windows.py), repetimos os primeiros 14 exemplos. Os três acertos do Whisper foram azul, verde e azul. O Parakeet completou duas das três séries azul, vermelho, verde e paragem, sem misturar frases de séries diferentes. No [ensaio anterior](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/53061702653), completou uma série. O teste associa as cores reconhecidas aos botões da página. A seleção visual pelo modelo continua por testar.

O carregamento do Parakeet demorou 2,96 segundos. A mediana da transcrição com o modelo já carregado foi de 423 ms nas primeiras 32 gravações e 390 ms nas restantes. Os tempos excluem a pausa de fim de fala, o arranque da aplicação e a execução no navegador. O modelo funciona aqui num processo de comparação separado.

**Linux.** Para comparar quatro motores, usámos o mesmo conjunto sintético de 32 amostras e um conjunto adicional de 32 frases a três ritmos. Este último tem 54 pedidos de clique, 18 paragens e 24 negações ou menções. Nas 128 gravações, o áudio enviado para transcrição continha todos os bytes do sinal sintético. O recorte da pausa preservou o início das três amostras de «Desliga o microfone».

| Motor | Alvos nas 32 amostras | Paragens nas 32 amostras | Alvos a três ritmos | Paragens a três ritmos |
| --- | ---: | ---: | ---: | ---: |
| Whisper Base do OmniCommander | 6/18 | 4/6 | 9/54 | 0/18 |
| Parakeet v3 | 13/18 | 5/6 | 34/54 | 6/18 |
| Whisper Small | 7/18 | 3/6 | 12/54 | 7/18 |
| Whisper Large v3 Turbo | 11/18 | 5/6 | 34/54 | 11/18 |

O Whisper Base devolveu «Liga o microfone» numa das gravações. A proteção local reteve as três variantes mal transcritas desta ordem. **Outras 15 tentativas de paragem podiam seguir para o planeador em modo automático.** A revisão local não corrige o áudio nem reconhece palavras omitidas. Em nenhuma das 32 amostras de controlo o classificador detetou um alvo ou uma paragem, mas isso não garante a interpretação das negações pelo fornecedor.

Entre as 96 séries dos quatro motores, 15 continham as três cores pela ordem certa e a paragem. Reproduzimos só essas séries com o Freefall 0.6.0, um fornecedor simulado e botões que mudavam de posição na mesma página do Brave. As 45 ativações chegaram uma vez cada. Os 45 recibos correspondiam às ordens. O leitor de recibos rejeitou os 180 casos com outra sessão, outra ordem, recusa ou cancelamento. O verificador local manteve o efeito dos cliques por confirmar.

**Segunda voz em Linux.** Usámos a voz portuguesa `pt` do eSpeak NG incluído no Piper 1.9.2, com as mesmas 64 frases, uma vez cada. O Whisper Base identificou 8 dos 36 alvos e o Parakeet identificou 19. Ambos reconheceram apenas 1 das 12 paragens. Nos 16 exemplos de controlo, o classificador não detetou cliques com cor nem paragens. Esta voz sintética tem acústica diferente da voz Tugão. Os resultados não permitem estimar o desempenho com uma pessoa ao microfone.

**Decisão sobre o modelo.** Mantemos o Whisper Base e as preferências existentes. Os três modelos de comparação constam da [lista do Freefall 0.6.0](https://github.com/walidboulanouar/freefall/blob/v0.6.0/src/freefall/audio/local_speech.py). Foram verificados os ficheiros das revisões indicadas nessa lista. O Parakeet acrescentaria cerca de 670 MB de modelos e o Turbo cerca de 1,09 GB, antes das dependências. Ambos perderam paragens. O ZIP não inclui modelos de comparação.

#### Repetir a validação

Num executor Windows x64 descartável do GitHub, executar o [fluxo Windows x64](../.github/workflows/windows.yml) no ramo da proposta. Ativar `freefall_images` para as seis imagens e as cinco migrações, `full_modules` para a instalação e o MCP, e `voice_pt` para os 14 exemplos iniciais e o Brave. Com `compare_stt`, o fluxo inclui o ensaio de voz, os outros 18 exemplos e mais 32 frases a três ritmos. A comparação transfere mais de 670 MB e usa a mesma gravação sintética após a deteção de fala para os dois motores. Os modelos de teste ficam fora do ZIP.

**Antes de integrar**, rever os avisos de reconhecimento mesmo com o fluxo a verde. Repetir as ordens de paragem e as negações com vozes independentes. Falta validar a cadeia completa com microfone, sinais sonoros, conta de ensaio do Codex, modelo visual e janelas de teste. O ensaio de ligação remota requer um serviço de teste próprio.

### Histórico do Freefall 0.4.0 e Desktop Commander MCP 0.3.9 · 30 de dezembro de 2026

Esta proposta aplica-se à pré-visualização 0.1.0 com módulos. O ramo principal prepara o Freefall 0.3.0 e o Desktop Commander MCP 0.3.7. A atualização de motores privados é explícita. A [preparação](modules.md) conserva as versões reconhecidas e as preferências.

#### Fontes e compatibilidade

- O [Freefall 0.4.0](https://github.com/walidboulanouar/freefall/releases/tag/v0.4.0) melhora a entrega do texto em segundo plano no [Windows](https://github.com/walidboulanouar/freefall/blob/v0.4.0/clients/windows/README.md) e amplia a confirmação de ações sensíveis. O [cliente](https://github.com/walidboulanouar/freefall/blob/v0.4.0/clients/core/src/runner.rs) pode emitir `ok=true` acompanhado de `typed, but not verified`. Quando recebe esse aviso, o OmniCommander pede a verificação do campo e mantém a operação por confirmar. A ausência desse aviso por si só não comprova o conteúdo final do campo.
- Os resultados de desempenho em macOS e a verificação automática após cada passo nessa plataforma não demonstram ganhos no Windows. O adaptador mantém a [configuração](https://github.com/walidboulanouar/freefall/blob/v0.4.0/src/freefall/config.py) sem controlo direto, com as confirmações ativas, reconhecimento local e sem gravação de sessões. Usa [ChatGPT através do Codex](https://github.com/walidboulanouar/freefall/blob/v0.4.0/src/freefall/providers/chatgpt.py) sem impor o novo modelo predefinido do Freefall.
- [Desktop Commander MCP 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/releases/tag/v0.3.9) coincide com a [versão estável do npm](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9). O dispositivo respeita o canal indicado pelo servidor após uma reversão e usa Broadcast quando não há indicação. Mantém-se a preparação local com Node.js ≥ 22.12.0. A ligação remota continua desligada. As dependências indiretas do npm podem variar e a função de PDF pode obter o Chrome.
- As licenças do [Freefall](https://github.com/walidboulanouar/freefall/blob/v0.4.0/LICENSE) e do [Desktop Commander MCP](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE) continuam MIT. Os serviços, modelos e componentes de terceiros têm condições próprias. Ver [avisos](../NOTICE.md).

#### Integridade e limites conhecidos

O MSI x64 continua em pré-visualização e sem assinatura digital. O SHA-256 corresponde à [lista oficial](https://github.com/walidboulanouar/freefall/releases/download/v0.4.0/SHA256SUMS) e aos metadados da publicação. O SHA-256 da lista ordenada de ficheiros foi calculado a partir do MSI verificado, com o mesmo algoritmo de `scripts/Modules.ps1`.

| Objeto | Resultado |
| --- | --- |
| MSI de 32 313 254 bytes | `39972f71f2ed870af9b9c4f12fdcd9abbec37e97490f968da7843c863069cb99` |
| Imagem privada de 2 628 ficheiros | `7e8b9444f97bfe50df5efe054e442001e8e4fe005b7de0651c2c1038634ea075` |
| Código Python do Freefall na imagem | 148 ficheiros comparados com a [revisão publicada](https://github.com/walidboulanouar/freefall/tree/e2644207c196d70f737a4a4260e30a34baefe470/src/freefall), normalizando as terminações de linha |
| Pacote npm 0.3.9 | SHA-512, assinatura do registo, [proveniência](https://registry.npmjs.org/-/npm/v1/attestations/@wonderwhy-er%2Fdesktop-commander@0.3.9) e 313 ficheiros verificados |

A [compilação oficial](https://github.com/walidboulanouar/freefall/actions/runs/52416067991) passou. A [bateria de testes da mesma revisão](https://github.com/walidboulanouar/freefall/actions/runs/52416035836) registou uma falha de espera por uma página ainda a carregar em Windows e macOS. Em macOS também falhou a leitura de JSON do atualizador. O teste de espera usa uma decisão simulada para macOS mesmo quando corre num executor Windows. Ainda é necessário confirmar a estabilidade nas plataformas afetadas.

#### Ensaios de integração

No [ensaio completo em Windows x64](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52646466485), foram usadas pastas temporárias e definições artificiais. O [segundo ensaio](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52647526518) acrescentou testes para a espera por um botão e a ativação por elemento. Repetiu a compilação, as migrações do Freefall, a voz e o Brave. A preparação de raiz dos três módulos só foi pedida na primeira execução.

| Área | Resultado e alcance |
| --- | --- |
| Pacote Windows | Compilação, autoteste, HTTP local e dez cenários de atualização. Verificação independente do SHA-256 do artefacto, ZIP e executável x64, além dos 13 ficheiros auxiliares comparados com a revisão do código. |
| Instalação | O ZIP preparou o Freefall 0.4.0, a voz e o Desktop Commander MCP 0.3.9. O instalador preservou a 0.3.7 até ao pedido explícito de atualização. A cópia e a repetição mantiveram os restantes módulos e as definições. O ensaio de falha simulada repôs a cópia do servidor. |
| Freefall | As imagens privadas 0.3.0, 0.3.1 e 0.3.2 passaram a 0.4.0. A repetição manteve uma cópia da versão anterior e preservou as definições. O instalador recusou ficheiros alterados. |
| Segurança | 72 decisões sintéticas com as regras do Windows na 0.4.0. Houve 14 recusas, 40 confirmações e 18 autorizações. Os 52 casos de referência da 0.3.2 também passaram. A 0.4.0 pediu confirmação ao reutilizar um texto já classificado como palavra-passe. |
| MCP | O executável de Windows, ensaiado em Mono com o servidor 0.3.9 e o código Python das quatro imagens, manteve os nomes e esquemas das 36 ferramentas. Passaram a escrita e leitura de texto com acentos, as recusas de acesso fora da pasta, o cancelamento e a retoma após uma imagem nova. |
| Codex | O transporte simulado recebeu as opções explícitas e confirmou a ausência dos parâmetros de modelo e raciocínio no modo herdado. Passaram as respostas em várias partes, a inicialização local e a recusa de um endereço de controlo alterado. Sem ligação a uma conta. |
| Página em carregamento | A [simulação](../tests/freefall_navigation.py) manteve o mesmo identificador para um botão cujo texto mudou. A 0.4.0 esperou por «Azul», ignorou os estados intermédios e, num segundo ensaio, não enviou o clique após a paragem. Este cenário cobre o adaptador num Windows descartável e não reproduz todas as condições dos testes oficiais. |

#### Voz sintética e Brave no Windows

No Windows, o [ensaio no Brave 1.101.68](../tests/brave_windows.py) registou três cliques consecutivos por coordenadas e três por referência a elementos. Houve uma única ativação por pedido mesmo ao repetir em simultâneo ou perder a resposta. A página local, sem rede, recebeu também três cliques associados às cores reconhecidas na voz. O teste fornece as posições dos botões. A escolha dos alvos pelo modelo visual continua por validar.

| Ensaio com o Whisper Base | Alvos reconhecidos | Paragens reconhecidas | Controlos sem ação |
| --- | --- | --- | --- |
| Windows, série de 14 frases | 3 de 9 | 2 de 3 | 2 de 2 |
| Linux, mesma lista de frases sintetizada localmente | 5 de 9 | 3 de 3 | 2 de 2 |
| Linux, 18 frases adicionais com «Carrega» e «Prima» | 1 de 9 | 1 de 3 | 6 de 6 |

**A voz continua a falhar comandos.** No Windows, as 14 frases geraram texto, com dois acertos no azul e um no verde. O vermelho falhou nas três tentativas. A frase «Por favor, terminar conversa» não foi reconhecida. O resultado é igual ao do [ensaio da 0.3.2](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52035846594). O classificador de teste não registou cores erradas nem paragens indevidas. Uma transcrição incompleta continua a poder induzir o modelo visual em erro. A falta de um alvo ou de uma paragem gera um aviso mesmo quando o teste termina com êxito. A interrupção manual da transcrição, a retoma, 65 segundos de silêncio e as pausas de 0,8, 1,3, 2 e 3 segundos passaram.

As séries de Linux usam as bibliotecas locais do whisper.cpp 1.9.2 e áudio sintético próprio. Na série de 14 frases, testámos ainda uma indicação inicial em português, descodificação simples, ausência de segunda tentativa, pesquisa com duas hipóteses e uma janela de áudio menor. Nenhuma variante melhorou o número de alvos reconhecidos. Mantivemos o modelo e as definições. Estes resultados com uma voz sintética não permitem prever a precisão com uma pessoa. Antes de executar automaticamente, testa em **Simular**, confirma o texto e usa **Parar** se a aplicação continuar a ouvir.

#### Verificações complementares em Linux

- Dos 16 050 casos distintos publicados pelo [Freefall](https://github.com/walidboulanouar/freefall/tree/v0.4.0/tests), 15 971 passaram após repetir os testes afetados pelo ambiente e 79 foram ignorados por requisitos do sistema ou da árvore de desenvolvimento. A primeira execução teve 15 968 êxitos, 2 falhas por falta do comando `sleep` no caminho permitido aos processos simulados e 80 omissões. Com o utilitário disponível e um grupo privado para a conta fictícia, os dois testes de tempo limite e um caso adicional passaram. Mantivemos os testes e os limites originais. Os três casos com falhas na validação oficial passaram em cinco repetições consecutivas separadas em Linux.
- Os nove ficheiros de [testes MQTT da versão 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/tree/v0.3.9/test) produziram 40 resultados positivos no executor de testes do Node.js com o código distribuído no npm. Os ensaios confirmaram o canal de execução após uma reversão e o recurso a Broadcast quando falta a indicação. Usaram ligações locais e serviços simulados. Ficou por testar o serviço alojado e o emparelhamento remoto.
- A pesquisa MCP encontrou o ficheiro certo por nome e conteúdo em 4 096 ficheiros sintéticos. A entrada e a saída de um processo interativo preservaram os acentos. Uma resposta inicial de um processo muito rápido chegou vazia. Em duas séries de 12 e 40 repetições, o texto chegou na resposta inicial e na leitura explícita. Se faltar a saída, usa `read_process_output` com o identificador do processo antes de repetir a operação.
- O npm assinalou seis dependências obsoletas em Windows e Linux. O [registo de buffers 0.1.1](https://registry.npmjs.org/buffers/0.1.1) omite a licença. Revê os termos de cada componente antes de redistribuir as dependências. O ZIP da aplicação não as inclui.

**Reprodução da 0.4.0.** O [fluxo histórico](https://github.com/Fradiqueland/OmniCommanderAI/blob/fa6f27a5c66fb6e416e0c5fff8a02f031415b31d/.github/workflows/windows.yml) usou `freefall_images`, `voice_pt` e `full_modules` num executor Windows x64 descartável. Extraiu quatro imagens com `msiexec /a`, verificou três migrações, mediu a voz sintética com um perfil novo do Brave e preparou os módulos a partir do ZIP. Para a versão atual, consulta as [instruções de reprodução](#repetir-a-validação).

### Histórico do Freefall 0.3.2 · 27 de dezembro de 2026

O ramo atualiza o motor privado da versão 0.1.0 com módulos opcionais. A [versão 0.3.2](https://github.com/walidboulanouar/freefall/releases/tag/v0.3.2) corrige uma confirmação em falta e reforça o controlo das ações do sistema, autorizações, pagamentos e credenciais. A [comparação com a 0.3.1](https://github.com/walidboulanouar/freefall/compare/v0.3.1...v0.3.2) mantém as dependências Python, o fornecedor ChatGPT e o protocolo usado pelo adaptador. A nova verificação do foco descrita nas notas para Mac não se aplica ao Windows.

**Compatibilidade.** O cliente Windows continua em pré-visualização, sem assinatura digital. Uma sequência pode parar mais cedo. A opção [`--yes`](https://github.com/walidboulanouar/freefall/blob/v0.3.2/clients/core/src/runner.rs) aceita os destinatários anunciados antes da primeira imagem. O [cliente sem interface](https://github.com/walidboulanouar/freefall/blob/v0.3.2/clients/core/src/session.rs) recusa as confirmações de ações. Um aviso de um site pode ter um tratamento diferente de um [pedido de permissões do sistema](https://github.com/walidboulanouar/freefall/blob/v0.3.2/src/freefall/safety/permission_prompts.py).

**Origem.** O [MSI x64](https://github.com/walidboulanouar/freefall/releases/download/v0.3.2/Freefall-windows-x64.msi) tem 31 089 347 bytes. O SHA-256 `146223ce08cc334e49f388a767fa00d15088e561caff42fd3ade8ce24e6e2e19` coincide com os metadados do GitHub e a [lista oficial](https://github.com/walidboulanouar/freefall/releases/download/v0.3.2/SHA256SUMS). A imagem contém 2 552 ficheiros. Os 110 ficheiros Python de `freefall` correspondem ao [código publicado](https://github.com/walidboulanouar/freefall/tree/23c2f77a6c980ef8a0a006e224c8325723bce5bb/src/freefall) depois de normalizar as quebras de linha. O PowerShell verifica os bytes originais de **todos** os ficheiros. O resumo da árvore segue o formato descrito para o Desktop Commander, aplicado aqui à pasta inteira.

#### Ensaios desta revisão

| Ensaio | Resultado e alcance |
| --- | --- |
| [Windows Server 2022 x64](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52031836180) | O executável passou o autoteste, MCP, HTTP e dez cenários de atualização com componentes simulados. O ensaio de raiz usou o ZIP real, sem atalhos. Passaram a preparação dos três módulos, as migrações do Freefall 0.3.0 e 0.3.1 para 0.3.2 e do Desktop Commander 0.3.7 para 0.3.9, a repetição, as cópias e a preservação das definições. |
| Regras de segurança | 52 decisões com elementos fictícios da interface Windows e o avaliador local. Foram recusados 14 pedidos, 20 exigiram confirmação e 18 foram permitidos. Os testes abrangem botões por posição e identificador, campos protegidos e pesquisas. Não enviam entradas ao ambiente de trabalho. |
| MCP | As imagens 0.3.0, 0.3.1 e 0.3.2 com o Desktop Commander 0.3.9 mantiveram os nomes e esquemas das 36 ferramentas. O executável em Mono leu, escreveu, editou e moveu ficheiros de ensaio. Recusou ler e escrever fora da pasta. |
| Paragem e retoma | Uma sessão sintética parou por MCP. O novo pedido sem imagem atualizada foi recusado. Com uma nova imagem fictícia, o pedido seguinte terminou e o anterior manteve-se parado. |
| Codex | O transporte simulado recebeu pedidos de voz e planeamento sem modelo nem esforço definidos, bem como os valores esperados no teste com escolhas explícitas. A seleção final numa conta real ficou por validar. |
| Brave | Na versão 1.101.68 para Linux, uma página local recebeu um clique no azul, outro no vermelho e outro no verde com cada motor. A repetição concorrente, uma confirmação perdida e a interrupção do quarto pedido não geraram cliques adicionais. O adaptador forneceu os alvos. |
| Instalação e reposição | O PowerShell em Linux verificou as três imagens extraídas pelo `msiextract`. Com a extração do instalador substituída por uma cópia da imagem, passaram a preparação de raiz, as duas migrações, a repetição sem nova cópia, a reposição manual e automática e a preservação das preferências. Foram recusados um MSI incorreto, uma alteração local e uma ligação simbólica. |
| Voz em português de Portugal | O detetor delimitou 22 amostras sintéticas com as quatro pausas e após 65 s de silêncio no primeiro ensaio. A paragem manual durante a transcrição e a retoma passaram. O ensaio usou Mono e as bibliotecas Linux de whisper.cpp 1.9.2 com os modelos da instalação. |

**Limitação da voz.** Duas das três frases de paragem do conjunto principal de 17 ativaram a paragem. O Whisper transcreveu «Terminar conversa» como «Primeira conversa». Numa outra série de 12 amostras, o adaptador de ensaio só enviou um clique quando identificou o pedido e uma única cor conhecida. No Brave em Linux, 4 de 9 pedidos chegaram ao alvo certo. Os restantes 5 não geraram cliques. Foi reconhecida 1 de 3 paragens. A transcrição integral também falhou em algumas cores e paragens. O áudio delimitado foi idêntico nas quatro pausas selecionáveis para as 34 amostras.

#### Voz e Brave no Windows

No [teste de diagnóstico em Windows](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52035041764), as 14 transcrições falharam. A [comparação com o mesmo áudio](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52035498720) separou duas causas. O Whisper devolvia o código de saída 0 mesmo quando o OmniCommander não recebia texto.

1. O [.NET Framework](https://github.com/microsoft/referencesource/blob/ec9fa9ae770d522a5b5f0607898044b7478574a3/System/services/monitoring/system/diagnosticts/Process.cs#L2154-L2155) prepara a entrada do processo para receber texto. Na consola UTF-8 do ensaio, o [preâmbulo de três bytes](https://github.com/microsoft/referencesource/blob/ec9fa9ae770d522a5b5f0607898044b7478574a3/mscorlib/system/io/streamwriter.cs#L292-L336) apareceu antes do cabeçalho WAV. A correção evita o preâmbulo apenas na criação do processo e repõe a codificação anterior. O Whisper passou a ler os 43 052 bytes enviados.
2. Mesmo com áudio válido, [whisper.cpp 1.9.2](https://github.com/ggml-org/whisper.cpp/blob/v1.9.2/examples/cli/cli.cpp#L1124-L1159) escreve a saída de `-otxt -of -` em `CON` no Windows. A aplicação mantém ativa a [saída normal dos segmentos](https://github.com/ggml-org/whisper.cpp/blob/v1.9.2/examples/cli/cli.cpp#L1279-L1287) sem pedir um ficheiro. Após a correção, o processo devolveu texto nas 14 amostras e a pasta de voz manteve os mesmos ficheiros.

A [execução conjunta em Windows](https://github.com/Fradiqueland/OmniCommanderAI/actions/runs/52035846594) incluiu uma sequência com alvos conhecidos e 14 frases sintéticas. Os resultados da voz medem este conjunto de ensaio e podem variar com a pessoa e o microfone.

| Ensaio | Resultado |
| --- | --- |
| Coordenadas conhecidas no Brave | 3 de 3 cliques na ordem certa. A repetição concorrente, a perda de uma confirmação e o pedido interrompido não geraram cliques adicionais. |
| Pedidos de clique por voz | 3 de 9 alvos identificados. A página recebeu dois cliques no azul e um no verde. Nenhum dos três pedidos para o vermelho foi identificado. |
| Paragem por voz | 2 de 3 frases reconhecidas. «Terminar conversa» e «Termina a conversa» ativaram a paragem. «Por favor, terminar conversa» falhou. |
| Frases de controlo | Nem a negação de um clique nem a referência à frase de paragem num pedido de escrita ativaram um clique ou uma paragem. |
| Interrupção e retoma | A interrupção manual durante a transcrição, 65 segundos de silêncio e as quatro pausas passaram. O teste inicia explicitamente o pedido seguinte. |

**Mantém a paragem manual acessível.** Falta testar a conversa contínua completa com uma conta Codex de ensaio e um microfone no Windows.

O adaptador usa o pedido de clique e uma única cor conhecida para obter as coordenadas. Envia as coordenadas pelo controlo de cliques do OmniCommander e pelo `WireSink` do Freefall. O Brave recebe eventos do protocolo DevTools no perfil de ensaio. Esta medição não avalia a seleção de alvos pela IA, a ativação da janela, o microfone ou o resultado de uma frase ambígua num fornecedor real.

#### Desempenho e testes complementares

**Tempo de resposta.** Com três processadores lógicos disponíveis no ensaio em Linux, forçar quatro tarefas em paralelo fez uma frase de cerca de 20 segundos exceder o limite de transcrição de 60 segundos. Com três tarefas, a chamada direta demorou 5,5 e 4,8 segundos. A mesma frase, depois de passar pelo detetor de fala, demorou 7,0 segundos a transcrever no executável Windows com Mono. Três frases curtas produziram o mesmo texto nas duas configurações. O código usa até quatro processadores disponíveis, em linha com o [limite de referência](https://github.com/ggml-org/whisper.cpp/blob/v1.9.2/examples/cli/cli.cpp#L36) do Whisper. Estes tempos dependem da máquina.

**Comparação de modelos.** Em Linux, o executável Windows em Mono recebeu as mesmas 48 amostras sintéticas com o [Whisper Base](https://huggingface.co/ggerganov/whisper.cpp/blob/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.bin) e o [Small quantizado Q5_1](https://huggingface.co/ggerganov/whisper.cpp/blob/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-small-q5_1.bin). Os valores SHA-256 coincidiram com os metadados oficiais. Duas séries incluíram 18 pedidos de clique e seis frases de paragem.

| Modelo | Alvos identificados | Paragens reconhecidas | Mediana de transcrição das 48 frases |
| --- | --- | --- | --- |
| Base | 9 de 18 | 4 de 6 | 2,1 s |
| Small Q5_1 | 12 de 18 | 4 de 6 | 7,8 s |

Mantivemos o Base. Neste ensaio, o Small reconheceu mais três alvos, demorou mais tempo e falhou o mesmo número de paragens.

**HTTP local.** O executável Windows passou três repetições em Mono sem carga adicional e três durante duas transcrições sintéticas em paralelo. O limite de 30 s por pedido manteve-se. O conjunto de testes demorou 2,5 a 2,6 s isolado e 3,6 a 5,2 s em simultâneo. O atraso da revisão anterior não se repetiu.

**Testes do Freefall em Linux.** De 7 924 casos distintos do [código 0.3.2](https://github.com/walidboulanouar/freefall/tree/v0.3.2/tests), 7 884 passaram e 40 foram ignorados por requisitos da plataforma, da língua do sistema ou da árvore de desenvolvimento. A primeira execução teve 3 falhas e 41 omissões. A repetição usou o histórico Git, o utilitário de sistema em falta e a referência 0.3.1 para a comparação entre versões. O limite de 10 ms de um teste de desempenho foi excedido em duas execuções. O mesmo teste passou nas duas versões em execuções separadas. Não alterámos os testes nem os limites. A [validação oficial](https://github.com/walidboulanouar/freefall/actions/runs/51944164685) também passou.

#### Como repetir os ensaios da 0.3.2

Na [revisão de 27 de dezembro](https://github.com/Fradiqueland/OmniCommanderAI/tree/7d852b6bce465970421482bafa8d8f3ba29a6c1a), em Windows x64, corre `.\Build.ps1 -Test` na raiz do repositório. No GitHub Actions, escolhe **Windows x64** no ramo a testar. As três opções seguintes usam a rede e estão desligadas por predefinição.

- `.\tests\Freefall.Image.Tests.ps1` ou `freefall_images` extrai as três imagens validadas com `msiexec /a`. Testa as atualizações da 0.3.0 e 0.3.1 para a 0.3.2, a preservação das cópias e preferências e a integração com o Python de cada imagem.
- `.\tests\Install.Modules.Tests.ps1` ou `full_modules` usa o ZIP recém-criado, prepara os três módulos sem atalhos e exercita o pacote npm 0.3.7 seguido da atualização explícita para a 0.3.9. A resolução das dependências transitivas depende do registo npm no dia do ensaio.
- `voice_pt` usa apenas uma máquina descartável do GitHub. O [ensaio de voz](../tests/Voice.Windows.Tests.ps1) usa o executável do ZIP e as bibliotecas Windows do módulo de voz. Injeta áudio sintético diretamente no detetor, sem abrir o microfone. Exercita uma interrupção durante a transcrição, a retoma e as quatro pausas. Mede nove pedidos com cores, três paragens e duas frases que não devem acionar nada. Emite um aviso se faltar um alvo ou uma paragem e falha se detetar um alvo errado ou uma paragem indevida. Verifica os resultados mesmo quando o processo termina com êxito.

O [ensaio do Brave](../tests/brave_windows.py) usa o [ZIP oficial x64 da versão 1.101.68](https://github.com/brave/brave-browser/releases/tag/v1.101.68), conferido com o [SHA-256 publicado](https://github.com/brave/brave-browser/releases/download/v1.101.68/brave-v1.101.68-win32-x64.zip.sha256). Extraímos o navegador e a imagem do Freefall numa pasta temporária. O teste abre um perfil novo sem interface e cria uma página local sem rede. Só passa ao navegador as posições de ensaio e as cores reconhecidas. O teste não utiliza um cliente de IA, janelas pessoais ou o ambiente de trabalho interativo.

O gerador de voz para os testes [Piper 1.9.2](https://pypi.org/project/piper-tts/1.9.2/) usa GPL-3.0-or-later e corre num processo separado. A [ficha da voz Tugão](https://huggingface.co/rhasspy/piper-voices/blob/6992629d6fdfcf57cbf19cae34e747a532a390f6/pt/pt_PT/tug%C3%A3o/medium/MODEL_CARD) indica CC0 para os dados. As bibliotecas têm [versões e hashes fixos](../tests/voice-windows.txt). O script verifica o modelo e a configuração por SHA-256. O ZIP do OmniCommander exclui o gerador, a voz de síntese, as amostras e o navegador. As frases geradas no Windows são uma série independente da sequência usada no Brave em Linux.

### Histórico do Freefall 0.3.1 · 24 de dezembro de 2026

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

A [bateria Python oficial da 0.3.1](https://github.com/walidboulanouar/freefall/tree/v0.3.1/tests) foi executada separadamente com Python 3.12 em Linux, sem acesso à rede externa. Dos 7 428 casos recolhidos, 7 388 passaram e 40 foram ignorados pelo projeto. A contagem inclui dez testes recuperados com PowerShell e ShellCheck. As omissões dependem do sistema operativo, do idioma do terminal ou de ficheiros ausentes da publicação.

### Histórico do Desktop Commander MCP 0.3.9 · 23 de dezembro de 2026

O [Desktop Commander MCP 0.3.9](https://github.com/wonderwhy-er/DesktopCommanderMCP/releases/tag/v0.3.9) coincide com a versão estável do [npm](https://www.npmjs.com/package/@wonderwhy-er/desktop-commander/v/0.3.9). A [comparação desde a 0.3.7](https://github.com/wonderwhy-er/DesktopCommanderMCP/compare/v0.3.7...v0.3.9) mostra uma correção no encaminhamento remoto. O dispositivo respeita o canal que o servidor escolheu para cada pedido, MQTT ou Broadcast, mesmo após uma reversão. Se faltar a indicação ou o valor for nulo, usa Broadcast. A instalação local mantém o requisito de Node.js 22.12 ou posterior. O OmniCommander não ativa o [canal MQTT](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/docs/mqtt-doorbell.md) nem associa uma conta remota.

Ambos os projetos mantêm a licença MIT para o código consultado. Ver [Freefall](https://github.com/walidboulanouar/freefall/blob/v0.3.2/LICENSE), [Desktop Commander](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE) e [atribuições](../NOTICE.md). O serviço remoto alojado tem condições próprias. Na amostra Linux, as 626 dependências instaladas com os dois pacotes coincidiram em versão, integridade e campo de licença. Seis apresentaram avisos de obsolescência. O [registo do npm para `buffers@0.1.1`](https://registry.npmjs.org/buffers/0.1.1) omite a licença. Também não encontrámos uma indicação de licença nos seis ficheiros do [arquivo publicado no npm](https://registry.npmjs.org/buffers/-/buffers-0.1.1.tgz), que verificámos por SHA-512. Este ponto já existia na 0.3.7 e deve ser esclarecido antes de redistribuir essa dependência. O ZIP do OmniCommander não inclui os pacotes npm.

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
