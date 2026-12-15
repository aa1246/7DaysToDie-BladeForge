import contextlib, sqlite3, tempfile, threading
from pathlib import Path
schema=(Path(__file__).resolve().parents[1]/'host_ledger.sql').read_text()
SAVE,CORPSE,OTHER='01'*16,'02'*16,'03'*16
stage="INSERT INTO corpse_claim(save_id,corpse_id,recipient,origin,meat,fat,leather) VALUES(?,?,?,?,?,?,?) ON CONFLICT(save_id,corpse_id) DO NOTHING"
def reject(db,sql,values=()):
 try: db.execute(sql,values)
 except sqlite3.IntegrityError: return
 assert False,sql
with tempfile.TemporaryDirectory() as d:
 p,q=Path(d)/'world.db',Path(d)/'mailbox.db'
 def host():
  db=sqlite3.connect(p,isolation_level=None,timeout=8);db.executescript(schema);return db
 payload=(SAVE,CORPSE,'player-A',1,2,4,10)
 with contextlib.closing(host()) as db:
  db.execute('BEGIN IMMEDIATE')
  db.execute('INSERT INTO corpse_identity VALUES(?,?)',(SAVE,CORPSE))
  for alias in ('persisted-death-incarnation','persisted-corpse-object'):
   db.execute('INSERT INTO corpse_alias VALUES(?,?,?)',(SAVE,alias,CORPSE))
  db.commit()
  assert db.execute('SELECT count(DISTINCT corpse_id) FROM corpse_alias').fetchone()==(1,)
  db.execute('INSERT INTO corpse_identity VALUES(?,?)',(SAVE,OTHER))
  reject(db,'UPDATE corpse_alias SET corpse_id=?',(OTHER,))
  assert db.execute(stage,payload).rowcount==1
  assert db.execute(stage,(SAVE,CORPSE,'player-B',2,1,1,1)).rowcount==0
  reject(db,'UPDATE corpse_claim SET meat=9')
  reject(db,stage,(SAVE,OTHER,'player-A',1,1,1,11))
  reject(db,stage,('04'*16,CORPSE,'player-A',1,1,1,1))
 start=threading.Barrier(2);results=[]
 def race(player):
  with contextlib.closing(host()) as db:
   start.wait(timeout=10)
   results.append(db.execute(stage,(SAVE,OTHER,player,2,1,5,7)).rowcount)
 threads=[threading.Thread(target=race,args=(p,)) for p in ('A','B')]
 for t in threads:t.start()
 for t in threads:t.join()
 assert sorted(results)==[0,1]
 def mock_receive(commit):
  with contextlib.closing(sqlite3.connect(q,isolation_level=None)) as db:
   db.executescript('PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;'
   'CREATE TABLE IF NOT EXISTS receipt(id TEXT PRIMARY KEY, recipient TEXT, meat INT, fat INT, leather INT);'
   'CREATE TABLE IF NOT EXISTS quantity(recipient TEXT PRIMARY KEY, meat INT, fat INT, leather INT);')
   receipt='MaryBladeForge:CorpseBonus:v1:'+SAVE+':'+CORPSE
   db.execute('BEGIN IMMEDIATE')
   applied=db.execute('INSERT INTO receipt VALUES(?,?,?,?,?) ON CONFLICT(id) DO NOTHING',(receipt,'player-A',2,4,10)).rowcount
   if applied:
    db.execute('INSERT INTO quantity VALUES(?,?,?,?) ON CONFLICT(recipient) DO UPDATE SET meat=meat+excluded.meat,fat=fat+excluded.fat,leather=leather+excluded.leather',('player-A',2,4,10))
   else:
    assert db.execute('SELECT recipient,meat,fat,leather FROM receipt WHERE id=?',(receipt,)).fetchone()==('player-A',2,4,10)
   if commit:db.commit()
   else:db.rollback()
   return bool(applied) and commit
 assert not mock_receive(False)
 with contextlib.closing(sqlite3.connect(q)) as db:
  assert db.execute('SELECT count(*) FROM quantity').fetchone()==(0,)
  assert db.execute('SELECT count(*) FROM receipt').fetchone()==(0,)
 assert mock_receive(True)
 with contextlib.closing(host()) as db:
  assert db.execute('SELECT granted,meat,fat,leather,recipient FROM corpse_claim WHERE corpse_id=?',(CORPSE,)).fetchone()==(0,2,4,10,'player-A')
  assert not mock_receive(True) # crash after grant, before ACK; retry is idempotent
  assert db.execute('UPDATE corpse_claim SET granted=1 WHERE corpse_id=? AND granted=0',(CORPSE,)).rowcount==1
 with contextlib.closing(host()) as db:
  assert db.execute('SELECT granted FROM corpse_claim WHERE corpse_id=?',(CORPSE,)).fetchone()==(1,)
  assert db.execute(stage,(SAVE,CORPSE,'player-C',2,10,10,10)).rowcount==0
  reject(db,'UPDATE corpse_claim SET granted=0')
 with contextlib.closing(sqlite3.connect(q)) as db:
  assert db.execute('SELECT meat,fat,leather FROM quantity WHERE recipient=?',('player-A',)).fetchone()==(2,4,10)
print('SQLite alias, restart, race, rollback, immutable claims and exactly-once mock receipt checks passed.')
