"""A stand-in for `gh api` and the release it talks to. It sends nothing anywhere."""

import json
import re
import subprocess

SLUG = "dseelinger/d47"
TAG = "stories-2"

_RELEASE = f"repos/{SLUG}/releases"
_UPLOAD = re.compile(rf"https://uploads\.github\.com/repos/{SLUG}/releases/(\d+)/assets\?name=(.+)")
_ASSET = re.compile(rf"repos/{SLUG}/releases/assets/(\d+)")


class Request:
    def __init__(self, arguments):
        self.method = "GET"
        self.fields = {}
        self.headers = []
        self.input = None
        rest = list(arguments)
        while rest:
            flag = rest.pop(0)
            if flag not in ("--method", "-f", "-H", "--input"):
                self.endpoint = flag
            elif flag == "--method":
                self.method = rest.pop(0)
            elif flag == "-f":
                name, _, value = rest.pop(0).partition("=")
                self.fields[name] = value
            elif flag == "-H":
                self.headers.append(rest.pop(0))
            elif flag == "--input":
                self.input = rest.pop(0)


class FakeGh:
    """The release `stories-2` as GitHub keeps it: its assets and their bytes. `requests` is every call made, and `writes` the
    ones that change something."""

    def __init__(self):
        self.release = None
        self.assets = {}
        self.requests = []
        self.next_id = 100
        self.refuse_upload = {}
        self.refuse_download = False
        self.refuse_release = False
        self.after_upload = None
        self.refuse_delete = set()
        self.refuse_rename = False

    @property
    def writes(self):
        return [request for request in self.requests if request.method != "GET"]

    def files(self):
        """Each asset's bytes, by name."""
        return {name: data for name, data in self.assets.values()}

    def put(self, name, data):
        """Puts an asset on the release as another session would have."""
        self.next_id += 1
        self.assets[self.next_id] = (name, data)
        return self.next_id

    def make_release(self):
        self.release = {"id": 7, "tag_name": TAG}

    def api(self, *arguments):
        request = Request(arguments)
        self.requests.append(request)
        status, body = self._answer(request)
        if status == 0:
            return subprocess.CompletedProcess(arguments, 0, body, b"")
        return subprocess.CompletedProcess(arguments, 1, b"", f"gh: {body} (HTTP {status})".encode("ascii"))

    def _release_json(self):
        assets = [{"id": id_, "name": name, "size": len(data)} for id_, (name, data) in self.assets.items()]
        return json.dumps(dict(self.release, assets=assets)).encode("utf-8")

    def _answer(self, request):
        endpoint = request.endpoint
        if endpoint == f"{_RELEASE}/tags/{TAG}":
            if self.release is None:
                return 404, "Not Found"
            return 0, self._release_json()
        if endpoint == _RELEASE and request.method == "POST":
            if self.refuse_release:
                return 422, "Validation Failed"
            assert request.fields["tag_name"] == TAG
            self.make_release()
            self.release.update(request.fields)
            return 0, self._release_json()
        asset = _ASSET.fullmatch(endpoint)
        if asset and request.method == "GET":
            if self.refuse_download or int(asset[1]) not in self.assets:
                return 500, "Server Error"
            return 0, self.assets[int(asset[1])][1]
        if asset and request.method == "PATCH":
            name = request.fields["name"]
            if self.refuse_rename:
                return 500, "Server Error"
            if any(existing == name for existing, _ in self.assets.values()):
                return 422, "already_exists"
            self.assets[int(asset[1])] = (name, self.assets[int(asset[1])][1])
            return 0, b"{}"
        if asset and request.method == "DELETE":
            if self.assets.get(int(asset[1]), ("",))[0] in self.refuse_delete:
                return 500, "Server Error"
            self.assets.pop(int(asset[1]), None)
            return 0, b""
        upload = _UPLOAD.fullmatch(endpoint)
        if upload and request.method == "POST":
            name = upload[2]
            if name in self.refuse_upload:
                return 500, self.refuse_upload[name]
            if any(existing == name for existing, _ in self.assets.values()):
                return 422, "already_exists"
            with open(request.input, "rb") as f:
                self.put(name, f.read())
            if self.after_upload:
                self.after_upload(name)
            return 0, b"{}"
        return 404, "Not Found"
