import subprocess
import sys
from pathlib import Path

ZERO = "0" * 40

for stream in (sys.stdout, sys.stderr):
    try:
        stream.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass


def git(*args, check=True):
    return subprocess.run(["git", *args], capture_output=True, encoding="utf-8", errors="replace", check=check).stdout


def load_terms():
    root = Path(git("rev-parse", "--show-toplevel").strip())
    file = root / "local" / "banned-terms.txt"
    if not file.exists():
        print(f"pre-push: {file} 가 없어 push 를 멈춥니다. 회사·사내 이름을 한 줄에 하나 적어 두세요.", file=sys.stderr)
        sys.exit(1)
    terms = [t.strip() for t in file.read_text(encoding="utf-8-sig").splitlines() if t.strip() and not t.startswith("#")]
    if not terms:
        print(f"pre-push: {file} 가 비어 있어 push 를 멈춥니다.", file=sys.stderr)
        sys.exit(1)
    return terms


def hits_in(text, terms):
    low = text.lower()
    return [t for t in terms if t.lower() in low]


def scan_grep(terms, target):
    found = []
    for term in terms:
        args = ["grep", "-n", "-I", "-i", "-F", "-e", term]
        args += ["--cached"] if target == "--index" else [target]
        out = git(*args, check=False)
        found += [f"{line[:200]}  ← {term}" for line in out.splitlines()]
    return found


def scan_commits(terms, commits):
    found = []
    for c in commits:
        short = c[:7]
        meta = git("log", "-1", "--format=%an <%ae>%n%cn <%ce>%n%B", c)
        for t in hits_in(meta, terms):
            found.append(f"{short} 작성자·커미터·메시지  ← {t}")
        names = git("diff-tree", "-r", "--root", "--no-commit-id", "--name-only", c).splitlines()
        for name in names:
            for t in hits_in(name, terms):
                found.append(f"{short} 파일 이름 {name}  ← {t}")
        patch = git("show", "--format=", "-U0", "--no-color", "--text", c)
        file, line_no = "?", 0
        for line in patch.splitlines():
            if line.startswith("+++ "):
                file = line[6:] if line.startswith("+++ b/") else line[4:]
            elif line.startswith("@@"):
                line_no = int(line.split("+")[1].split(",")[0].split(" ")[0])
            elif line.startswith("+"):
                for t in hits_in(line[1:], terms):
                    found.append(f"{short} {file}:{line_no}: {line[1:].strip()[:160]}  ← {t}")
                line_no += 1
    return found


def report(found):
    if not found:
        return 0
    print(f"pre-push: 금지어 {len(found)}건. push 를 멈춥니다.", file=sys.stderr)
    for f in found:
        print("  " + f, file=sys.stderr)
    return 1


def main():
    terms = load_terms()
    if len(sys.argv) > 1 and sys.argv[1] == "--check":
        target = sys.argv[2] if len(sys.argv) > 2 else "HEAD"
        return report(scan_grep(terms, target))
    commits = []
    for line in sys.stdin.read().splitlines():
        parts = line.split()
        if len(parts) != 4 or parts[1] == ZERO:
            continue
        local_sha, remote_sha = parts[1], parts[3]
        if remote_sha != ZERO and git("cat-file", "-t", remote_sha, check=False).strip():
            rng = git("rev-list", local_sha, f"^{remote_sha}").split()
        else:
            rng = git("rev-list", local_sha, "--not", "--remotes").split()
        commits += [c for c in rng if c not in commits]
    return report(scan_commits(terms, commits))


if __name__ == "__main__":
    sys.exit(main())
