#!/usr/bin/env python3
"""cloud_build.py 시험: 임시 git 저장소에서 unity·gh·git push만 가짜로 바꾸고(나머지 git은 진짜) 여러 상황을 돌려 본다.

실행: python -I Tools/ios/test_cloud_build.py   (약 30초. Unity·GitHub·인터넷은 쓰지 않는다)
cloud_build.py를 고치면 돌린다. 진짜 Unity와 클라우드 맥에서 되는지는 이 시험으로 알 수 없다.
"""
import contextlib
import importlib.util
import io
import json
import os
import shutil
import stat
import subprocess
import sys
import tempfile
import types
from pathlib import Path

SCRIPT = Path(__file__).with_name("cloud_build.py")
TAG = "ios-build-20261223-080215"
TOKEN = "SECRET" + "x" * 41
BUILT = "Build Finished, Result: Success."
QUEUED = {"id": 7, "status": "queued", "conclusion": None, "html_url": "https://x/7"}
# gh가 돌려주는 답 (종료 코드, 표준 출력, 오류 출력)
FOUND = (0, "", "")
RESET = (1, "", "wsarecv: An existing connection was forcibly closed by the remote host.")
NO_TAG = (1, "", "gh: Not Found (HTTP 404)")
DRAFT = (0, TAG + "\n", "")
NO_DRAFT = (0, "", "")
NEW_BUILD = ("unity", "release create", "git push")  # 이어받기에서는 하나도 불리면 안 되는 것

real_run = subprocess.run
failures = []


def finished(conclusion):
    return {**QUEUED, "status": "completed", "conclusion": conclusion}


def turns(values):
    """차례로 하나씩 내고, 마지막 것은 되풀이한다."""
    values = list(values)
    while True:
        yield values.pop(0) if len(values) > 1 else values[0]


def git(root, *args):
    return real_run(["git", *args], cwd=root, capture_output=True, text=True, encoding="utf-8").stdout.strip()


def make_repo():
    root = Path(tempfile.mkdtemp(prefix="cloud_build_test_"))
    for folder in ("Tools/ios", "Game/Assets", "Docs"):
        (root / folder).mkdir(parents=True)
    shutil.copy(SCRIPT, root / "Tools/ios/cloud_build.py")
    (root / "Game/Assets/a.cs").write_bytes(b"one\r\ntwo\r\n")
    (root / "Docs/d.md").write_text("d")
    (root / ".gitignore").write_text("Game/Builds/\n")
    git(root, "init", "-q")
    for key, value in (("core.autocrlf", "true"), ("user.email", "t@t"), ("user.name", "t")):
        git(root, "config", key, value)
    git(root, "add", "-A")
    git(root, "commit", "-qm", "c1")
    return root


def remove(root):
    def unlock(function, path, _):  # git은 파일을 읽기 전용으로 만든다
        os.chmod(path, stat.S_IWRITE)
        function(path)
    shutil.rmtree(root, onexc=unlock)


