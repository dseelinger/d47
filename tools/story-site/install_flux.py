"""Installs FLUX 3 klein, which makes the story pictures, with its own Python and packages. `flux.py` says where and what.

    python tools/story-site/install_flux.py [--files FOLDER]

It needs `uv` and `git`. Every version is pinned and every file of the model is checked against its SHA-256. The files are
downloaded from Hugging Face with `HF_TOKEN`, whose account must have accepted the model's license; a file that is already
somewhere in `--files` is read from there. A run that was stopped carries on when it is started again.
"""

import argparse
import hashlib
import json
import os
import shutil
import struct
import subprocess
import sys

import flux

BLOCK = 1 << 24

# Each file that is downloaded: its repository, revision, name, size and SHA-256.
WEIGHTS = (flux.REPOSITORY, flux.REVISION, f"variants/{flux.VARIANT}/model.safetensors", 6270949144,
           "30054053f630725b488aead9a81b422793cee18027856a16bd17b902ad612018")
ENCODER = [
    (flux.REPOSITORY, flux.REVISION, "text_encoder/model-00001-of-00002.safetensors", 4967229296,
     "30a01a0556622645a3cce87b655bbbbbc1f170c196099f1b666c93202c3339a9"),
    (flux.REPOSITORY, flux.REVISION, "text_encoder/model-00002-of-00002.safetensors", 3908490048,
     "046296a2a387efb43b0c997d5833c789604d168834f6e0d3064bf7bb13d002a6"),
]
VAE = (flux.VAE_REPOSITORY, flux.VAE_REVISION, "split_files/vae/flux2-vae.safetensors", 336211292, flux.MODELS[flux.VAE])
LICENSE = "LICENSE.md"


class Failed(Exception):
    """The install cannot go on. The message is for the maintainer."""


def run(*command, **more):
    try:
        subprocess.run(command, check=True, **more)
    except FileNotFoundError:
        raise Failed(f"{command[0]} is not installed.") from None
    except subprocess.CalledProcessError as e:
        raise Failed(f"{os.path.basename(command[0])} ended with code {e.returncode}.") from None


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        while chunk := f.read(BLOCK):
            digest.update(chunk)
    return digest.hexdigest()


def install_packages(where):
    environment = dict(os.environ, UV_PYTHON_INSTALL_DIR=os.path.join(where, "python"))
    venv = os.path.join(where, "venv")
    run("uv", "venv", "--clear", "--no-project", "--managed-python", "--python", flux.PYTHON, venv, env=environment)
    run("uv", "pip", "sync", "--python", flux.python(where), "--torch-backend", "cu130", "--require-hashes",
        "--only-binary", ":all:", "--compile-bytecode", flux.REQUIREMENTS, env=environment)


def install_comfy(where):
    url, commit = flux.COMFY
    comfy = os.path.join(where, "comfy")
    run("git", "init", "--quiet", comfy)
    run("git", "-C", comfy, "fetch", "--quiet", "--depth", "1", url, commit)
    run("git", "-C", comfy, "checkout", "--quiet", "--force", commit)
    # The worker writes no bytecode, so without this it would compile ComfyUI each time it starts.
    run(flux.python(where), "-m", "compileall", "-q", os.path.join(comfy, "comfy"), os.path.join(comfy, "node_helpers.py"))


def fetched(where, files, wanted):
    """The path of the file `wanted`: one of `files` with its size and SHA-256, else it is downloaded."""
    repository, revision, name, size, sha = wanted
    for path in files:
        if os.path.getsize(path) == size and sha256(path) == sha:
            print(f"Using {path}", flush=True)
            return path
    downloads = os.path.join(where, "downloads")
    download(where, repository, revision, name, downloads)
    path = os.path.join(downloads, *name.split("/"))
    if sha256(path) != sha:
        os.remove(path)
        raise Failed(f"{name} was not downloaded whole. Run this again.")
    return path


def download(where, repository, revision, name, into):
    print(f"Downloading {name}", flush=True)
    run(os.path.join(where, "venv", "Scripts", "hf.exe"), "download", repository, name, "--revision", revision,
        "--local-dir", into)


