#!/usr/bin/env python3
"""아이폰 실기기용 앱(서명 없는 IPA) 만들기 — Unity는 이 PC에서, Xcode는 GitHub의 클라우드 맥에서 (D80).

맥이 없는 Windows PC에서 쓴다. 무료 Unity Personal 라이선스는 클라우드에서 활성화하기 어려워서 (R25), 라이선스가 이미 있는
이 PC에서 Xcode 프로젝트까지 만들고 클라우드 맥(.github/workflows/ios-build.yml)은 Xcode 빌드만 한다.
Unity 계정 정보는 GitHub에 올리지 않는다.

실행 (프로젝트 루트에서):
    python -I Tools/ios/cloud_build.py               # 전체: Unity 빌드 → 올리기 → 맥에서 빌드 → IPA 받기
    python -I Tools/ios/cloud_build.py --skip-unity  # 이미 만든 Xcode 프로젝트(Game/Builds/iOS-Device)로 올리기부터
    python -I Tools/ios/cloud_build.py --pack-only   # Unity 빌드와 묶기까지만 (GitHub에 올리지 않음)

필요한 것
- Unity iOS 모듈: unity install-modules --editor-version 6000.3.29f1 --module ios
- GitHub CLI(gh)에 개인 계정 sungwon02로 로그인. 다른 계정이면 멈춘다 (회사 계정을 쓰지 않게, CLAUDE.md)
결과: Game/Builds/iOS-Cloud/<태그>/IDLE-unsigned.ipa → Sideloadly로 설치 (Docs/02_tech_design.md §3.7)

올리는 방법: 초안(draft) 릴리스에 묶음을 올리고 같은 이름의 태그를 push하면 워크플로가 돈다. 초안은 저장소에 쓰기 권한이 있는
사람만 볼 수 있어서 저장소가 공개여도 IPA가 공개되지 않는다. IPA를 받으면 초안은 지우고 태그는 남긴다 (어느 커밋을 설치했는지 기록).
"""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import tarfile
import time
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
XCODE = ROOT / "Game" / "Builds" / "iOS-Device"
OUT = ROOT / "Game" / "Builds" / "iOS-Cloud"
REPO = "sungwon02/IDLE"
ACCOUNT = "sungwon02"
BUILD_METHOD = "IdleGame.EditorTools.BuildCommands.BuildIOSDevice"
# 설치 직후에는 이미 떠 있는 프로그램의 PATH에 gh가 없을 수 있다
GH = shutil.which("gh") or r"C:\Program Files\GitHub CLI\gh.exe"
MACHO = (b"\xcf\xfa\xed\xfe", b"\xce\xfa\xed\xfe", b"\xca\xfe\xba\xbe")  # Mach-O 64비트 · 32비트 · 유니버설


def die(message):
    sys.exit("중단: " + message)


def run(*cmd):
    print(">", *cmd, flush=True)
    code = subprocess.run(cmd, cwd=ROOT).returncode
    if code != 0:
        die(f"명령이 실패했습니다 (종료 코드 {code}): {Path(cmd[0]).name} {cmd[1]}")


def read(*cmd):
    p = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if p.returncode != 0:
        die(f"{Path(cmd[0]).name} {cmd[1]} 실패: {p.stderr.strip()}")
    return p.stdout.strip()


def check_ready_to_upload():
    """개인 계정인지, 올릴 내용이 커밋과 같은지 확인하고 커밋 해시를 돌려준다."""
    if not Path(GH).exists():
        die("GitHub CLI(gh)가 없습니다")
    login = read(GH, "api", "user", "--jq", ".login")
    if login != ACCOUNT:
        die(f"gh가 {login} 계정으로 로그인돼 있습니다. 이 프로젝트는 {ACCOUNT} 계정만 씁니다 (CLAUDE.md)")
    # git status는 내용이 같아도 Unity가 줄바꿈만 다시 쓴 파일을 '바뀜'으로 표시한다 (Windows) → 내용으로 비교
    changed = read("git", "diff", "--name-only", "HEAD")
    if changed:
        die("커밋하지 않은 변경이 있습니다. 태그가 빌드한 내용과 달라지지 않게 먼저 커밋합니다:\n" + changed)
    return read("git", "rev-parse", "HEAD")


def build_xcode_project():
    log = OUT / "unity-build.log"
    log.unlink(missing_ok=True)
    run("unity", "build", str(ROOT / "Game"), "--target", "iOS", "--execute-method", BUILD_METHOD,
        "-o", str(XCODE), "--log-file", str(log), "--no-tail", "--allow-dirty-build")
    # Unity CLI는 실패해도 종료 코드 0을 낼 수 있다 (CLAUDE.md) → 로그의 결과로 판단
    if "Build Finished, Result: Success" not in log.read_text(encoding="utf-8", errors="replace"):
        die(f"Unity 빌드가 성공으로 끝나지 않았습니다. 로그: {log}")