def scenario(name, expect, *, argv=(), before=None, during=None, login="sungwon02", unity=(0, BUILT), has_unity=True,
             runs=("", QUEUED, finished("success")), failed_log=(0, "실패한 줄"), create=0, push=0, download=(0,), delete=0,
             drafts=DRAFT, tag_on_github=FOUND, says="", never=()):
    """expect: 끝날 때 나와야 하는 말 · says: 도중에라도 나와야 하는 말 · never: 불리면 안 되는 명령"""
    root = make_repo()
    first_commit = git(root, "rev-parse", "HEAD")
    open_file = before(root) if before else None
    spec = importlib.util.spec_from_file_location("cloud_build", root / "Tools/ios/cloud_build.py")
    cb = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(cb)
    calls, problems, waited = [], [], [0]
    runs, download = turns(runs), turns(download)

    def fake_run(cmd, **options):
        def answer(code=0, out="", err=""):
            return subprocess.CompletedProcess(cmd, code, out, err)
        cmd = list(cmd)
        env = options.get("env") or {}
        if (options.get("stdin"), env.get("GCM_INTERACTIVE"), env.get("GIT_TERMINAL_PROMPT")) != (subprocess.DEVNULL, "never", "0"):
            problems.append(f"입력을 기다릴 수 있는 명령: {cmd[:3]}")
        if cmd[0] == "unity":
            calls.append("unity")
            if "--timeout" not in cmd:
                problems.append("Unity 빌드에 시간 제한이 없음")
            code, result = unity
            if result:
                Path(cmd[cmd.index("--log-file") + 1]).write_text(f"-accessToken\n{TOKEN}\n{result}\n", encoding="utf-8")
            project = root / "Game/Builds/iOS-Device/Unity-iPhone.xcodeproj"
            project.mkdir(parents=True, exist_ok=True)
            (project / "project.pbxproj").write_text("p")
            if during:
                during(root)
            return answer(code)
        if cmd[0] == cb.GH:
            if cmd[1] == "api":
                if cmd[2] == "user":
                    return answer(0, login + "\n")
                if "/git/ref/tags/" in cmd[2]:
                    return answer(*tag_on_github)
                run = next(runs)
                return answer(*run) if isinstance(run, tuple) else answer(0, (json.dumps(run) if run else "") + "\n")
            action = " ".join(cmd[1:3])
            calls.append(action)
            if action == "release create" and "--target" in cmd:
                problems.append("--target을 쓰면 push하지 않은 커밋에서 실패한다")
            if action == "run view":
                return answer(*failed_log) if "--log-failed" in cmd else answer(0, "요약: 이유")
            return {"release list": lambda: answer(*drafts), "release create": lambda: answer(create),
                    "release download": lambda: answer(next(download)), "release delete": lambda: answer(delete)}[action]()
        if cmd[:2] == ["git", "push"]:
            calls.append("git push")
            return answer(push)
        return real_run(cmd, **options)

    def fake_sleep(seconds):
        waited[0] += seconds
        if waited[0] > 48 * 3600:
            raise RuntimeError("이틀이 지나도 끝나지 않음")

    cb.GH = sys.executable  # 있는 파일이기만 하면 된다. 실제로 실행하지는 않는다
    cb.subprocess = types.SimpleNamespace(run=fake_run, DEVNULL=subprocess.DEVNULL)
    cb.time = types.SimpleNamespace(sleep=fake_sleep)
    cb.shutil = types.SimpleNamespace(which=lambda name: name if has_unity else None)
    sys.argv = ["cloud_build.py", *argv]
    out = io.StringIO()
    try:
        with contextlib.redirect_stdout(out):
            cb.main()
        end = "완료"
    except SystemExit as e:
        end = str(e)
    except KeyboardInterrupt:
        end = "사용자가 멈춤"
    except Exception as e:
        end = f"예외 {type(e).__name__}: {e}"

    text = out.getvalue() + end
    if expect not in end:
        problems.append(f"'{expect}'로 끝나야 함")
    if says not in text:
        problems.append(f"'{says}'를 알려야 함")
    problems += [f"부르면 안 되는 명령: {c}" for c in calls if c in never]
    if TOKEN in text or any(TOKEN in p.read_text(encoding="utf-8") for p in root.rglob("*.log")) and "가리지 못했습니다" not in text:
        problems.append("토큰이 말없이 남음")
    if list(root.rglob("ios-xcode.tgz")):
        problems.append("250MB 묶음이 PC에 남음")
    if end == "완료" and not argv and [git(root, "rev-parse", t) for t in git(root, "tag").split()] != [first_commit]:
        problems.append("태그가 시작할 때의 커밋에 붙지 않음")
    if open_file:
        open_file.close()
    remove(root)
    print(f"{'실패' if problems else '통과'} [{name}] {waited[0]}초 뒤 '{end.splitlines()[0][:70]}'", *problems, sep="\n   ")
    if problems:
        failures.append(name)


def write(path, data):
    return lambda root: (root / path).write_bytes(data) and None


def commit(path, data):
    def action(root):
        (root / path).write_bytes(data)
        git(root, "commit", "-qam", "c2")
    return action


def stop(root):
    raise KeyboardInterrupt


def lock_log(root):
    (root / "Game/Builds/iOS-Cloud/unity-build.log").chmod(stat.S_IREAD)


def already_received(root):
    folder = root / "Game/Builds/iOS-Cloud" / TAG
    folder.mkdir(parents=True)
    (folder / "IDLE-unsigned.ipa").write_bytes(b"x")


def old_log_open(root):
    log = root / "Game/Builds/iOS-Cloud/unity-build.log"
    log.parent.mkdir(parents=True)
    log.write_text("old")
    return open(log)


