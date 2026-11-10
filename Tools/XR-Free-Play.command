#!/bin/zsh
set -euo pipefail
task_root="$(cd -- "$(dirname -- "$0")/.." && pwd)"
python3 - "$task_root/JunkyardRocketClub" <<'PY'
import json, pathlib, subprocess, sys, time, uuid
project=pathlib.Path(sys.argv[1])
request=project/'Library/XRHologramRequest.json'
request.parent.mkdir(parents=True,exist_ok=True)
for _ in range(20):
    if not request.exists(): break
    time.sleep(.25)
else: raise SystemExit('Unity 正在处理其他命令，请稍后再试。')
job_id='free-play-'+uuid.uuid4().hex
request.write_text(json.dumps({'id':job_id,'command':'play-free'}))
for _ in range(30):
    if not request.exists(): break
    time.sleep(.1)
if request.exists():
    version=next(line.split(': ',1)[1] for line in (project/'ProjectSettings/ProjectVersion.txt').read_text().splitlines() if line.startswith('m_EditorVersion: '))
    app=pathlib.Path('/Applications/Unity/Hub/Editor')/version/'Unity.app'
    if not app.exists(): raise SystemExit('请先在 Unity Hub 打开本项目，再次运行此入口。')
    subprocess.run(['open','-a',str(app),'--args','-projectPath',str(project)],check=True)
print('已发送自由交互启动请求。Unity 菜单：Junkyard Rocket Club → XR 自由交互 → 打开启动入口。')
PY
