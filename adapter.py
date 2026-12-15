#!/usr/bin/env python3
"""Cytocoon's adapter runner: the commands of docs/adapter.md in the factory, for Unity + a headless .NET host.

    python3 adapter.py build [macos|windows|ios]   headless player build (macos when no target is given)
    python3 adapter.py test                         unit tests of the rules (.NET, no Unity needed)
    python3 adapter.py replay FILE                  one replay, headless; JSON result
    python3 adapter.py bots --seed S --runs N --policy P
    python3 adapter.py shot SCENE MOMENT            PNG rendered offscreen by the Unity editor in batchmode
    python3 adapter.py run [macos|windows]          start the built game for a human (builds it if needed)
    python3 adapter.py record --seed S --policy P --out FILE   record a bot run as a replay (for new replays)
    python3 adapter.py look-time [--runs N]         time the mitochondrion model build N times (1..50, default 5)
                                                    in the .NET host; JSON with passes, build, shaping, per-pass
                                                    and per-placement medians (writes no files)

Runs only inside this folder, calls programs with fixed argument lists (never a shell), downloads nothing and
writes only to build/ and unity/{Library,Temp,Logs,UserSettings} (all in .gitignore). The last stdout line of
build, replay, bots, shot, run and look-time is one JSON object. Works with Python 3.8+ on macOS and Windows.

Programs are found on their usual paths; override with CYTOCOON_UNITY (the Unity editor executable) and
CYTOCOON_DOTNET (the dotnet executable).
"""
import json
import os
import platform
import re
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.abspath(__file__))
UNITY_PROJECT = os.path.join(ROOT, "unity")
BUILD = os.path.join(ROOT, "build")
SIM_DLL = os.path.join(BUILD, "sim", "Cytocoon.Sim.dll")
REPLAYS = os.path.join(ROOT, "playtest", "replays")
WINDOWS = platform.system() == "Windows"
MAC = platform.system() == "Darwin"
TARGETS = {
    # target: (-buildTarget name, player path under build/<target>/, Unity module folder in PlaybackEngines)
    "macos": ("OSXUniversal", "Cytocoon.app", "MacStandaloneSupport"),
    "windows": ("Win64", "Cytocoon.exe", "WindowsStandaloneSupport"),
    "ios": ("iOS", "xcode", "iOSSupport"),
}
MODULE_NAMES = {"windows": "Windows Build Support (Mono)", "ios": "iOS Build Support", "macos": "Mac Build Support (Mono)"}
NAME = re.compile(r"^[a-z0-9][a-z0-9-]{0,40}$")


class Failure(Exception):
    pass


def log(msg):
    print(msg, file=sys.stderr, flush=True)


def emit(obj):
    print(json.dumps(obj), flush=True)


def timeout_for(command, slack=10):
    """The factory's timeout for a command minus some slack, so Unity is stopped before the factory kills us."""
    try:
        with open(os.path.join(ROOT, "playtest", "config.json"), encoding="utf-8") as f:
            value = json.load(f).get("timeouts", {}).get(command)
    except (OSError, ValueError):
        value = None
    defaults = {"build": 900, "test": 600, "replay": 120, "bots": 600, "shot": 180}
    value = value if isinstance(value, (int, float)) and value > slack * 2 else defaults.get(command, 600)
    return value - slack


# ------------------------------------------------------------------ programs

