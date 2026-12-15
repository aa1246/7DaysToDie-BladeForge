"""Summarize locally supplied, separately verified stock data; no game files in the report."""
from collections import Counter
from pathlib import Path
import hashlib,json,re,sys
from xml.etree import ElementTree as XML

def audit(cfg):
    names=['items.xml','progression.xml','entityclasses.xml','loot.xml']
    docs={}
    sha={}
    for n in names:
        b=(cfg/n).read_bytes()
        sha[n]=hashlib.sha256(b).hexdigest()
        docs[n]=XML.fromstring(b)
    items={e.get('name'):e for e in docs['items.xml'].findall('item') if e.get('name')}
    ids=sorted(k for k in items if re.fullmatch(r'(food|resource)?(RottingFlesh|RottenFlesh|AnimalFat|Leather)',k,re.I))
    material_counts={k:sum(n==k for n in ids) for k in ('foodRottingFlesh','resourceAnimalFat','resourceLeather')}
    if not items or len(ids)<3:
        raise ValueError('Stock items unavailable or incomplete')
    series=[e for e in docs['progression.xml'].iter() if e.get('name','').lower().startswith(('perkbooks','perkarchery','perkbarbrawling','perkneedle','perkfireman','perkheist','perkconsumables','perkperkbooks'))]
    if not series:
        series=[e for e in docs['progression.xml'].iter() if e.tag in ('book','book_series','perk_book','book_perk')][:60]
    samples=[]
    for k,e in sorted(items.items()):
        if not re.search(r'^(book(archery|barbrawl|batterup|urban|greatheist|automatic|night|shotgun|fireman|needle|perk|hunter|pistol|ranger|artof)|perkbook)',k,re.I):
            continue
        samples.append({'item':k,'extends':next((v.get('value') for v in e.findall('property') if v.get('name')=='Extends'),None),
                        'actions':[{'class':v.get('value'),'slot':z.get('name')} for z in e.findall('property') for v in z.findall('property') if v.get('name')=='Class'],
                        'events':sorted({(x.get('trigger',''),x.get('action','')) for x in e.iter('triggered_effect')} )[:10]})
        if len(samples)>=18: break
    kinds=[]
    for e in docs['entityclasses.xml'].findall('entity_class'):
        hp=[(d.get('event',''),d.get('name','')) for d in e.findall('drop') if d.get('event','').lower() in ('harvest','butcher')]
        relevant=[p.get('name') for p in e.findall('property') if re.search(r'Harvest|Corpse|Death|Butcher|Loot',p.get('name',''),re.I)]
        if hp or relevant:
            kinds.append({'class':e.get('name'),'events':sorted(set(hp))[:8],'properties':sorted(set(relevant))[:12]})
    l=docs['loot.xml']
    entries=Counter(e.get('name') for e in l.iter('item') if e.get('name') in ids)
    return {'game':'PC V3.5.0','mode':'metadata only; no game process started','xml_sha256':sha,
            'exact_material_items':ids,'suggested_ids_found':material_counts,
            'native_book_samples':samples,'progression_ids':sorted({e.get('name','') for e in series if e.get('name')})[:48],
            'harvest_classes_count':len(kinds),'harvest_examples':kinds[:24],'material_loot_reference_counts':dict(entries),
            'runtime_confirmed':False,'safe_to_grant_in_stock_inventory':False}

if __name__=='__main__':
    config,out=map(Path,sys.argv[1:])
    data=audit(config)
    out.write_text(json.dumps(data,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    print('Recorded stock config identifiers and signatures, not stock data files.')
