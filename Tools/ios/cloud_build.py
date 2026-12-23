#!/usr/bin/env python3
"""아이폰 실기기용 앱(서명 없는 IPA) 만들기 — Unity는 이 PC에서, Xcode는 GitHub의 클라우드 맥에서 (D80).

맥이 없는 Windows PC에서 쓴다. 무료 Unity Personal 라이선스는 클라우드에서 활성화하기 어려워서 (R25), 라이선스가 이미 있는
이 PC에서 Xcode 프로젝트까지 만들고 클라우드 맥(.github/workflows/ios-build.yml)은 Xcode 빌드만 한다.
Unity 계정 정보는 GitHub에 올리지 않는다.

실행 (커밋한 뒤, 프로젝트 루트에서. Unity 에디터는 닫아 둔다):
    python -I Tools/ios/cloud_build.py                # Unity 빌드 → 올리기 → 맥에서 빌드 → IPA 받기 (약 20분)
    python -I Tools/ios/cloud_build.py --resume 태그   # 태그를 올린 뒤에 끊겼을 때: 이어서 기다리고 IPA 받기

필요한 것
- Unity iOS 모듈: unity install-modules --editor-version 6000.3.29f1 --module ios
- GitHub CLI(gh)에 개인 계정 sungwon02로 로그인. 다른 계정이면 멈춘다 (회사 계정을 쓰지 않게, CLAUDE.md)
결과: Game/Builds/iOS-Cloud/<태그>/IDLE-unsigned.ipa → Sideloadly로 설치 (Docs/06_iphone_install.md)

올리는 방법: 초안(draft) 릴리스에 묶음을 올리고 같은 이름의 태그를 push하면 워크플로가 돈다. 초안은 저장소에 쓰기 권한이 있는
사람만 볼 수 있어서 저장소가 공개여도 IPA가 공개되지 않는다. IPA를 받으면 초안은 지우고 태그는 남긴다 (어느 커밋을 설치했는지 기록).
"""
import argparse
import hashlib
import json
import os
import re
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
RECORDED = ("Game", ".github/workflows")  # 앱에 들어가는 것과 맥에서 도는 순서 — 태그의 커밋에 그대로 있어야 하는 것
BUILD_METHOD = "IdleGame.EditorTools.BuildCommands.BuildIOSDevice"
# 설치 직후에는 이미 떠 있는 프로그램의 PATH에 gh가 없을 수 있다
GH = shutil.which("gh") or r"C:\Program Files\GitHub CLI\gh.exe"
MACHO = (b"\xcf\xfa\xed\xfe", b"\xce\xfa\xed\xfe", b"\xca\xfe\xba\xbe")  # Mach-O 64비트 · 32비트 · 유니버설
NO_PROMPT = {**os.environ, "GCM_INTERACTIVE": "never", "GIT_TERMINAL_PROMPT": "0"}


def die(message):
    sys.exit("중단: " + message)


def start(cmd, **options):
    # 지켜보는 사람 없이 돌기도 한다 → 로그인 창이나 질문을 띄우고 끝없이 기다리는 대신 바로 실패하게 한다
    return subprocess.run(cmd, cwd=ROOT, env=NO_PROMPT, stdin=subprocess.DEVNULL, **options)


def show(*cmd):
    print(">", *cmd, flush=True)
    return start(cmd).returncode


def run(*cmd, tries=1, hint=""):
    for left in reversed(range(tries)):
        code = show(*cmd)
        if code == 0:
            return
        if left:
            time.sleep(20)  # 인터넷이 잠깐 끊기는 일이 있다 (이 PC에서 GitHub 연결이 몇 번 연달아 끊긴 적 있음)
    die(f"명령이 실패했습니다 (종료 코드 {code}): {Path(cmd[0]).name} {' '.join(cmd[1:3])}\n{hint}".rstrip())


