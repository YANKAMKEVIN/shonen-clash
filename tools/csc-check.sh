#!/bin/bash
# Compile rapide des assemblies du projet avec Roslyn, sans lancer Unity (8 Go de RAM : un seul éditeur à la fois).
# Réutilise les fichiers de réponse (.rsp) générés par Unity (références + defines) en remplaçant la liste des sources
# par l'état actuel des dossiers. Compile la chaîne Core -> Game -> Editor jusqu'à l'assembly demandé.
# Usage : tools/csc-check.sh [Core|Game|Editor] [chemin-du-projet]     (défaut : Editor = tout)
set -u
TARGET=${1:-Editor}
PROJ=${2:-$(cd "$(dirname "$0")/.." && pwd)}
MAIN=$HOME/dev/shonen-clash                   # projet principal (seul à posséder Library/)
DOTNET=/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet
CSC=$(ls /Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll | head -1)
DAG=$(ls -td "$MAIN"/Library/Bee/artifacts/*E.dag | head -1)
OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT
case $TARGET in Core) CHAIN="Core";; Game) CHAIN="Core Game";; Editor) CHAIN="Core Game Editor";; *) echo "assembly inconnu"; exit 2;; esac
cd "$PROJ"
for ASM in $CHAIN; do
  RSP="$DAG/ShonenClash.$ASM.rsp"
  [ -f "$RSP" ] || { echo "rsp introuvable : $RSP"; exit 2; }
  SRC=Assets/ShonenClash/$ASM
  {
    grep -v -e '^"Assets/' -e '^Assets/' -e '^-out:' -e '^-refout:' -e '^-analyzer:' -e '^/additionalfile:' -e '^/debug' -e 'ShonenClash\.[A-Za-z]*\.ref\.dll' "$RSP" \
     | sed -e "s#-r:\"Library/#-r:\"$MAIN/Library/#" \
           -e "s#-r:\"$MAIN/Library/Bee/artifacts/[^/]*/\([^\"]*\)\.ref\.dll\"#-r:\"$MAIN/Library/ScriptAssemblies/\1.dll\"#"
    for DEP in $CHAIN; do [ "$DEP" = "$ASM" ] && break; echo "-r:\"$OUT/ShonenClash.$DEP.dll\""; done
    echo "-out:\"$OUT/ShonenClash.$ASM.dll\""
    find "$SRC" -name '*.cs' | sed 's/.*/"&"/'
  } > "$OUT/$ASM.rsp"
  "$DOTNET" "$CSC" @"$OUT/$ASM.rsp" 2>&1 | grep -v "^$" | grep -v "warning CS"
  RC=${PIPESTATUS[0]}
  if [ $RC -eq 0 ]; then echo "OK : ShonenClash.$ASM compile ($(find "$SRC" -name '*.cs' | wc -l | tr -d ' ') fichiers)"
  else echo "ÉCHEC : ShonenClash.$ASM (code $RC)"; exit $RC; fi
done