def unity_version():
    with open(os.path.join(UNITY_PROJECT, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as f:
        m = re.search(r"m_EditorVersion:\s*(\S+)", f.read())
    if not m:
        raise Failure("unity/ProjectSettings/ProjectVersion.txt has no m_EditorVersion")
    return m.group(1)


def find_unity():
    v = unity_version()
    env = os.environ.get("CYTOCOON_UNITY")
    if env:
        candidates = [env]
    elif WINDOWS:
        candidates = [os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Unity", "Hub", "Editor", v, "Editor", "Unity.exe")]
    else:
        candidates = ["/Volumes/External/Unity/Editors/%s/Unity.app/Contents/MacOS/Unity" % v,
                      "/Applications/Unity/Hub/Editor/%s/Unity.app/Contents/MacOS/Unity" % v]
    for c in candidates:
        if os.path.isfile(c):
            return c
    raise Failure("Unity %s not found (looked in: %s). Install it with Unity Hub or set CYTOCOON_UNITY." % (v, ", ".join(candidates)))


def playback_engines(unity):
    """The folders that hold the editor's build modules."""
    if WINDOWS:
        return [os.path.join(os.path.dirname(unity), "Data", "PlaybackEngines")]
    app = os.path.dirname(os.path.dirname(os.path.dirname(unity)))  # .../<version>/Unity.app
    return [os.path.join(os.path.dirname(app), "PlaybackEngines"), os.path.join(app, "Contents", "PlaybackEngines")]


def find_dotnet():
    env = os.environ.get("CYTOCOON_DOTNET")
    candidates = [env] if env else [shutil.which("dotnet") or "", "/usr/local/share/dotnet/dotnet", "/opt/homebrew/bin/dotnet",
                                    os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "dotnet", "dotnet.exe")]
    for c in candidates:
        if c and os.path.isfile(c):
            return c
    raise Failure("dotnet (the .NET SDK 10) not found; install it from https://dotnet.microsoft.com or set CYTOCOON_DOTNET")


def dotnet_env():
    env = dict(os.environ)
    env.update({"DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1", "DOTNET_SKIP_FIRST_TIME_EXPERIENCE": "1",
                "DOTNET_GENERATE_ASPNET_CERTIFICATE": "false", "MSBUILDDISABLENODEREUSE": "1"})
    return env


# ------------------------------------------------------------------ the .NET host

def build_sim():
    """Compiles the rules, tests and headless host (incremental; no NuGet packages, so nothing is downloaded)."""
    dotnet = find_dotnet()
    r = subprocess.run([dotnet, "build", os.path.join(ROOT, "sim", "Cytocoon.Sim.csproj"), "-c", "Release",
                        "-o", os.path.join(BUILD, "sim"), "-nologo", "-v", "q", "-p:UseSharedCompilation=false"],
                       cwd=ROOT, env=dotnet_env(), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, universal_newlines=True)
    if r.returncode != 0:
        log(r.stdout)
        raise Failure("the .NET build of the rules failed (sim/Cytocoon.Sim.csproj)")
    return dotnet


def sim(args, capture=False, timeout=None):
    dotnet = build_sim()
    cmd = [dotnet, SIM_DLL] + list(args) + ["--root", ROOT]
    if capture:
        return subprocess.run(cmd, cwd=ROOT, env=dotnet_env(), stdout=subprocess.PIPE, universal_newlines=True, timeout=timeout)
    return subprocess.run(cmd, cwd=ROOT, env=dotnet_env(), timeout=timeout).returncode


def last_json(text):
    for line in reversed((text or "").strip().splitlines()):
        line = line.strip()
        if line:
            try:
                return json.loads(line)
            except ValueError:
                return None
    return None


# ------------------------------------------------------------------ Unity

def run_unity(method, logname, extra, timeout, graphics=False, build_target=None):
    unity = find_unity()
    os.makedirs(os.path.join(BUILD, "logs"), exist_ok=True)
    logfile = os.path.join(BUILD, "logs", logname + ".log")
    cmd = [unity, "-batchmode", "-quit", "-projectPath", UNITY_PROJECT, "-logFile", logfile]
    if not graphics:
        cmd.append("-nographics")
    if build_target:
        cmd += ["-buildTarget", build_target]
    cmd += ["-executeMethod", method] + list(extra)
    log("unity: %s (log: %s)" % (method, os.path.relpath(logfile, ROOT)))
    try:
        code = subprocess.run(cmd, cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=timeout).returncode
    except subprocess.TimeoutExpired:
        raise Failure("Unity did not finish %s within %d s; see %s" % (method, timeout, os.path.relpath(logfile, ROOT)))
    text = ""
    try:
        with open(logfile, encoding="utf-8", errors="replace") as f:
            text = f.read()
    except OSError:
        pass
    for line in text.splitlines():
        if line.startswith("CYTOCOON:") or re.search(r"error CS\d+|Scripts have compiler errors", line):
            log(line)
    if code != 0:
        if "another Unity instance is running" in text or "Multiple Unity instances cannot open the same project" in text:
            raise Failure("the Unity project is open in another editor: close it and run the command again")
        if "No valid Unity Editor license found" in text:
            raise Failure("Unity found no licence: sign in to Unity Hub and activate a licence, then run again")
        raise Failure("Unity %s exited with %d; see %s" % (method, code, os.path.relpath(logfile, ROOT)))
    return text


def replay_checksums():
    """The headless .NET result of every replay in playtest/replays."""
    out = {}
    for name in sorted(os.listdir(REPLAYS)) if os.path.isdir(REPLAYS) else []:
        if not name.endswith(".replay"):
            continue
        r = sim(["replay", os.path.join("playtest", "replays", name)], capture=True, timeout=timeout_for("replay"))
        obj = last_json(r.stdout)
        if r.returncode != 0 or not obj:
            raise Failure("replay %s failed in the .NET host" % name)
        out[name] = {"outcome": obj["outcome"], "frames": obj["frames"], "checksum": obj["checksum"]}
    return out


def cmd_build(args):
    target = args[0] if args else "macos"
    if target not in TARGETS or len(args) > 1:
        raise Failure("usage: build [macos|windows|ios]")
    unity = find_unity()
    build_target, player, module = TARGETS[target]
    engines = [p for p in playback_engines(unity) if os.path.isdir(p)]
    if engines and not any(os.path.isdir(os.path.join(p, module)) for p in engines) and not (MAC and target == "macos"):
        raise Failure("the %s build needs the Unity module '%s' for Unity %s: in Unity Hub open Installs, choose "
                      "Add modules on %s and tick it" % (target, MODULE_NAMES[target], unity_version(), unity_version()))
    if target == "ios" and not MAC:
        raise Failure("the ios build needs macOS and Xcode")
    expected = replay_checksums()
    out_dir = os.path.join(BUILD, target)
    os.makedirs(out_dir, exist_ok=True)
    result = os.path.join(out_dir, "unity-replays.json")
    if os.path.exists(result):
        os.remove(result)
    run_unity("Cytocoon.EditorTools.Commands.Build", "build-" + target,
              ["-cytocoonTarget", target, "-cytocoonOut", out_dir, "-cytocoonReplays", REPLAYS],
              timeout_for("build", 30) - 30, build_target=build_target)
    with open(result, encoding="utf-8") as f:
        in_unity = json.load(f)
    for name, want in expected.items():
        got = in_unity.get(name)
        if got != want:
            raise Failure("determinism: %s gives %s in Unity but %s in the .NET host" % (name, got, want))
    path = os.path.join(out_dir, player)
    if target == "ios":
        path = build_ios_xcode(out_dir)
    emit({"build": "ok", "target": target, "output": os.path.relpath(path, ROOT).replace(os.sep, "/"),
          "replaysMatch": sorted(expected)})
    return 0


def build_ios_xcode(out_dir):
    """Compiles the exported Xcode project for devices, unsigned (signing is done by hand for TestFlight)."""
    xcodebuild = shutil.which("xcodebuild") or "/usr/bin/xcodebuild"
    if not os.path.isfile(xcodebuild):
        raise Failure("xcodebuild not found: install Xcode and select it with xcode-select")
    project = os.path.join(out_dir, "xcode", "Unity-iPhone.xcodeproj")
    logfile = os.path.join(BUILD, "logs", "xcodebuild-ios.log")
    with open(logfile, "w", encoding="utf-8") as f:
        r = subprocess.run([xcodebuild, "-project", project, "-scheme", "Unity-iPhone", "-configuration", "Release",
                            "-sdk", "iphoneos", "-destination", "generic/platform=iOS",
                            "-derivedDataPath", os.path.join(out_dir, "derived"),
                            "CODE_SIGNING_ALLOWED=NO", "CODE_SIGNING_REQUIRED=NO", "build"],
                           cwd=ROOT, stdout=f, stderr=subprocess.STDOUT)
    if r.returncode != 0:
        raise Failure("xcodebuild failed (is Xcode selected and its licence accepted?); see %s" % os.path.relpath(logfile, ROOT))
    return os.path.join(out_dir, "derived", "Build", "Products", "Release-iphoneos", "Cytocoon.app")


def cmd_shot(args):
    if len(args) != 2 or not all(NAME.match(a) for a in args):
        raise Failure("usage: shot SCENE MOMENT (lower-case names, for example: shot start first-frame)")
    scene, moment = args
    rel = os.path.join("build", "shots", "%s-%s.png" % (scene, moment))
    image = os.path.join(ROOT, rel)
    if os.path.exists(image):
        os.remove(image)
    run_unity("Cytocoon.EditorTools.Commands.Shot", "shot-%s-%s" % (scene, moment),
              ["-cytocoonScene", scene, "-cytocoonMoment", moment, "-cytocoonOut", image],
              timeout_for("shot"), graphics=True)
    if not os.path.isfile(image):
        raise Failure("Unity wrote no image")
    emit({"image": rel.replace(os.sep, "/")})
    return 0


def cmd_run(args):
    target = args[0] if args else ("windows" if WINDOWS else "macos")
    if target not in ("macos", "windows") or len(args) > 1:
        raise Failure("usage: run [macos|windows]")
    path = os.path.join(BUILD, target, TARGETS[target][1])
    if not os.path.exists(path):
        cmd_build([target])
    if target == "macos":
        subprocess.Popen(["/usr/bin/open", path], cwd=ROOT)
    else:
        subprocess.Popen([path], cwd=ROOT)
    emit({"run": os.path.relpath(path, ROOT).replace(os.sep, "/")})
    return 0


def main(argv):
    if not argv:
        print(__doc__)
        return 2
    cmd, args = argv[0], argv[1:]
    try:
        if cmd == "build":
            return cmd_build(args)
        if cmd == "test":
            return sim(["test"], timeout=timeout_for("test"))
        if cmd == "replay":
            if len(args) != 1:
                raise Failure("usage: replay FILE")
            return sim(["replay", args[0]], timeout=timeout_for("replay"))
        if cmd == "bots":
            return sim(["bots"] + args, timeout=timeout_for("bots"))
        if cmd == "record":
            return sim(["record"] + args)
        if cmd == "look-time":
            return sim(["look-time"] + args)
        if cmd == "shot":
            return cmd_shot(args)
        if cmd == "run":
            return cmd_run(args)
        raise Failure("unknown command %r; see python3 adapter.py" % cmd)
    except Failure as e:
        log("adapter: " + str(e))
        return 1
    except subprocess.TimeoutExpired as e:
        log("adapter: %s timed out" % (e.cmd[0] if e.cmd else cmd))
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