def install_models(where, files):
    """Makes each file of `flux.MODELS` that is not there whole."""
    os.makedirs(os.path.join(where, "models"), exist_ok=True)
    makers = {flux.MODEL: ([WEIGHTS], write_model), flux.ENCODER: (ENCODER, write_encoder), flux.VAE: ([VAE], copy_whole)}
    for name, (sources, make) in makers.items():
        path = flux.model(where, name)
        if os.path.isfile(path) and sha256(path) == flux.MODELS[name]:
            continue
        paths = [fetched(where, files, source) for source in sources]
        print(f"Writing {name}", flush=True)
        make(paths, path + ".part")
        made = sha256(path + ".part")
        if made != flux.MODELS[name]:
            raise Failed(f"{name} was written with the SHA-256 {made}, not {flux.MODELS[name]}.")
        os.replace(path + ".part", path)


def write_model(paths, out):
    """The model as ComfyUI reads it: a note in the header of how each layer is stored, and one scale for each row."""
    suffix = ".weight_scale"
    head, _ = header(paths[0])
    layers = {name[:-len(suffix)]: {"format": "float8_e4m3fn", "full_precision_matrix_mult": True}
              for name in head if name.endswith(suffix)}
    rewrite(paths, out, {"_quantization_metadata": json.dumps({"layers": layers})},
            lambda name, shape: [shape[0], 1] if name.endswith(suffix) else shape)


def write_encoder(paths, out):
    """The text encoder's parts as one file."""
    rewrite(paths, out, {"format": "pt"})


def copy_whole(paths, out):
    shutil.copyfile(paths[0], out)


def header(path):
    """The header of a safetensors file and where its tensors begin."""
    with open(path, "rb") as f:
        length = struct.unpack("<Q", f.read(8))[0]
        return json.loads(f.read(length)), 8 + length


def rewrite(paths, out, metadata, reshape=lambda name, shape: shape):
    """Writes the tensors of safetensors files to one file with a new header. Their bytes are not changed."""
    head, pieces, end = {"__metadata__": metadata}, [], 0
    for path in paths:
        tensors, base = header(path)
        for name, tensor in tensors.items():
            if name == "__metadata__":
                continue
            start, stop = tensor["data_offsets"]
            head[name] = {"dtype": tensor["dtype"], "shape": reshape(name, tensor["shape"]),
                          "data_offsets": [end, end + stop - start]}
            pieces.append((path, base + start, stop - start))
            end += stop - start
    text = json.dumps(head).encode("utf-8")
    text += b" " * (-len(text) % 8)
    with open(out, "wb") as target:
        target.write(struct.pack("<Q", len(text)) + text)
        for path, start, size in pieces:
            with open(path, "rb") as source:
                source.seek(start)
                while size:
                    chunk = source.read(min(size, BLOCK))
                    if not chunk:
                        raise Failed(f"{path} ended early.")
                    target.write(chunk)
                    size -= len(chunk)


def install(where, files):
    os.makedirs(where, exist_ok=True)
    note = os.path.join(where, "installed.json")
    if os.path.exists(note):
        os.remove(note)
    install_packages(where)
    install_comfy(where)
    download(where, flux.REPOSITORY, flux.REVISION, LICENSE, where)
    install_models(where, files)
    shutil.rmtree(os.path.join(where, "downloads"), ignore_errors=True)
    with open(note + ".part", "w", encoding="utf-8") as f:
        json.dump(flux.pins(), f, indent=2)
    os.replace(note + ".part", note)


def main():
    parser = argparse.ArgumentParser(prog=flux.COMMAND, description="Installs FLUX 3 klein for the story website.")
    parser.add_argument("--files", metavar="FOLDER", help="a folder that may hold some of the model's files already")
    options = parser.parse_args()
    where = flux.folder(os.environ)
    files = [os.path.join(folder, name) for folder, _, names in os.walk(options.files or "") for name in names]
    try:
        install(where, files)
    except (Failed, OSError) as e:
        print(e, file=sys.stderr)
        return 1
    print(f"FLUX 3 klein is installed in {where}.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
