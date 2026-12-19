# Ficheiros e processos

O painel funciona com as bibliotecas do Windows. Podes usá-lo sem voz, modelo de IA ou ligação MCP. O histórico da aplicação recebe o tipo de operação concluída. A pesquisa e o editor deste painel não enviam nomes de ficheiros nem conteúdo para um modelo.

## Ficheiros

1. Começa nos Documentos, clica em **Escolher…** ou escreve o caminho da pasta e prime **Enter**.
2. Na segunda caixa, escreve parte de um nome e clica em **Procurar**. A pesquisa inclui as subpastas. Com **No texto**, a mesma pesquisa procura o termo dentro dos ficheiros. Usa **Parar** para interromper a pesquisa ou **Ir** para regressar à lista da pasta.
3. Faz duplo clique numa pasta para entrar ou num ficheiro de texto para ler e editar. **Ctrl + S** guarda as alterações após confirmação. Se o conteúdo no disco tiver mudado desde a abertura, o editor recusa a substituição.
4. **Novo texto** e **Nova pasta** criam elementos. **Copiar…** e **Mover…** atuam sobre um ficheiro selecionado. Para mudar o nome, escolhe **Mover…** e escreve o novo nome na mesma pasta. Escolhe um destino livre. Estas operações recusam substituir ficheiros existentes.

A listagem e a pesquisa mostram até 1 000 resultados. A pesquisa ignora pontos de reanálise, incluindo ligações e alguns ficheiros disponíveis apenas na nuvem. O editor e a pesquisa por conteúdo aceitam texto UTF-8 até 1 MiB. A pesquisa ignora ficheiros incompatíveis e subpastas sem permissão de leitura. Para procurar numa localização de rede, confirma primeiro que confias no destino.

## Processos

**Processos** mostra os processos da sessão atual do Windows. Usa **Atualizar** para obter uma nova leitura da memória e das janelas.

- **Iniciar aplicação…** permite escolher um executável local de confiança. Verifica o caminho completo na confirmação. O painel inicia o programa sem argumentos e sem pedir elevação.
- **Pedir saída** envia um pedido normal de fecho à janela da aplicação escolhida. O programa pode recusar ou pedir que guardes o teu trabalho. A operação verifica a identidade do processo e nunca força o encerramento.
- Para iniciar ou fechar aplicações, abre o OmniCommander AI sem privilégios de administrador.

## Verificação manual

Numa pasta de testes, cria uma subpasta e um texto com «Olá, mundo». Volta à pasta inicial, pesquisa por «MUNDO» com **No texto** ativo e confirma que aparece o texto. Abre-o, altera-o externamente e confirma que o editor impede a substituição do ficheiro alterado. Testa uma cópia para um nome novo e uma segunda para o mesmo nome. A segunda deve ser recusada. Para verificar a gestão de processos, abre um editor de texto de confiança, atualiza a lista e pede a saída apenas dessa janela, sem outros documentos abertos.
