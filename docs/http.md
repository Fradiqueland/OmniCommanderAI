# MCP por HTTP no próprio computador

Para clientes que lançam um programa local, usa os [perfis MCP por stdio](mcp.md). A opção `--http` destina-se a clientes locais que aceitam **Streamable HTTP** com saída JSON e o cabeçalho `Authorization: Bearer`. O endereço é `http://127.0.0.1:47391/mcp`. O painel e o modo `--mcp` não ativam este serviço.

## Iniciar e testar

No PowerShell, na pasta do executável, gera uma chave aleatória temporária. O exemplo testa a ligação sem mostrar a chave no terminal. Não guardes a chave no GitHub, em ficheiros de projeto, no histórico da consola ou em variáveis permanentes.

```powershell
$bytes = New-Object byte[] 32
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$token = [BitConverter]::ToString($bytes).Replace('-', '')
$env:OMNI_MCP_TOKEN = $token
$env:OMNI_HTTP_TOOLS = ''
try {
    $omni = Start-Process -FilePath '.\OmniCommanderAI.exe' -ArgumentList '--http' -PassThru
} finally {
    Remove-Item Env:OMNI_MCP_TOKEN, Env:OMNI_HTTP_TOOLS -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 1
if ($omni.HasExited) { throw "O servidor não iniciou. Código $($omni.ExitCode)" }
$headers = @{ Authorization = "Bearer $token"; 'MCP-Protocol-Version' = '2025-06-18' }
$uri = 'http://127.0.0.1:47391/mcp'
$body = '{"jsonrpc":"2.0","id":1,"method":"tools/list","params":{}}'
(Invoke-RestMethod -Uri $uri -Method Post -ContentType 'application/json' -Headers $headers -Body $body).result.tools
```

Por predefinição aparece apenas `omni_status`, que confirma o funcionamento da ponte sem ler ficheiros, consultar janelas ou iniciar motores externos. Para usar um cliente compatível, fornece a chave temporária da variável `$token` através do mecanismo de segredos do próprio cliente. O cabeçalho HTTP tem de conter o prefixo `Bearer ` seguido dos 64 caracteres hexadecimais da chave. A validação verifica o formato. A segurança depende de gerar sempre os 32 bytes aleatórios.

Para autorizar ferramentas concretas, encerra o processo e repete os passos com uma chave nova, substituindo a linha de `OMNI_HTTP_TOOLS` por exemplo por `$env:OMNI_HTTP_TOOLS = 'freefall_status'`. A lista aceita nomes exatos separados por vírgulas, sem curingas. Uma ferramenta só aparece se o respetivo módulo estiver disponível. A descoberta inicia os fornecedores configurados. Confia apenas nos módulos e clientes que conheces. Quem tiver a chave pode executar **qualquer operação permitida pelas ferramentas escolhidas**, sem nova confirmação no painel. Evita ferramentas de terminal, escrita, leitura de dados privados ou controlo do computador por esta via.

Para terminar, aguarda a conclusão de pedidos em curso e executa na mesma janela do PowerShell

```powershell
if (!$omni.HasExited) { $omni.Kill(); $omni.WaitForExit() }
$omni.Dispose()
Remove-Variable token, headers, bytes, omni
```

O código de saída 2 indica chave ou lista inválida. O código 3 indica que o Windows não permitiu registar o endereço, por exemplo por conflito de porta ou restrições do HTTP.sys. Nessa situação usa `--mcp`. Não eleves o assistente nem abras portas na firewall para resolver o conflito.

## Alcance e limitações

- Servidor sem estado, um pedido de cada vez. Cada chamada externa abre uma sessão stdio temporária. Para ferramentas que guardam sessões de pesquisa, processos interativos ou outro estado entre chamadas usa `--mcp`.
- Pedidos POST JSON até 1 MiB. Suporta as versões MCP de 26 de março, 18 de junho e 25 de novembro de 2025. Não disponibiliza eventos SSE, GET, CORS ou sessões persistentes. Aceita apenas a origem local exata ou a ausência do cabeçalho Origin.
- O endereço de loopback só serve o próprio computador. Serviços na nuvem, incluindo clientes que exigem HTTPS ou OAuth, não chegam diretamente a este endereço. Um serviço remoto precisaria de uma implementação própria de autenticação, autorização individual, HTTPS e auditoria compatível com cada fornecedor. Não publiques esta porta, nem a exponhas por reencaminhamento ou túnel público.
- O processo HTTP tem ciclo de vida próprio. O botão de paragem do painel não gere sessões externas. A interrupção de uma ligação não desfaz ações já realizadas.

O teste `python tests/local_http.py caminho/OmniCommanderAI.exe` usa dois módulos simulados e precisa da porta livre. No Windows, utiliza-o apenas quando o HTTP.sys já permitir o registo local.