def main():
    code, resume = "Game/Assets/a.cs", ["--resume", TAG]
    scenario("정상", "완료")
    # 태그의 커밋 = 앱의 내용
    scenario("문서만 커밋 안 함", "완료", before=write("Docs/d.md", b"zz"))
    scenario("코드 커밋 안 함", "먼저 커밋합니다", before=write(code, b"zz"), never=NEW_BUILD)
    scenario("새 파일 커밋 안 함", "먼저 커밋합니다", before=write("Game/Assets/new.cs", b"zz"), never=NEW_BUILD)
    scenario("빌드 중 줄바꿈만 바뀜", "완료", during=write(code, b"one\ntwo\n"))
    scenario("빌드 중 Unity가 파일을 고침", "빌드하는 동안 바뀌었습니다", during=write(code, b"one\nTWO\n"), never=("release create",))
    scenario("빌드 중 새 .meta가 생김", "빌드하는 동안 바뀌었습니다", during=write(code + ".meta", b"m"), never=("release create",))
    scenario("빌드 중 문서 커밋", "완료", during=commit("Docs/d.md", b"d2"))
    scenario("빌드 중 코드 커밋", "빌드하는 동안 바뀌었습니다", during=commit(code, b"new\r\n"), never=("release create",))
    # Unity 단계
    scenario("Unity 실패 (종료 코드 0)", "성공으로 끝나지 않았습니다 (종료 코드 0)", unity=(0, "Build Finished, Result: Failure."))
    scenario("Unity 실패 (종료 코드 1)", "성공으로 끝나지 않았습니다 (종료 코드 1)", unity=(1, BUILT))
    scenario("Unity 실패, 로그를 못 고침", "성공으로 끝나지 않았습니다 (종료 코드 1)", unity=(1, BUILT), during=lock_log, says="토큰을 가리지 못했습니다")
    scenario("Unity가 시작하지 못함", "Unity가 시작하지 못함", unity=(0, None))
    scenario("빌드 중 Ctrl+C", "사용자가 멈춤", during=stop, never=("release create",))
    scenario("unity 명령 없음", "unity 명령이 없습니다", has_unity=False, never=NEW_BUILD)
    if os.name == "nt":  # 열려 있는 파일을 못 지우는 것은 Windows뿐
        scenario("예전 로그가 열려 있음", "예전 로그가 다른 프로그램에 열려 있습니다", before=old_log_open, never=NEW_BUILD)
    # 올리기
    scenario("다른 GitHub 계정", "계정만 씁니다", login="someone-else", never=NEW_BUILD)
    scenario("올리기 실패", "초안이 남아 있을 수 있습니다", create=1, never=("git push",))
    scenario("태그 올리기 실패", "태그를 올리지 못했습니다", push=128, says="--resume ios-build-")
    # 클라우드 빌드 기다리기
    scenario("5분 끊겼다 돌아옴", "완료", runs=[RESET] * 20 + [finished("success")])
    scenario("계속 끊김", "10분 동안 GitHub에 묻지 못했습니다", runs=[RESET], says="--resume ios-build-")
    scenario("시작되지 않음", "5분이 지나도", runs=[""], says="--resume ios-build-")
    scenario("줄만 서 있음", "90분이 지나도", runs=[QUEUED], says="--resume ios-build-")
    scenario("맥 빌드 실패", "결과가 failure입니다", runs=[finished("failure")], never=("release delete",))
    scenario("기록 없는 실패", "결과가 startup_failure입니다", runs=[finished("startup_failure")], failed_log=(1, ""))
    # IPA 받기
    scenario("받기가 두 번 끊김", "완료", download=(1, 1, 0))
    scenario("받기가 계속 실패", "클라우드 빌드는 성공했습니다. 이어서 받기", download=(1,), never=("release delete",))
    scenario("초안 지우기 실패", "완료", delete=1, says="초안 릴리스를 지우지 못했습니다")
    # 이어받기
    scenario("이어받기", "완료", argv=resume, never=NEW_BUILD)
    scenario("이어받기: 네 자리 시각", "완료", argv=["--resume", TAG[:-2]], drafts=(0, TAG[:-2] + "\n", ""), never=NEW_BUILD)
    scenario("이어받기: 이름이 비슷한 초안만 있음", "초안 릴리스가 없습니다", argv=["--resume", TAG[:-2]], never=NEW_BUILD)
    scenario("이어받기: 빈 값", "태그 이름이 아닙니다", argv=["--resume", ""], never=NEW_BUILD)
    scenario("이어받기: = 뒤가 빈 값", "태그 이름이 아닙니다", argv=["--resume="], never=NEW_BUILD)
    scenario("이어받기: 다른 이름", "태그 이름이 아닙니다", argv=["--resume", "v1.0"], never=NEW_BUILD)
    scenario("이어받기: 이미 받음", "완료", argv=resume, before=already_received, drafts=NO_DRAFT, says="이미 받은 빌드입니다",
             never=NEW_BUILD + ("release download",))
    scenario("이어받기: 초안 없음", "초안 릴리스가 없습니다", argv=resume, drafts=NO_DRAFT, never=NEW_BUILD)
    scenario("이어받기: 태그를 안 올림", "태그가 GitHub에 없습니다", argv=resume, tag_on_github=NO_TAG, never=NEW_BUILD)
    scenario("이어받기: 확인하다 끊김", "완료", argv=resume, drafts=RESET, tag_on_github=RESET, never=NEW_BUILD)
    print("\n전부 통과" if not failures else f"\n실패 {len(failures)}개: {failures}")
    sys.exit(bool(failures))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    main()
