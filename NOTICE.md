# Componentes e atribuições

O OmniCommander AI integra o trabalho anterior do Freefall Voz através do código de ditado, deteção de janelas, ligação ao Codex e proteção de cliques. Usa interfaces dos seguintes projetos externos.

- [Freefall](https://github.com/walidboulanouar/freefall), [licença MIT](https://github.com/walidboulanouar/freefall/blob/v0.6.0/LICENSE). Copyright (c) 2026 Freefall contributors. O executável Windows e o pacote Python vêm da instalação externa ou da imagem privada do MSI oficial.
- [DesktopCommanderMCP](https://github.com/wonderwhy-er/DesktopCommanderMCP), [licença MIT](https://github.com/wonderwhy-er/DesktopCommanderMCP/blob/v0.3.9/LICENSE). Copyright (c) 2024-2025 Eduard Ruzga and Desktop Commander Contributors. O servidor Node é opcional. O serviço alojado Remote Desktop Commander é operado separadamente.
- [whisper.cpp](https://github.com/ggml-org/whisper.cpp), [Whisper](https://github.com/openai/whisper) e [Silero VAD](https://github.com/snakers4/silero-vad) são dependências opcionais de voz. Consulta os avisos e as licenças de cada distribuição antes de redistribuir bibliotecas ou modelos.
- Windows, Codex, ChatGPT, Brave e os restantes nomes de produtos pertencem aos respetivos titulares. Este projeto é uma integração independente.

O pacote principal não inclui os binários, modelos ou dependências npm desses projetos. Os avisos dos componentes externos não atribuem uma licença ao código original do OmniCommander AI.

Antes de redistribuir dependências, consultar as condições de cada pacote. Na resolução de teste para Windows x64, o [pacote nativo do sharp](https://registry.npmjs.org/@img%2Fsharp-win32-x64/0.35.6) declara Apache-2.0 e LGPL-3.0-or-later. O [registo de buffers 0.1.1](https://registry.npmjs.org/buffers/0.1.1) não identifica uma licença. A licença MIT dos dois motores não resolve essa questão.

## Componentes usados apenas nos ensaios de voz

Os testes em ambiente descartável usam o [Piper 1.9.2](https://pypi.org/project/piper-tts/1.9.2/) sob GPL-3.0-or-later. A [ficha da voz portuguesa Tugão](https://huggingface.co/rhasspy/piper-voices/blob/6992629d6fdfcf57cbf19cae34e747a532a390f6/pt/pt_PT/tug%C3%A3o/medium/MODEL_CARD) indica CC0 para os dados de treino. A comparação opcional usa o [Parakeet TDT 0.6B v3 da NVIDIA](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3), sob [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), na [conversão ONNX quantizada de istupakov](https://huggingface.co/istupakov/parakeet-tdt-0.6b-v3-onnx/tree/676e7dfc730a954fba4463b3c03611ab513fa273) indicada pelo Freefall. Os modelos de ensaio, gravações sintéticas e bibliotecas de teste ficam fora do ZIP.

Na comparação em Linux usámos ainda a voz portuguesa do [eSpeak NG](https://github.com/espeak-ng/espeak-ng) incluído no Piper e as variantes ONNX [Whisper Small](https://huggingface.co/onnx-community/whisper-small/tree/36050c46d777d46dc4b5f43f6d90574fc38f8732) e [Whisper Large v3 Turbo](https://huggingface.co/onnx-community/whisper-large-v3-turbo/tree/360ebcde2559d60bb474678be3c1de9ef347d01a). Antes de redistribuir as conversões, confirma os respetivos termos com os autores.

## MIT License do Freefall e do Desktop Commander MCP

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
