import contextlib
import hashlib
import io
import json
import os
import struct
import tempfile
import unittest
from unittest import mock

import flux
import install_flux


def tensors(**shapes):
    """A safetensors file of one-byte tensors, whose bytes are the first letter of each name."""
    head, data = {}, b""
    for name, shape in shapes.items():
        size = 1
        for side in shape:
            size *= side
        head[name] = {"dtype": "U8", "shape": shape, "data_offsets": [len(data), len(data) + size]}
        data += name[0].encode() * size
    text = json.dumps(head).encode()
    return struct.pack("<Q", len(text)) + text + data


class TheInstall(unittest.TestCase):
    """Runs no program: the packages and ComfyUI are not installed, and `downloaded` is what a download gives."""

    def setUp(self):
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)
        self.where = os.path.join(holder.name, "flux")
        self.given = os.path.join(holder.name, "given")
        os.mkdir(self.given)
        self.downloaded = {"model": tensors(a=[2, 3]), "one": tensors(b=[2]), "two": tensors(c=[3]), "vae": b"vae",
                           install_flux.LICENSE: b"license"}
        self.asked = []
        sha = {name: hashlib.sha256(data).hexdigest() for name, data in self.downloaded.items()}
        model, encoder = io.BytesIO(), io.BytesIO()
        source = {name: ("repository", "revision", name, len(data), sha[name]) for name, data in self.downloaded.items()}
        for name, data in self.downloaded.items():
            self.write(os.path.join(holder.name, "sources", name), data)
        sources = os.path.join(holder.name, "sources")
        install_flux.write_model([os.path.join(sources, "model")], os.path.join(sources, "made"))
        install_flux.write_encoder([os.path.join(sources, "one"), os.path.join(sources, "two")], os.path.join(sources, "joined"))
        made = {flux.MODEL: install_flux.sha256(os.path.join(sources, "made")),
                flux.ENCODER: install_flux.sha256(os.path.join(sources, "joined")), flux.VAE: sha["vae"]}
        for patch in (mock.patch.object(install_flux, "WEIGHTS", source["model"]),
                      mock.patch.object(install_flux, "ENCODER", [source["one"], source["two"]]),
                      mock.patch.object(install_flux, "VAE", source["vae"]),
                      mock.patch.object(flux, "MODELS", made),
                      mock.patch.object(install_flux, "install_packages"),
                      mock.patch.object(install_flux, "install_comfy"),
                      mock.patch.object(install_flux, "download", self.download),
                      contextlib.redirect_stdout(io.StringIO())):
            patch.__enter__()
            self.addCleanup(patch.__exit__, None, None, None)

    @staticmethod
    def write(path, data):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(data)
        return path

    def download(self, where, repository, revision, name, into):
        self.asked.append(name)
        self.write(os.path.join(into, name), self.downloaded[name])

    def test_downloads_each_file_and_is_then_found_by_the_site(self):
        self.assertIn(flux.COMMAND, flux.problem(self.where))
        install_flux.install(self.where, [])
        self.assertIsNone(flux.problem(self.where))
        self.assertEqual(self.asked, [install_flux.LICENSE, "model", "one", "two", "vae"])
        self.assertEqual(sorted(os.listdir(self.where)), ["LICENSE.md", "installed.json", "models"])

    def test_uses_the_files_it_is_given_and_leaves_them(self):
        given = [self.write(os.path.join(self.given, f"{i}.bin"), self.downloaded[name])
                 for i, name in enumerate(("vae", "two", "one", "model"))]
        self.write(os.path.join(self.given, "other.bin"), b"not")
        install_flux.install(self.where, [*given, os.path.join(self.given, "other.bin")])
        self.assertEqual(self.asked, [install_flux.LICENSE])
        self.assertTrue(all(map(os.path.isfile, given)))

    def test_again_keeps_the_files_that_are_whole(self):
        install_flux.install(self.where, [])
        self.write(flux.model(self.where, flux.VAE), b"cut")
        self.asked.clear()
        install_flux.install(self.where, [])
        self.assertEqual(self.asked, [install_flux.LICENSE, "vae"])

    def test_a_file_that_is_not_the_pinned_one_is_refused(self):
        self.downloaded["vae"] = b"another"
        with self.assertRaises(install_flux.Failed):
            install_flux.install(self.where, [])
        self.assertIn(flux.COMMAND, flux.problem(self.where))


class TheModelsFile(unittest.TestCase):
    def test_says_how_its_layers_are_stored_and_has_a_scale_for_each_row(self):
        with tempfile.TemporaryDirectory() as folder:
            source, out = os.path.join(folder, "source"), os.path.join(folder, "out")
            with open(source, "wb") as f:
                f.write(tensors(**{"x.weight": [2, 3], "x.weight_scale": [2], "y.bias": [2]}))
            install_flux.write_model([source], out)
            head, base = install_flux.header(out)
            layers = json.loads(head.pop("__metadata__")["_quantization_metadata"])["layers"]
            self.assertEqual(layers, {"x": {"format": "float8_e4m3fn", "full_precision_matrix_mult": True}})
            self.assertEqual({name: tensor["shape"] for name, tensor in head.items()},
                             {"x.weight": [2, 3], "x.weight_scale": [2, 1], "y.bias": [2]})
            with open(out, "rb") as f:
                self.assertEqual(f.read()[base:], b"xxxxxxxxyy")


class ThePins(unittest.TestCase):
    def test_every_package_has_one_version_and_its_hashes(self):
        with open(flux.REQUIREMENTS, encoding="utf-8") as f:
            entries = [entry for entry in f.read().replace("\\\n", "").splitlines() if entry and not entry.lstrip().startswith("#")]
        self.assertGreater(len(entries), 20)
        for entry in entries:
            self.assertRegex(entry, r"^[a-z0-9-]+==\S+ .*--hash=sha256:")
