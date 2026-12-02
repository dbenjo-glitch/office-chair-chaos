#!/usr/bin/env bash
# Compile-check every C# script in the project WITHOUT Unity (uses Unity's bundled Roslyn).
# Usage: bash Tools/compile_check.sh      -> prints errors (runtime + editor assemblies), exit 1 on errors.
set -u
P="/c/Users/David/Office Chair Chaos"
E="/c/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Data"
DOTNET="$E/NetCoreRuntime/dotnet.exe"
CSC="$E/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"
DAG="$P/Library/Bee/artifacts/2000b0aE.dag"
T=$(mktemp -d)
cd "$P"
# runtime assembly: every .cs under Assets that is not inside an Editor folder
find Assets -name "*.cs" ! -path "*/Editor/*" | sed 's/.*/"&"/' > "$T/src_rt.txt"
find Assets -name "*.cs" -path "*/Editor/*" | sed 's/.*/"&"/' > "$T/src_ed.txt"
grep -v '^"Assets/' "$DAG/Assembly-CSharp.rsp" | grep -v '^-out:\|^-refout:\|^-analyzer:\|^-generatedfilesout\|^-errorlog' > "$T/rt.rsp"
echo "-out:\"$(cygpath -w "$T")\Assembly-CSharp.dll\"" >> "$T/rt.rsp"
echo "-nowarn:CS0414,CS0649,CS0169,CS0618,CS0219,CS0162,CS0067" >> "$T/rt.rsp"
cat "$T/src_rt.txt" >> "$T/rt.rsp"
"$DOTNET" "$CSC" -nologo "@$(cygpath -w "$T/rt.rsp")" 2>&1 | grep -E "error|warning CS8" | grep -v "^$" > "$T/rt.log"
RT=$(grep -c " error " "$T/rt.log")
grep -v '^"Assets/' "$DAG/Assembly-CSharp-Editor.rsp" | grep -v '^-out:\|^-refout:\|^-analyzer:\|^-generatedfilesout\|^-errorlog' | grep -v 'Assembly-CSharp.dll"$\|Assembly-CSharp.ref.dll"$' > "$T/ed.rsp"
echo "-r:\"$(cygpath -w "$T")\Assembly-CSharp.dll\"" >> "$T/ed.rsp"
echo "-out:\"$(cygpath -w "$T")\Assembly-CSharp-Editor.dll\"" >> "$T/ed.rsp"
echo "-nowarn:CS0414,CS0649,CS0169,CS0618,CS0219,CS0162,CS0067" >> "$T/ed.rsp"
cat "$T/src_ed.txt" >> "$T/ed.rsp"
ED=0
if [ "$RT" = "0" ]; then
  "$DOTNET" "$CSC" -nologo "@$(cygpath -w "$T/ed.rsp")" 2>&1 | grep -E " error " > "$T/ed.log"; ED=$(grep -c " error " "$T/ed.log")
fi
echo "== runtime errors: $RT"; grep " error " "$T/rt.log" | head -60
[ "$RT" = "0" ] && { echo "== editor errors: $ED"; head -60 "$T/ed.log"; } || echo "== editor assembly not checked (fix runtime errors first)"
rm -rf "$T"
[ "$RT" = "0" ] && [ "$ED" = "0" ] && { echo "COMPILE OK"; exit 0; } || exit 1
