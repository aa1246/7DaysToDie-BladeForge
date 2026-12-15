"""Convert pinned IL-symbol output into a small stock route decision; no game files copied."""
from pathlib import Path
import json,sys
input,output=map(Path,sys.argv[1:])
data=json.loads(input.read_text(encoding="utf-8-sig"))
targets={
'ItemActionDynamic.hitTarget':('ItemActionAttack.Hit',),
'ItemActionAttack.Hit':('DamageSourceEntity..ctor','Entity.DamageEntity'),
'EntityAlive.DamageEntity':('EntityAlive.damageEntityLocal','WorldBase.IsRemote'),
'EntityAlive.damageEntityLocal':('EntityAlive.ProcessDamageResponseLocal',),
'EntityAlive.ProcessDamageResponseLocal':('EntityAlive.ClientKill',),
'EntityAlive.ClientKill':('Entity.SetDead','EntityAlive.AwardKillXPServer'),
'NetPackageDamageEntity.ProcessPackage':('Entity.ProcessDamageResponse',),
'NetPackageRangeCheckDamageEntity.ProcessPackage':('Entity.DamageEntity',)
}
def sig(t):return t['type']+'.'+t['method']
rows={}
for key,need in targets.items():
    found=[]
    for t in data['methods']:
        if sig(t)!=key:continue
        got={sig(c) for c in t['calls']}
        found.append({'sha256':t['ilSha256'],'parameters':t['parameters'],
            'required_calls_found':dict((x,x in got) for x in need),
            'danger_edges':[c for c in t['calls'] if any(s in c['method'] for s in
                      ('Buff','Remote','IsServer','SendRange','DamageEntity','ClientKill','PartyShare'))]})
    rows[key]=found
passed=all(any(all(x['required_calls_found'].values()) for x in group) for group in rows.values())
output.write_text(json.dumps({'static_edges_confirmed':passed, 'native_runtime':False,'production_hook_registered':False,
    'summary':'Static call edges do not prove source object identity or alive-to-dead at runtime.',
    'methods':rows},indent=2)+'\n',encoding='utf-8')
if not passed:
    raise SystemExit('One or more expected original method relationships differ; see route evidence')
