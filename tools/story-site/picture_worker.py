"""Makes pictures with FLUX 3 klein. `studio.py` starts it under the Python that `install_flux.py` installed.

The text encoder and the model do not fit on the GPU together, so it is run twice: `--stage encode` turns the prompt into
`prompt.pt` beside the plan, and `--stage draw` makes the pictures from that. The plan is a JSON file, `{"home", "prompt",
"size", "seeds", "portraits": [{"cast", "sha256", "file"}], "bases": [{"id", "file"}]}`: the folder for the candidates, the width
and height, one seed for each picture, and the portraits and then the base images to send to the model, whose PNGs are beside
the plan.

A picture that exists is not made again, so a run that a guarded program stopped carries on. It prints one of book-nar's
JSON lines, `"candidate"`, for each picture made. Exit codes: 0 done, 1 failed, 3 a guarded program is running.
"""

import argparse
import io
import json
import os
import sys

import candidates
import flux
import nar

ENCODE = "encode"
DRAW = "draw"
ENCODED = "prompt.pt"
STEPS = 16
GUARDED = 3


class Stopped(Exception):
    """A guarded program started while a picture was being made."""


def parser():
    p = argparse.ArgumentParser(prog="picture_worker")
    p.add_argument("--stage", required=True, choices=(ENCODE, DRAW))
    p.add_argument("--plan", required=True)
    p.add_argument("--flux", required=True, help="the folder FLUX 3 klein is installed in")
    p.add_argument("--guarded", required=True, type=json.loads, help="a JSON list of the programs to wait for")
    p.add_argument("--pause-file", help="given by book-nar's Process and not read; a canceled run is stopped instead")
    return p


def make(booknar, args, load=None):
    """Runs one stage of the plan and returns the exit code."""
    with open(args.plan, encoding="utf-8") as f:
        plan = json.load(f)
    folder = os.path.dirname(args.plan)
    encoded = os.path.join(folder, ENCODED)
    seeds = [seed for seed in plan["seeds"] if candidates.candidate(plan["home"], seed) is None]
    if not seeds or (args.stage == ENCODE and os.path.exists(encoded)):
        return 0

    def check(*_):
        if booknar.guard.running(args.guarded):
            raise Stopped

    try:
        check()
        engine = (load or Engine)(booknar, args.flux)
        if args.stage == ENCODE:
            engine.encode(plan["prompt"], encoded, check)
            return 0
        references = [os.path.join(folder, shown["file"]) for shown in plan["portraits"] + plan["bases"]]
        engine.prepare(references, encoded, plan["size"])
        for seed in seeds:
            check()
            png = engine.draw(seed, check)
            candidates.add(booknar.atomic, plan["home"], seed, png, prompt=plan["prompt"], size=plan["size"], steps=STEPS,
                           portraits=[{"cast": portrait["cast"], "sha256": portrait["sha256"]} for portrait in plan["portraits"]],
                           bases=[base["id"] for base in plan["bases"]], model=flux.revision())
            booknar.worker.emit("candidate", text=f"picture {seed}", n=seed)
    except Stopped:
        return GUARDED
    return 0


