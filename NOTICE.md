# Componentes e atribuições

O OmniCommander AI integra o trabalho anterior do Freefall Voz através do código de ditado, deteção de janelas, ligação ao Codex e proteção de cliques. Usa interfaces dos seguintes projetos externos.

- [Freefall](https://github.com/walidboulanouar/freefall), [licença MIT](https://github.com/walidboulanouar/freefall/blob/v0.4.0/LICENSE). Copyright (c) 2026 Freefall contributors. O executável Windows e o pacote Python vêm da instalação externa ou da imagem privada do MSI oficial.
- [DesktopCommanderMCP](https://github.com/wonderwhy-er/DesktopCommanderMCP), [licença MIT](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE). Copyright (c) 2024-2025 Eduard Ruzga and Desktop Commander Contributors. O servidor Node é opcional. O serviço alojado Remote Desktop Commander é operado separadamente.
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Whisper](https://github.com/openai/whisper) e [Silero VAD](https://github.com/snakers4/silero-vad) são dependências opcionais de voz. Consulta os avisos e as licenças de cada distribuição antes de redistribuir bibliotecas ou modelos.
- Windows, Codex, ChatGPT, Brave e os restantes nomes de produtos pertencem aos respetivos titulares. Este projeto é uma integração independente.

O pacote principal não inclui os binários, modelos ou dependências npm desses projetos. Os avisos dos componentes externos não atribuem uma licença ao código original do OmniCommander AI.

## MIT License dos componentes identificados acima

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
