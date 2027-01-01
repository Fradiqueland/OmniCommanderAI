"""Compare Freefall's local model on the same synthetic post-VAD audio as Whisper."""
import hashlib
import os
from pathlib import Path
import statistics
import sys
import time
import wave


def compare(work):
    from freefall import __version__
    from freefall.audio import local_speech as speech

    assert __version__ == "0.6.0"
    spec = "parakeet:v3"
    model = speech.MODELS[spec]
    assert model.repo == "istupakov/parakeet-tdt-0.6b-v3-onnx"
    assert model.revision == "676e7dfc730a954fba4463b3c03611ab513fa273"
    os.environ["FREEFALL_MODELS_DIR"] = str(work / "models")
    try:
        folder = speech.install(spec, copies=())
    except speech.LocalSpeechError as exc:
        raise RuntimeError("Model download or verification failed: " + str(exc)) from None
    assert folder.parent == work / "models" and speech.problem(spec) is None
    for name, (_, size, sha) in model.files.items():
        file = folder / name
        with file.open("rb") as data:
            assert file.stat().st_size == size and hashlib.file_digest(data, "sha256").hexdigest() == sha
    print("PASS Parakeet v3, four files verified against Freefall 0.6.0", flush=True)

    os.environ["HF_HUB_OFFLINE"] = "1"
    start = time.monotonic()
    recognizer = speech.Model(spec)
    load_ms = round((time.monotonic() - start) * 1000)
    timings = []
    groups = [(work, 14), (work / "extra", 18)]
    groups.extend((work / f"stress-{scale}", 32) for scale in (85, 100, 115))
    for directory, count in groups:
        files = sorted(directory.glob("*.pcm.wav"))
        assert len(files) == count
        for file in files:
            with wave.open(str(file), "rb") as stream:
                assert stream.getnchannels() == 1 and stream.getsampwidth() == 2 and stream.getframerate() == 16000
                data = stream.readframes(stream.getnframes())
            start = time.monotonic()
            text = recognizer.transcribe(data, 16000, "pt")
            timings.append(round((time.monotonic() - start) * 1000))
            # The packaged C# classifier scores these. Never send them to a provider.
            file.with_suffix(".txt").write_text(text, encoding="utf-8")
    print("PASS Parakeet v3, 32 synthetic inputs, load ms", load_ms,
          "median inference ms", statistics.median(timings[:32]))
    print("PASS Parakeet v3, 96 additional stress inputs, median inference ms", statistics.median(timings[32:]))


if __name__ == "__main__":
    root = Path(sys.argv[1]).resolve()
    if (sys.platform != "win32" or sys.version_info[:2] != (3, 13)
            or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted"
            or root.parent != Path(os.environ["RUNNER_TEMP"]).resolve() or not root.name.startswith("omni-pt-")):
        raise RuntimeError("Use the optional hosted Windows comparison")
    sys.path.insert(0, str(root / "stt"))
    compare(root)