def capture(*cmd):
    return start(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")


def read(*cmd):
    p = capture(*cmd)
    if p.returncode != 0:
        die(f"{Path(cmd[0]).name} {cmd[1]} 실패: {p.stderr.strip()}")
    return p.stdout.strip()


def check_account():
    if not Path(GH).exists():
        die("GitHub CLI(gh)가 없습니다")
    login = read(GH, "api", "user", "--jq", ".login")
    if login != ACCOUNT:
        die(f"gh가 {login} 계정으로 로그인돼 있습니다. 이 프로젝트는 {ACCOUNT} 계정만 씁니다 (CLAUDE.md)")


def require_recorded(commit, advice):
    """앱에 들어가는 내용이 커밋과 같은지 확인한다. 다르면 태그가 '무엇을 설치했는지'의 기록이 되지 못한다."""
    # git status는 내용이 같아도 Unity가 줄바꿈만 다시 쓴 파일을 '바뀜'으로 표시한다 (Windows) → 내용으로 비교.
    # git diff에는 새로 만든 파일이 나오지 않아서 따로 본다
    changed = (read("git", "diff", "--name-only", commit, "--", *RECORDED)
               or read("git", "ls-files", "--others", "--exclude-standard", "--", *RECORDED))
    if changed:
        die(f"커밋 {commit[:7]}에 없는 변경이 있습니다. {advice}\n{changed}")


def mask_token(log):
    """로그 내용을 돌려주면서 파일 속 Unity 로그인 토큰을 가린다. Unity는 실행 인자를 로그에 그대로 적는데 거기에 토큰이 있다."""
    text = ""
    if log.exists():
        try:
            text = re.sub(r"(-accessToken\s+)\S+", r"\1***", log.read_text(encoding="utf-8", errors="replace"))
            log.write_text(text, encoding="utf-8")
        except OSError as e:  # 여기서 멈추면 Unity가 왜 실패했는지가 가려진다
            print(f"주의: 로그의 Unity 토큰을 가리지 못했습니다 ({e}). Unity가 끝난 뒤 이 파일을 지웁니다: {log}", flush=True)
    return text


def build_xcode_project():
    if not shutil.which("unity"):
        die("unity 명령이 없습니다 (Unity CLI — Docs/02_tech_design.md §1 Windows 개발 환경)")
    OUT.mkdir(parents=True, exist_ok=True)
    log = OUT / "unity-build.log"
    try:
        log.unlink(missing_ok=True)
    except PermissionError:
        die(f"예전 로그가 다른 프로그램에 열려 있습니다. Unity가 아직 돌고 있는지 확인합니다: {log}")
    try:
        # 보통 1~6분 걸린다. 1시간이 지나면 멈춘 것으로 보고 끝낸다
        code = show("unity", "build", str(ROOT / "Game"), "--target", "iOS", "--execute-method", BUILD_METHOD,
                    "-o", str(XCODE), "--log-file", str(log), "--no-tail", "--allow-dirty-build", "--timeout", "3600")
    finally:  # 도중에 멈춰도(Ctrl+C) 토큰은 가린다
        text = mask_token(log)
    # Unity CLI는 실패해도 종료 코드 0을 낼 수 있다 (CLAUDE.md) → 로그의 결과도 본다
    if code != 0 or "Build Finished, Result: Success" not in text:
        die(f"Unity 빌드가 성공으로 끝나지 않았습니다 (종료 코드 {code}). 로그: {log if text else '없음 (Unity가 시작하지 못함)'}")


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


def resume_command(tag):
    return f"python -I Tools/ios/cloud_build.py --resume {tag}"


def delete_command(tag):
    return f"gh release delete {tag} --repo {REPO} --yes"


def wait_for_run(tag):
    """태그로 시작된 실행이 끝날 때까지 기다리고 그 실행의 정보를 돌려준다. 인터넷이 잠깐 끊겨도 계속 묻는다."""
    # 15초마다 묻고, 시계가 아니라 횟수로 센다 (PC가 절전에서 깨어났을 때 바로 포기하지 않게)
    failed = missing = waited = 0
    status = None
    while True:
        p = capture(GH, "api", f"repos/{REPO}/actions/runs?branch={tag}", "--jq", ".workflow_runs[0]")
        if p.returncode != 0:
            failed += 1
            if failed >= 40:
                die(f"10분 동안 GitHub에 묻지 못했습니다: {p.stderr.strip()}\n"
                    f"클라우드 빌드는 계속 돌고 있을 수 있습니다. 이어서 받기: {resume_command(tag)}")
        else:
            failed = 0
            info = json.loads(p.stdout.strip() or "null")  # 실행이 아직 없으면 gh는 빈 줄을 낸다
            if info:
                if info["status"] != status:
                    status = info["status"]
                    print(f"클라우드 빌드 ({status}): {info['html_url']}", flush=True)
                if status == "completed":
                    return info
                waited += 1
                if waited >= 360:  # 빌드 자체는 워크플로가 60분에서 끊는다. 맥을 배정받지 못하고 줄만 서 있을 때를 위한 것
                    die(f"90분이 지나도 끝나지 않았습니다 (상태: {status}): {info['html_url']}\n이어서 받기: {resume_command(tag)}")
            else:
                missing += 1
                if missing >= 20:
                    die(f"5분이 지나도 클라우드 빌드가 시작되지 않았습니다: https://github.com/{REPO}/actions\n"
                        f"시작된 뒤 이어서 받기: {resume_command(tag)}")
        time.sleep(15)


def receive(tag):
    """클라우드 빌드를 기다려 IPA를 받고 초안 릴리스를 지운다."""
    folder = OUT / tag
    folder.mkdir(parents=True, exist_ok=True)
    info = wait_for_run(tag)
    if info["conclusion"] != "success":
        log = folder / "failed.log"
        p = capture(GH, "run", "view", str(info["id"]), "--repo", REPO, "--log-failed")
        if not p.stdout.strip():  # 시작도 못 했거나 시간 제한으로 끊기면 '실패한 단계'의 기록이 없다 → 요약에 이유가 나온다
            p = capture(GH, "run", "view", str(info["id"]), "--repo", REPO)
        log.write_text(p.stdout or p.stderr, encoding="utf-8")
        die(f"클라우드 빌드 결과가 {info['conclusion']}입니다: {info['html_url']}\n로그: {log}\n"
            f"- 일시적인 오류면: gh run rerun {info['id']} --repo {REPO} 하고 1분쯤 뒤에 {resume_command(tag)}\n"
            "- 고칠 것이 있으면: 고쳐서 커밋한 뒤 처음부터 다시 실행 (다시 돌리기는 이 태그의 내용을 그대로 쓴다)\n"
            f"- 초안 릴리스와 태그가 남아 있다. 더 쓰지 않으면: {delete_command(tag)} --cleanup-tag 하고 git tag -d {tag}")
    run(GH, "release", "download", tag, "--repo", REPO, "--pattern", "IDLE-unsigned.ipa", "--dir", str(folder), "--clobber",
        tries=5, hint=f"클라우드 빌드는 성공했습니다. 이어서 받기: {resume_command(tag)}")
    if show(GH, "release", "delete", tag, "--repo", REPO, "--yes") != 0:
        print(f"주의: IPA는 받았지만 초안 릴리스를 지우지 못했습니다. 나중에: {delete_command(tag)}", flush=True)
    print("완료:", folder / "IDLE-unsigned.ipa")


def resume(tag):
    """태그를 올린 뒤에 끊긴 빌드를 이어 받는다. 이어 받을 것이 없으면 기다리지 않고 바로 알려 준다."""
    if not re.fullmatch(r"ios-build-\d{8}-\d{4,6}", tag):
        die(f"태그 이름이 아닙니다: {tag!r} (예: ios-build-20261223-080215)")
    # GitHub이 '없다'고 답했을 때만 믿는다. 인터넷 오류면 넘어가고 wait_for_run이 다시 묻는다.
    # release view는 쓰지 않는다: 초안을 묻다가 연결이 끊겨도 'release not found'라고 답할 때가 있다
    p = capture(GH, "release", "list", "--repo", REPO, "--limit", "100", "--json", "tagName", "--jq", ".[].tagName")
    if p.returncode == 0 and tag not in p.stdout.split():
        ipa = OUT / tag / "IDLE-unsigned.ipa"
        if not ipa.exists():
            die(f"GitHub에 {tag}의 초안 릴리스가 없습니다. 처음부터 다시 실행합니다")
        print("이미 받은 빌드입니다:", ipa)
        return
    if "HTTP 404" in capture(GH, "api", f"repos/{REPO}/git/ref/tags/{tag}").stderr:
        die(f"초안은 올라갔지만 빌드를 시작하는 태그가 GitHub에 없습니다.\n"
            f"- 이 PC에 태그가 있으면(git tag -l {tag}): git push origin refs/tags/{tag} 뒤에 {resume_command(tag)}\n"
            f"- 없으면: {delete_command(tag)} 하고 처음부터 다시 실행")
    receive(tag)


def main():
    parser = argparse.ArgumentParser(description="아이폰용 서명 없는 IPA 만들기 (D80)")
    parser.add_argument("--resume", metavar="태그", help="태그를 올린 뒤에 끊긴 빌드를 이어서 기다리고 IPA를 받는다")
    args = parser.parse_args()

    check_account()
    if args.resume is not None:  # 빈 값('--resume ""')을 '옵션 없음'으로 보고 새로 빌드하지 않게
        resume(args.resume)
        return

    commit = read("git", "rev-parse", "HEAD")
    require_recorded(commit, "먼저 커밋합니다:")
    build_xcode_project()
    require_recorded(commit, "빌드하는 동안 바뀌었습니다 (Unity가 고친 것일 수 있음). 확인하고 커밋한 뒤 다시 실행합니다:")

    tag = f"ios-build-{datetime.now():%Y%m%d-%H%M%S}"
    tgz, checksum = pack(OUT / tag)
    try:
        # --target은 쓰지 않는다: 아직 push하지 않은 커밋이면 GitHub이 거절한다. 커밋은 아래에서 태그와 함께 올라간다
        run(GH, "release", "create", tag, "--repo", REPO, "--draft", "--title", tag,
            "--notes", f"아이폰 확인용 빌드 (D80), 커밋 {commit[:7]}. IPA를 받으면 지운다.", str(tgz), str(checksum),
            hint=f"초안이 남아 있을 수 있습니다. 지우고 처음부터 다시 실행합니다: {delete_command(tag)}")
    finally:
        tgz.unlink(missing_ok=True)  # 약 250MB. 올렸으면 초안에 있고, 못 올렸으면 처음부터 다시 만든다
    run("git", "tag", tag, commit)
    if show("git", "push", "origin", f"refs/tags/{tag}") != 0:
        die(f"태그를 올리지 못했습니다. 초안 릴리스와 이 PC의 태그 {tag}는 남아 있습니다.\n"
            f"이어서 하기: git push origin refs/tags/{tag} 뒤에 {resume_command(tag)}")
    receive(tag)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    main()
