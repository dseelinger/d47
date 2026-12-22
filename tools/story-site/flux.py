"""FLUX 3 klein on this PC: the folder it is installed in, and exactly what is installed there.

The folder is `D47_FLUX3`, else `C:\\dev\\d47\\flux3-klein`. `install_flux.py` fills it:

    python/                 the Python that `venv` is made from
    venv/                   the packages of `requirements-flux.txt`
    comfy/                  ComfyUI, whose `comfy` package runs the model
    models/                 the files of `MODELS`
    LICENSE.md              the model's license
    installed.json          `pins()`, written last, so that a folder without it is not installed
"""

import hashlib
import json
import os

DEFAULT = r"C:\dev\d47\flux3-klein"
FOLDER = "D47_FLUX3"
COMMAND = "python tools/story-site/install_flux.py"

PYTHON = "3.13.18"
COMFY = ("https://github.com/comfyanonymous/ComfyUI", "81ede5430d11d1b4020e8bf0d84fbf990896696e")
REPOSITORY = "black-forest-labs/flux-3-image-klein"
REVISION = "3b767ff9b5261d71645e2ec49d87d298d955238d"
VARIANT = "fp8r"
VAE_REPOSITORY = "Comfy-Org/Flux-2-Klein-4B"
VAE_REVISION = "5b3abca5c0dc1ecd4eaf3340868d09063fc1c965"

MODEL = "flux3-klein-fp8r.safetensors"
ENCODER = "qwen3vl-4b.safetensors"
VAE = "flux2-vae.safetensors"

# The files in `models/`, with the SHA-256 of each as it is installed.
MODELS = {
    MODEL: "16d1ec3612ba94fba67046858da61ec1acb9ee6d8f7b52c10a25422e87d2376c",
    ENCODER: "b180a3007ce33da03022c6160a0f6a7330bff46f5f0b9496afe31b4a7124aa33",
    VAE: "868fe7b343cc8f3a19dbcfcafbc3d5f888802be3f89bd81b65b3621a066ce8f3",
}

# Free MB on the GPU that making pictures needs. With the longest prompt, PyTorch reserved 9,382 MB to encode it and 9,108 MB
# to draw a cover with two reference pictures and 9,652 MB with three, and the worker leaves 1,000 MB of the free memory to CUDA and other programs.
FREE_MB = 10800

REQUIREMENTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "requirements-flux.txt")


def folder(environment):
    return os.path.abspath(environment.get(FOLDER) or DEFAULT)


def python(where):
    return os.path.join(where, "venv", "Scripts", "python.exe")


def model(where, name):
    return os.path.join(where, "models", name)


def revision():
    """What a picture's record calls the model."""
    return f"{REPOSITORY}@{REVISION} {VARIANT}"


def pins():
    """Everything the folder holds, by its exact version."""
    with open(REQUIREMENTS, "rb") as f:
        packages = hashlib.sha256(f.read().replace(b"\r\n", b"\n")).hexdigest()
    return {"python": PYTHON, "comfy": COMFY[1], "packages": packages, "model": revision(),
            "vae": f"{VAE_REPOSITORY}@{VAE_REVISION}", "files": MODELS}


def problem(where):
    """Why no picture can be made with the folder `where`, for the author, or None."""
    try:
        with open(os.path.join(where, "installed.json"), encoding="utf-8") as f:
            installed = json.load(f)
    except (OSError, ValueError):
        return f"FLUX 3 klein is not installed in {where}. Install it with: {COMMAND}"
    if installed != pins():
        return f"The FLUX 3 klein in {where} is not the version this site uses. Install it again with: {COMMAND}"
    return None
