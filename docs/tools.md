# Ferramentas dentro do OmniCommander AI

O painel **Ferramentas** apresenta as operações nativas e as dos [módulos instalados](modules.md). Podes usá-lo diretamente, sem abrir um editor, configurar um cliente de IA ou iniciar o microfone.

## Primeira consulta

1. Abre **Ferramentas** e escolhe **Ligar ferramentas**. Confirma o arranque dos módulos locais de confiança. O Desktop Commander MCP 0.3.9 pode descarregar o Chrome para produzir PDF se não encontrar Chrome ou Chromium.
2. Escolhe `omni_status` na lista. Conserva `{}` nos argumentos. O painel da direita apresenta a descrição e o esquema fornecidos pelo módulo.
3. Escolhe **Rever e executar**. A janela mostra o nome e os argumentos que vão ser enviados. **Cancelar** fecha a janela sem enviar o pedido. **Executar uma vez** pede o estado local e mostra o resultado em texto.
4. Com o módulo Desktop Commander, escolhe `list_directory`. O exemplo sugere a pasta Documentos da tua conta. Altera o caminho se preferires e volta a confirmar. **Exemplo** repõe os argumentos de partida e substitui a edição atual.

Cada mudança de ferramenta apresenta um novo exemplo. O resultado anterior mantém o nome da ferramenta que o produziu até à próxima execução, limpeza ou fim da sessão. O botão **Limpar resultado** só apaga o texto apresentado no painel.

## Trabalhar na mesma sessão

A lista de operações é obtida em cada ligação. Para procurar ficheiros com o Desktop Commander, escolhe `start_search` e adapta os argumentos ao diretório pretendido. Os caminhos em JSON usam duas barras invertidas.

```json
{
  "path": "C:\\Trabalho",
  "pattern": "relatorio",
  "searchType": "files",
  "maxResults": 20
}
```

O resultado da pesquisa pode incluir um identificador de sessão. Mantém as ferramentas ligadas, escolhe `get_more_search_results` e indica o valor devolvido em `sessionId`. Podes consultar `list_searches` ou terminar a pesquisa com `stop_search`. De forma semelhante, as ferramentas de acompanhamento de processos usam o identificador `pid` devolvido ao iniciar o processo. Confirma sempre qual é o processo antes de enviar comandos ou encerrar uma tarefa.

As ferramentas visuais do Freefall precisam de uma janela ligada ao motor. Consulta `freefall_status` para verificar a ligação. A lista de ferramentas pode estar disponível mesmo sem janela ativa.

## Permissões e limites

- **Trata cada pedido como uma ação real.** A simulação escolhida no painel de voz não protege pedidos a outras ferramentas. Confirma o nome, os caminhos, os dados e os efeitos antes de permitir uma operação. Recusa qualquer pedido inesperado. Os módulos têm as permissões da tua conta e podem manter registos próprios, alterar ficheiros ou comunicar pela rede.
- O painel apenas apresenta texto. Descrições e resultados podem conter instruções de terceiros. O painel não interpreta os resultados como comandos. Conteúdo não textual é omitido. Os argumentos admitem até 65 536 caracteres e o resultado apresentado até 200 000. O módulo valida o seu próprio esquema.
- Para voltar a descobrir módulos, usa **Desligar** e **Ligar ferramentas**. Desligar, parar as tarefas ou fechar a aplicação termina esta sessão e pode fechar processos iniciados por ela. Guarda o trabalho primeiro. Uma operação já efetuada não é revertida. Em caso de interrupção verifica o resultado antes de tentar outra vez. A aplicação não repete o pedido por iniciativa própria.
- As sessões de [outros clientes MCP](mcp.md) são independentes deste painel. Não partilham identificadores de pesquisas, processos ou aprovações.
