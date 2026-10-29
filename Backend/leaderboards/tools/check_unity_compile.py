"""Read the latest Unity script compilation only; never expose editor launch arguments."""
import json
from pathlib import Path
root=Path(__file__).resolve().parents[3]
project=root/'JunkyardRocketClub'
log=(project/'Logs/RankingUIEditor.log').read_text()
latest=log[log.rfind('[ScriptCompilation] Requested script compilation'):]
files=list((project/'Assets/JunkyardRocketClub').rglob('*.cs'))
report={
 'latest_compilation_clean':'Tundra build success' in latest and 'error CS' not in latest,
 'runtime_dll_current_for_runtime_sources':(project/'Library/ScriptAssemblies/Assembly-CSharp.dll').stat().st_mtime>=max(p.stat().st_mtime for p in files if 'Editor' not in p.parts),
 'editor_dll_current_for_editor_sources':(project/'Library/ScriptAssemblies/Assembly-CSharp-Editor.dll').stat().st_mtime>=max(p.stat().st_mtime for p in files if 'Editor' in p.parts),
 'errors':[line for line in latest.splitlines() if 'error CS' in line],
 'success':[line for line in latest.splitlines() if 'Tundra build success' in line or 'successfully reloaded assembly' in line]
}
(root/'Design/LeaderboardV26/compilation.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report,indent=2))
