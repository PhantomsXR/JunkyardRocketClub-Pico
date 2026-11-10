"""Explicit, review-first provisioning. Production always starts closed; no Unity builds."""
import argparse
from datetime import datetime, timedelta, timezone
import hashlib
import json
import re
from pathlib import Path
from ugs_api import PROJECT, admin, save_admin, request
ROOT=Path(__file__).resolve().parents[3]
DATA=ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Resources'
ENVIRONMENTS={'development':'0ee7403f-c8a5-4fd7-8d68-c8fd76078c76','production':'5230607f-f508-4795-9975-6d413d37cfb4'}

def configuration(environment='development', now=None):
    if environment not in ENVIRONMENTS:raise ValueError('Unknown environment')
    now=now or datetime.now(timezone.utc)
    if now.tzinfo is None:raise ValueError('A timezone-aware date is required')
    now=now.astimezone(timezone.utc)
    monday=(now-timedelta(days=now.weekday())).replace(hour=0,minute=0,second=0,microsecond=0);ends=monday+timedelta(days=7)
    pool=['B01','B02','N01','F01','F02','P01','P02','R01']
    parts=[p for p in json.loads((DATA/'HeightParts.json').read_text())['parts'] if p['id'] in pool]
    reference=json.loads((ROOT/'Design/LeaderboardV24/Validation/inputs.json').read_text())[0]
    reference['name']='小瓶，向上';reference['gasId']='air';reference['preparedPressure']=48
    sha=lambda path:hashlib.sha256(path.read_bytes()).hexdigest()
    source=(ROOT/'JunkyardRocketClub/Assets/JunkyardRocketClub/Runtime/Core/FlightReport.cs').read_text()
    physics=int(re.search(r'CurrentPhysicsVersion\s*=\s*(\d+)',source).group(1))
    unity=next(line.split(': ',1)[1] for line in (ROOT/'JunkyardRocketClub/ProjectSettings/ProjectVersion.txt').read_text().splitlines() if line.startswith('m_EditorVersion: '))
    revision=f'HeightWorkshop-{unity}-p{physics}-fixed72-v1'
    world_hash=None
    if environment=='production':
        world_file=ROOT/'Design/LeaderboardV27/world.json'
        if world_file.exists():world_hash=json.loads(world_file.read_text())['contentHash']
        revision+=':world:'+(world_hash or 'NOT_EXPORTED')
    version='v2' if environment=='production' else 'v1'
    def challenge(weekly):
        identity=f'jrc-height-p{physics}-'+version+'-'+(monday.strftime('%Y%m%d') if weekly else 'all')
        return dict(id=identity,leaderboardId=identity,title='小瓶，大野心' if weekly else '一直，向上',summary='相同材料，相同预算。\n你的设计能再高一点吗？',materialPool='标准单瓶材料池',materials='330 / 500ml 瓶、纸杯头、纸板尾翼、细 / 标准喷嘴、普通胶带',budget=60,maximumPressure=48,gasDescription='空气 / 氮气',liquidDescription='水',rulesVersion=f'p{physics}-standard-'+version,allowedParts=pool,endsUtc=ends.isoformat() if weekly else '2099-01-01T00:00:00Z',referenceDesign=reference)
    return dict(environmentId=ENVIRONMENTS[environment],publicEnabled=environment=='development',verificationEnabled=environment=='development',physicsVersion=physics,budget=60,maximumPressure=48,parts=parts,catalogHash=sha(DATA/'HeightParts.json'),rulesHash=sha(DATA/'HeightCareerRules.json'),environmentHash=revision,worldHash=world_hash,weekly=challenge(True),allTime=challenge(False))

def policy():
    return {'statements':[
        {'Sid':'jrc-deny-player-all-score-writes','Action':['Write'],'Effect':'Deny','Principal':'Player','Resource':'urn:ugs:leaderboards:/**','Version':'1.0.0'},
        {'Sid':'jrc-deny-player-verification','Action':['*'],'Effect':'Deny','Principal':'Player','Resource':'urn:ugs:cloud-code:/v1/projects/*/scripts/HeightVerification','Version':'1.0.0'}]}

def plan(environment):
    config=configuration(environment)
    return dict(projectId=PROJECT,environment=environment,environmentId=ENVIRONMENTS[environment],cloudMutation=False,configuration=config,
        scripts=[dict(name=name,sha256=hashlib.sha256((ROOT/f'Backend/leaderboards/cloud-code/{name}.js').read_bytes()).hexdigest()) for name in ('HeightRankings','HeightVerification')],
        indexes=['status','queue'],resourcePolicy=policy(),
        blockers=(['server_artifact_not_built','target_cpu_parity_not_validated','hosting_and_budget_not_approved','production_credentials_not_provisioned']+([] if config['worldHash'] else ['world_snapshot_not_exported'])) if environment=='production' else [],
        notes=['No credential read or network call during planning','Production remains closed even after provisioning','Rotation must use a separate config-only operation; never rerun provisioning against an open environment'])

