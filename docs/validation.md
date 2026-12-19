# Validação da versão 0.1.0

A versão é uma pré-visualização. Os testes abaixo distinguem comunicação, execução e simulação.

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

## Verificação manual antes de substituir o ambiente anterior

1. Cria uma pasta de ensaio e seleciona-a em **Comando → Pasta de trabalho**. Cria um ficheiro `notas.txt` com conteúdo fictício.
2. Escolhe **Assistente**, pede uma cópia com nome diferente e revê o plano. Confirma o resultado no gestor de ficheiros. Repete com o mesmo destino e verifica a recusa de substituição.
3. Abre uma página de teste sem contas privadas no Brave. Experimenta primeiro **Simular**, depois **Executar** com um botão inofensivo. Faz dois pedidos sucessivos e confirma que cada pedido produz um único clique.
4. Confirma a retoma da escuta, a pausa superior a um minuto e a paragem por voz. Confirma que o microfone fica desligado após bloquear o computador.
5. Testa cada cliente MCP necessário com `omni_status` antes de lhe confiar ferramentas que alterem o sistema. Verifica também as funções de acesso remoto das quais dependes. Mantém o serviço remoto se precisares de gerir dispositivos a partir da nuvem.
