import subprocess,json,hashlib,re,sys
from pathlib import Path
from collections import Counter

base=Path(__file__).resolve().parents[1]
db=base.parent/'ServerReference/HokmbazServer/Data/Setup.db'
def sha(data):
    return hashlib.sha256(data).hexdigest().upper()

def read():
    before=sha(db.read_bytes())
    raw=subprocess.check_output(['pwsh','-NoProfile','-File',str(base/'Tools/Read.ps1')]).decode()
    if sha(db.read_bytes())!=before:
        raise ValueError('Database changed during read')
    for line in raw.split('\n'):
        if not line.strip(): continue
        table,hashes,record=line.split('\t',2)
        d=json.loads(record)
        for k,h in json.loads(hashes).items():
            if sha(d[k].encode())!=h: raise ValueError((table,k))
        yield table,d

folders={'Entity':'Entities','MatchConfig':'Matchmaking','LiveScripts':'LiveScripts',
         'StoreProductConfig':'Market/Products','GlobalConfig':'Global',
         'SegmentConfig':'Segments','ResourceConfig':'Resources',
         'LeaderboardConfig':'Leaderboards','VersionConfig':'Versions','BuildSystem':'Builds'}
globals_cs={'StoreManager.PaymentCode','Entity.GlobalCode','RuntimeEvents.UserActivity',
            'Script.SchedulerManager','FriendCode','ClanCode'}

def export():
    files={}
    ignored=[]
    rows=[]
    def put(path,value):
        if path.casefold() in seen or any(not re.fullmatch(r'[\w. -]+',x) or x.endswith(('.', ' ')) for x in path.split('/')):
            raise ValueError(path)
        seen.add(path.casefold())
        files[path]=(value if isinstance(value,str) else json.dumps(value,ensure_ascii=False,indent=2)+'\n').encode()
    seen=set()
    counts=Counter()
    for t,d in read():
        counts[t]+=1
        oid=d['_id']['$oid']
        name=d.get('name') or d.get('Name') or d.get('Key') or d.get('ProductId') or oid
        folder=folders[t]
        if t=='Entity': folder+='/'+d['group']
        if t=='BuildSystem': name=oid
        if name=='StoreManager.PaymentCode': folder='Market'
        stem=folder+'/'+name
        if t=='Entity':
            stem+='/'+name
            put(stem+'.schema.json',d.pop('properties'))
        row=dict(collection=t,id=oid,path=stem+'.json')
        for k in list(d):
            if k.lower() in ('codescript','script','signaturecode') or (t=='GlobalConfig' and k=='Value' and name in globals_cs):
                code=d[k]
                row.update(field=k,state='null' if code is None else 'empty' if not code else 'source')
                if code:
                    path=stem+'.cs'
                    put(path,code)
                    row.update(source=path,sha256=sha(files[path]))
                    d[k]={'$source':path}
                    if re.search(r'(?i)(secret|apikey|merchantid|password|token)\s*=\s*"[^"]+"',code) or name=='StoreManager.PaymentCode':
                        ignored.append('/'+path)
            elif isinstance(d[k],str) and re.search(r'\b(using System|public class|private static|return .*;)',d[k]):
                raise ValueError((t,name,k))
        if t=='GlobalConfig' and 'field' not in row:
            d['Value']={'$excluded':True}
        if t=='BuildSystem':
            for key in d:
                if key.endswith('Setup'):
                    d[key]={'Active':(d[key] or {}).get('Active'),'$excluded':True}
        if t=='VersionConfig': d['SignitectureCodes']={'$excluded':True}
        put(stem+'.json',d)
        rows.append(row)
    put('Manifest.json',dict(databaseSHA256=sha(db.read_bytes()),counts=counts,records=sorted(rows,key=lambda r:r['path'])))
    put('.gitignore','\n'.join(sorted(ignored)+['__pycache__/'])+'\n')
    put('.gitattributes','*.cs -text\n*.json -text\n')
    return files

if __name__=='__main__':
    import argparse
    parser=argparse.ArgumentParser()
    parser.add_argument('--out',type=Path,help='New sibling directory only. Default compares current workspace.')
    args=parser.parse_args()
    files=export()
    target=base
    if args.out:
        target=args.out.resolve()
        if target.parent!=base.parent: parser.error('Choose a new directory at repository root')
        target.mkdir()
        for p,b in files.items():
            f=target/p
            f.parent.mkdir(parents=True,exist_ok=True)
            f.write_bytes(b)
    changes=[p for p,b in files.items() if not (target/p).is_file() or (target/p).read_bytes()!=b]
    changes+=['extra '+f.relative_to(target).as_posix() for f in target.rglob('*') if f.suffix in ('.cs','.json') and f.relative_to(target).as_posix() not in files]
    print(len(files),'files,',sum(p.endswith('.cs') for p in files),'scripts,',len(changes),'differences')
    for p in changes: print(p)
    sys.exit(bool(changes))
