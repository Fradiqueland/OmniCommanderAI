"""Generate Portuguese test inputs in a disposable environment. No microphone."""
import sys
from pathlib import Path

import numpy as np
import onnxruntime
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


def main(folder):
    onnxruntime.set_seed(27)
    voice = PiperVoice.load(folder / "pt.onnx", download_dir=folder)
    for index, (expected, text) in enumerate(phrases()):
        chunks = list(voice.synthesize(text))
        assert chunks and all(c.sample_channels == 1 and c.sample_rate == 22050 for c in chunks)
        samples = np.concatenate([c.audio_float_array.ravel() for c in chunks])
        # Linear interpolation onto the 16 kHz PCM input of Audio.Append.
        timeline = np.arange(0, len(samples), 22050 / 16000)
        linear = np.interp(timeline, np.arange(len(samples)), samples)
        pcm = np.rint(np.clip(linear, -1, 1) * 32767).astype("<i2")
        assert 4000 <= len(pcm) <= 160000 and np.isfinite(linear).all()
        (folder / f"{index:02d}-{expected}.pcm").write_bytes(pcm.tobytes())


if __name__ == "__main__":
    main(Path(sys.argv[1]))
