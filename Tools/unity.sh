#!/usr/bin/env bash
# Unity-Batchmode-Helfer. Nutzung: Tools/unity.sh setup|edit|play|build|all
# Bricht beim ersten Fehler ab und zeigt Compilerfehler bzw. fehlgeschlagene Tests.
set -u
U="/c/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Unity.exe"
P="$(cd "$(dirname "$0")/.." && pwd -W)"
cd "$P"
run() { "$U" -batchmode "$@" -projectPath "$P" > /dev/null 2>&1; }
fail() { grep -hE "error CS|Exception:|InvalidOperation" Logs/$1.log | grep -v "^Importing" | sort -u | head -10; exit 1; }
report() {
  python -I - "$1" <<'PY'
import re, sys
x = open(f"TestResults/{sys.argv[1]}.xml", encoding="utf-8").read()
print(sys.argv[1], re.search(r'total="\d+" passed="\d+" failed="\d+"', x).group(0))
for m in re.finditer(r'<test-case[^>]*name="([^"]+)"[^>]*result="Failed".*?<message><!\[CDATA\[(.*?)\]\]>', x, re.S):
    print("  FAIL", m.group(1), "::", m.group(2)[:300].replace("\n", " "))
    bad = True
sys.exit(1 if 'failed="0"' not in re.search(r'<test-run[^>]*>', x).group(0) else 0)
PY
}
step() {
  case "$1" in
    setup) run -nographics -quit -executeMethod Gruenderzeit.EditorTools.ProjectSetup.Run -logFile Logs/setup.log || fail setup; echo "setup ok" ;;
    edit)  run -nographics -runTests -testPlatform EditMode -testResults "$P/TestResults/editmode.xml" -logFile Logs/edit.log; report editmode || exit 1 ;;
    play)  run -runTests -testPlatform PlayMode -testResults "$P/TestResults/playmode.xml" -logFile Logs/play.log; report playmode || exit 1 ;;
    build) rm -rf Builds; run -nographics -quit -executeMethod Gruenderzeit.EditorTools.BuildScript.BuildWindows -logFile Logs/build.log || fail build; echo "build ok" ;;
  esac
}
if [ "$1" = all ]; then for s in setup edit play build; do step $s || exit 1; done; else for s in "$@"; do step $s || exit 1; done; fi