def unix_modes(info):
    """Windows에는 실행 권한이 없으므로, 맥에서 실행할 파일(스크립트·il2cpp 같은 도구)에 실행 권한을 적어 넣는다."""
    info.uid = info.gid = 0
    info.uname = info.gname = ""
    info.mode = 0o755
    if info.isfile():
        with open(XCODE / info.name, "rb") as f:
            head = f.read(4)
        if not (head.startswith(b"#!") or head in MACHO or info.name.endswith(".sh")):
            info.mode = 0o644
    return info


def pack(folder):
    if not (XCODE / "Unity-iPhone.xcodeproj" / "project.pbxproj").exists():
        die(f"Xcode 프로젝트가 없습니다: {XCODE}")
    folder.mkdir(parents=True, exist_ok=True)
    tgz = folder / "ios-xcode.tgz"
    print(f"묶는 중: {tgz}", flush=True)
    with tarfile.open(tgz, "w:gz", compresslevel=6) as tar:
        tar.add(XCODE, arcname=".", filter=unix_modes)
    with open(tgz, "rb") as f:
        digest = hashlib.file_digest(f, "sha256").hexdigest()
    checksum = folder / "ios-xcode.tgz.sha256"
    checksum.write_text(f"{digest}  {tgz.name}\n", encoding="ascii", newline="\n")
    print(f"묶음 크기: {tgz.stat().st_size / 1024 ** 2:.0f}MB", flush=True)
    return tgz, checksum


def wait_for_run(tag):
    """태그로 시작된 실행이 끝날 때까지 기다리고 (실행 번호, 결과)를 돌려준다."""
    started, run_id = time.time(), None
    while True:
        if run_id is None:
            rows = json.loads(read(GH, "run", "list", "--repo", REPO, "--branch", tag, "--json", "databaseId,url"))
            if rows:
                run_id = str(rows[0]["databaseId"])
                print("클라우드 빌드 시작:", rows[0]["url"], flush=True)
            elif time.time() - started > 300:
                die(f"5분이 지나도 클라우드 빌드가 시작되지 않았습니다: https://github.com/{REPO}/actions")
        else:
            state = json.loads(read(GH, "run", "view", run_id, "--repo", REPO, "--json", "status,conclusion"))
            if state["status"] == "completed":
                return run_id, state["conclusion"]
        time.sleep(15)


def main():
    parser = argparse.ArgumentParser(description="아이폰용 서명 없는 IPA 만들기 (D80)")
    parser.add_argument("--skip-unity", action="store_true", help="이미 만든 Xcode 프로젝트를 쓴다")
    parser.add_argument("--pack-only", action="store_true", help="묶기까지만 하고 올리지 않는다")
    args = parser.parse_args()

    commit = None if args.pack_only else check_ready_to_upload()
    tag = f"ios-build-{datetime.now():%Y%m%d-%H%M}"
    folder = OUT / tag
    OUT.mkdir(parents=True, exist_ok=True)
    if not args.skip_unity:
        build_xcode_project()
    tgz, checksum = pack(folder)
    if args.pack_only:
        return

    run(GH, "release", "create", tag, "--repo", REPO, "--draft", "--target", commit, "--title", tag,
        "--notes", f"아이폰 확인용 빌드 (D80), 커밋 {commit[:7]}. IPA를 받으면 지운다.", str(tgz), str(checksum))
    run("git", "tag", tag, commit)
    run("git", "push", "origin", f"refs/tags/{tag}")

    run_id, conclusion = wait_for_run(tag)
    if conclusion != "success":
        log = folder / "failed.log"
        log.write_text(read(GH, "run", "view", run_id, "--repo", REPO, "--log-failed"), encoding="utf-8")
        die(f"클라우드 빌드 결과가 {conclusion}입니다. 로그: {log}\n"
            f"초안 릴리스와 태그 {tag}는 남겨 둡니다 (워크플로만 다시 돌리기: gh run rerun {run_id} --repo {REPO})")
    run(GH, "release", "download", tag, "--repo", REPO, "--pattern", "IDLE-unsigned.ipa", "--dir", str(folder))
    run(GH, "release", "delete", tag, "--repo", REPO, "--yes")
    tgz.unlink()
    print("완료:", folder / "IDLE-unsigned.ipa")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    main()
