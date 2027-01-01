"""Generate Portuguese test inputs in a disposable environment. No microphone."""
import sys
from pathlib import Path

import numpy as np
import onnxruntime
from piper_tts.config import SynthesisConfig
from piper_tts.voice import PiperVoice


def phrases():
    for stem, stop in (
        ("Clica no", "Terminar conversa."),
        ("Por favor, clica no botão", "Termina a conversa."),
        ("Por favor, clique na palavra", "Por favor, terminar conversa."),
    ):
        for color in ("azul", "vermelho", "verde"):
            yield color, f"{stem} {color}."
        yield "stop", stop
    yield "none", "Não cliques no botão vermelho."
    yield "none", "Escreve terminar conversa no documento."


def extra_phrases():
    for stem, stop in (
        ("Carrega no botão", "Termine a conversa."),
        ("Prima o botão", "Terminar a conversa."),
        ("Por favor, carrega na palavra", "Por favor, terminar a conversa."),
    ):
        for color in ("azul", "vermelho", "verde"):
            yield color, f"{stem} {color}."
        yield "stop", stop
    for sentence in ("Não carregues no botão azul.", "Ainda não terminei a conversa.",
                     "O botão vermelho aparece nesta página.", "Escreve a palavra verde no texto.",
                     "Vou parar depois de abrir o ficheiro.", "Por favor, não cliques na palavra azul."):
        yield "none", sentence


def stress_phrases():
    for stem, stop in (
        ("Clica no botão", "Para de ouvir."),
        ("Clique na palavra", "Fim da conversa."),
        ("Por favor, carrega no botão", "Desliga o microfone."),
        ("Pressiona o botão", "Termina a conversa, por favor."),
        ("Por favor, prima o botão", "Parar o ditado."),
        ("Faz um clique no botão", "Encerra a conversa."),
    ):
        for color in ("azul", "vermelho", "verde"):
            yield color, f"{stem} {color}."
        yield "stop", stop
    for sentence in (
        "Não cliques no botão azul.", "Não carregues na palavra verde.",
        "Por favor, não cliques no botão vermelho.", "Não desligues o microfone.",
        "Não é para terminar a conversa.", "Ainda não quero parar o ditado.",
        "Escreve fim da conversa no documento.", "Ouve a frase clica no botão azul.",
    ):
        yield "none", sentence


def generate(folder, destination, labels, seed, config=None):
    onnxruntime.set_seed(seed)
    voice = PiperVoice.load(folder / "pt.onnx", download_dir=folder)
    for index, (expected, text) in enumerate(labels):
        chunks = list(voice.synthesize(text, config))
        assert chunks and all(c.sample_channels == 1 and c.sample_rate == 22050 for c in chunks)
        samples = np.concatenate([c.audio_float_array.ravel() for c in chunks])
        # Linear interpolation onto the 16 kHz PCM input of Audio.Append.
        timeline = np.arange(0, len(samples), 22050 / 16000)
        linear = np.interp(timeline, np.arange(len(samples)), samples)
        pcm = np.rint(np.clip(linear, -1, 1) * 32767).astype("<i2")
        assert 4000 <= len(pcm) <= 160000 and np.isfinite(linear).all()
        (destination / f"{index:02d}-{expected}.pcm").write_bytes(pcm.tobytes())


if __name__ == "__main__":
    base = Path(sys.argv[1])
    generate(base, base, phrases(), 27)
    if sys.argv[2:] == ["--compare"]:
        (base / "extra").mkdir()
        generate(base, base / "extra", extra_phrases(), 103)
        for scale in (85, 100, 115):
            folder = base / f"stress-{scale}"
            folder.mkdir()
            generate(base, folder, stress_phrases(), 301, SynthesisConfig(length_scale=scale / 100))