class Engine:
    """ComfyUI used as a library, with every weight on the GPU. PyTorch is capped at the memory free now, so a picture that
    does not fit fails instead of using the PC's own memory."""

    def __init__(self, booknar, where):
        # ComfyUI reads its settings from the command line when it is imported.
        sys.argv = ["comfy", "--gpu-only", "--disable-dynamic-vram", "--disable-async-offload", "--disable-pinned-memory"]
        sys.path.insert(0, os.path.join(where, "comfy"))
        import comfy.options
        comfy.options.enable_args_parsing()
        import torch
        # PyTorch's own figure for the free memory leaves out some of what other programs use on Windows.
        total, used = booknar.gpu.memory()
        _, fraction = booknar.gpu.memory_cap(total - used, total)
        torch.cuda.set_per_process_memory_fraction(fraction, 0)
        import comfy.sd
        import comfy_kitchen
        comfy_kitchen.dequantize_per_tensor_fp8 = _by_row(comfy_kitchen.dequantize_per_tensor_fp8)
        self.where = where

    def encode(self, prompt, path, check):
        """Writes what the model reads of the prompt to `path`."""
        import comfy.sd
        import torch
        with torch.inference_mode():
            clip = comfy.sd.load_clip([flux.model(self.where, flux.ENCODER)], clip_type=comfy.sd.CLIPType.FLUX3)
            _need_on_gpu(clip.patcher)
            check()
            encoded = clip.encode_from_tokens_scheduled(clip.tokenize(prompt))
            torch.save([[words.cpu(), {name: value.cpu() if torch.is_tensor(value) else value for name, value in more.items()}]
                        for words, more in encoded], path + ".part")
        os.replace(path + ".part", path)

    def prepare(self, references, encoded, size):
        """Loads the model for pictures of `size`, with the files `references` as its reference pictures, in order."""
        import comfy.model_management
        import comfy.samplers
        import comfy.sd
        import comfy.utils
        import node_helpers
        import torch
        with torch.inference_mode():
            self.vae = comfy.sd.VAE(sd=comfy.utils.load_torch_file(flux.model(self.where, flux.VAE)))
            latents = [self.vae.encode(_pixels(path)) for path in references]
            self.model = comfy.sd.load_diffusion_model(flux.model(self.where, flux.MODEL))
            comfy.model_management.load_models_gpu([self.model], force_full_load=True)
            _need_on_gpu(self.model)
            # The file is written by this worker, so it is read with the types ComfyUI puts in it.
            words = torch.load(encoded, weights_only=False)
            none = [[torch.zeros_like(item[0]), item[1].copy()] for item in words]
            if latents:
                words, none = (node_helpers.conditioning_set_values(item, {"reference_latents": latents}, append=True)
                               for item in (words, none))
            self.words, self.none = words, none
            self.latent = torch.zeros(1, 128, size[1] // 16, size[0] // 16)
            self.sigmas = comfy.samplers.calculate_sigmas(self.model.get_model_object("model_sampling"), "simple", STEPS)

    def draw(self, seed, check):
        """The PNG of one picture. `check` is called after each step."""
        import comfy.sample
        import comfy.samplers
        import numpy
        import torch
        from PIL import Image
        with torch.inference_mode():
            made = comfy.sample.sample_custom(
                self.model, comfy.sample.prepare_noise(self.latent, seed), 1.0, comfy.samplers.sampler_object("euler"), self.sigmas,
                self.words, self.none, self.latent, disable_pbar=True, seed=seed, callback=check)
            pixels = self.vae.decode(made)
            pixels = pixels.reshape(-1, *pixels.shape[-3:])[0].clamp(0, 1).float().cpu().numpy()
        _need_on_gpu(self.model)
        out = io.BytesIO()
        Image.fromarray((pixels * 255).round().astype(numpy.uint8)).save(out, "PNG")
        return out.getvalue()


def _by_row(one_scale):
    """ComfyUI's routine `one_scale` takes one scale for a layer. FLUX 3 klein has one for each row."""
    def dequantize(x, scale, output_type):
        import torch
        if scale.numel() == 1:
            return one_scale(x, scale, output_type)
        return (x.to(torch.float32) * scale).to(output_type)
    return dequantize


def _need_on_gpu(patcher):
    weights = [*patcher.model.named_parameters(), *patcher.model.named_buffers()]
    off = [name for name, weight in weights if weight.device.type != "cuda" and weight.numel() > 1024]
    if off:
        raise RuntimeError(f"The model does not fit on the GPU: {len(off)} of its weights were left off it.")


def _pixels(path):
    import numpy
    import torch
    from PIL import Image
    with Image.open(path) as image:
        return torch.from_numpy(numpy.asarray(image.convert("RGB")).astype(numpy.float32) / 255)[None]


def main():
    args = parser().parse_args()
    try:
        return make(nar.load(os.environ), args)
    except (nar.Missing, OSError, RuntimeError, ValueError) as e:  # PyTorch's out-of-memory error is a RuntimeError
        print(e, file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