def apply(environment,confirmation):
    target=ENVIRONMENTS[environment]
    if environment=='production' and confirmation!=PROJECT+'/'+target:raise ValueError('Explicit project/environment confirmation required')
    desired=configuration(environment)
    if environment=='production' and not desired['worldHash']:raise ValueError('Export and review the verification world first')
    def call(method,url,body=None,okay=(200,201,204)):
        status,value=request(method,url,body,environment_name=environment)
        if status not in okay:raise RuntimeError(f'UGS {method} failed with HTTP {status}')
        return value
    # Refuse to overwrite active production rules: this command is provisioning, not rotation.
    rules_url=save_admin('/custom/jrc_height_rules/items',environment=target)
    if environment=='production':
        status,current=request('GET',rules_url,environment_name=environment)
        if status==200 and any(item.get('value',{}).get('publicEnabled') or item.get('value',{}).get('verificationEnabled') for item in current.get('results',[]) if item.get('key')=='active'):
            raise ValueError('Production is open; provisioning cannot overwrite live configuration')
        if status not in (200,404):raise RuntimeError(f'Production preflight HTTP {status}')
    # Deny direct player writes BEFORE creating boards or publishing endpoints.
    url=admin('access','/resource-policy',environment=target)
    current=call('GET',url,okay=(200,)) or {}
    managed={s['Sid'] for s in policy()['statements']}
    # Preserve unrelated policy statements instead of replacing the project's protections.
    combined=[s for s in current.get('statements',[]) if s.get('Sid') not in managed]+policy()['statements']
    call('PATCH',url,{'statements':combined})
    for key in ('weekly','allTime'):
        board=desired[key];url=admin('leaderboards','/leaderboards',environment=target)
        status,_=request('GET',url+'/'+board['leaderboardId'],environment_name=environment)
        if status==404:call('POST',url,dict(id=board['leaderboardId'],name='Weekly Height' if key=='weekly' else 'All Time Height',sortOrder='desc',updateType='keepBest'))
        elif status!=200:raise RuntimeError(f'Board preflight HTTP {status}')
    for key in ('status','queue'):
        call('POST',save_admin('/indexes/custom/private',environment=target),{'indexConfig':{'fields':[{'key':key,'asc':True}]}},okay=(200,201,409))
    gates=call('GET',save_admin('/custom/jrc_ticket_gates/private/items',environment=target),okay=(200,))
    existing={item['key'] for item in gates['results']}
    for digit in '0123456789abcdef':
        if 'gate_'+digit not in existing:call('POST',save_admin('/custom/jrc_ticket_gates/private/items',environment=target),{'key':'gate_'+digit,'value':{'until':0}})
    # Configuration is closed in production, and written before endpoint publication.
    call('POST',rules_url,{'key':'active','value':desired})
    for name in ('HeightRankings','HeightVerification'):
        url=admin('cloud-code','/scripts/'+name,environment=target)
        status,_=request('GET',url,environment_name=environment)
        payload={'code':(ROOT/f'Backend/leaderboards/cloud-code/{name}.js').read_text(),'params':[{'name':'op','type':'STRING','required':True},{'name':'payload','type':'STRING','required':True}]}
        if status==404:call('POST',admin('cloud-code','/scripts',environment=target),dict(name=name,type='API',language='JS',**payload))
        elif status==200:call('PATCH',url,payload)
        else:raise RuntimeError(f'Script preflight HTTP {status}')
        publish_status,response=request('POST',url+'/publish',environment_name=environment)
        if publish_status not in (200,201,204) and (response or {}).get('code')!=9018:raise RuntimeError(f'Publish HTTP {publish_status}')
    (ROOT/f'Backend/leaderboards/{environment}.json').write_text(json.dumps(desired,ensure_ascii=False,indent=2)+'\n')
    print('Provisioned '+environment+'; publicEnabled='+str(desired['publicEnabled'])+'; verificationEnabled='+str(desired['verificationEnabled']))

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--environment',choices=ENVIRONMENTS,default='development')
    parser.add_argument('--apply',action='store_true',help='Explicitly mutate cloud resources; default is offline review only')
    parser.add_argument('--confirm-production',default='')
    parser.add_argument('--output',type=Path)
    args=parser.parse_args()
    if args.apply:apply(args.environment,args.confirm_production)
    else:
        review=plan(args.environment);payload=json.dumps(review,ensure_ascii=False,indent=2)+'\n'
        if args.output:args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(payload);print('Offline plan saved: '+str(args.output))
        else:print(payload)
if __name__=='__main__':main()
