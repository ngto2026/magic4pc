import gzip
import io
import json
from pathlib import Path
import sys
import tarfile


APP = "usr/palm/applications/me.wouterdek.magic4pc/"
VERSION = "1.0.2"


def replace_once(data, old, new):
    if data.count(old) != 1:
        raise ValueError(f"Expected exactly one match for {old!r}")
    return data.replace(old, new, 1)


def update_control(name, data):
    if name != "control":
        return data
    return replace_once(data, b"Version: 1.0.0\n", f"Version: {VERSION}\n".encode())


def update_application(name, data):
    if name == APP + "appinfo.json":
        metadata = json.loads(data)
        if metadata["version"] != "1.0.0":
            raise ValueError("Expected the original Magic4PC 1.0.0 TV release")
        metadata["version"] = VERSION
        return (json.dumps(metadata, ensure_ascii=False, indent=2) + "\n").encode()
    if name == APP + "index.html":
        return replace_once(data, b'<script src="main.js">', b'<script src="confirm.js"></script><script src="main.js">')
    if name == APP + "main.js":
        changes = (
            (b'this.onButton(e.keyCode,!0)', b'window.magic4pcConfirm.forwardKey(e,!0)&&this.onButton(e.keyCode,!0)'),
            (b'this.onButton(e.keyCode,!1)', b'window.magic4pcConfirm.forwardKey(e,!1)&&this.onButton(e.keyCode,!1)'),
            (b'componentWillMount(){document.addEventListener("keydown",this.onButtonDown,!1)',
             b'componentWillMount(){window.magic4pcConfirm.attach(this.onButton,()=>this.state.popupOpen),document.addEventListener("keydown",this.onButtonDown,!1)'),
            (b'{style:this.overlayStyle,children:', b'{id:"magic4pc-remote-surface",style:this.overlayStyle,children:'),
        )
        for before, after in changes:
            data = replace_once(data, before, after)
    return data


def update_tar(data, update, extra=None):
    output = io.BytesIO()
    with (
        tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as source,
        gzip.GzipFile(fileobj=output, mode="wb", mtime=0) as zipped,
        tarfile.open(fileobj=zipped, mode="w", format=tarfile.GNU_FORMAT) as target,
    ):
        for item in source:
            if not item.isfile():
                target.addfile(item)
                continue
            original = source.extractfile(item).read()
            updated = update(item.name, original)
            item.size = len(updated)
            target.addfile(item, io.BytesIO(updated))
        if extra is not None:
            name, contents = extra
            entry = tarfile.TarInfo(name)
            entry.mode = 0o644
            entry.size = len(contents)
            target.addfile(entry, io.BytesIO(contents))
    return output.getvalue()


def repack(original, destination):
    data = original.read_bytes()
    magic = b"!<arch>\n"
    if not data.startswith(magic):
        raise ValueError("Expected a webOS IPK archive")
    companion = Path(__file__).with_name("confirm.js").read_bytes()
    result = bytearray(magic)
    offset = len(magic)
    modified = set()
    while offset < len(data):
        header = data[offset:offset + 60]
        if header[58:] != b"`\n":
            raise ValueError("Invalid archive header")
        name = header[:16].decode("ascii").strip().rstrip("/")
        size = int(header[48:58])
        contents = data[offset + 60:offset + 60 + size]
        offset += 60 + size + size % 2
        if name == "control.tar.gz":
            contents = update_tar(contents, update_control)
            modified.add(name)
        elif name == "data.tar.gz":
            contents = update_tar(contents, update_application, (APP + "confirm.js", companion))
            modified.add(name)
        result.extend(header[:48] + f"{len(contents):<10}".encode() + header[58:])
        result.extend(contents)
        if len(contents) % 2:
            result.extend(b"\n")
    if modified != {"control.tar.gz", "data.tar.gz"}:
        raise ValueError("Expected both package archives")
    destination.write_bytes(result)


if __name__ == "__main__":
    repack(Path(sys.argv[1]), Path(sys.argv[2]))
