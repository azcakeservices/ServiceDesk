"""Run on a disposable, seeded local instance only."""
import requests, uuid, concurrent.futures
base='http://localhost:5080/api/'
def api(user,path,data=None,status=200,files=None):
    r=requests.request('POST' if data else 'GET',base+path,headers={'X-Demo-User':str(user)},data=data,files=files,timeout=10)
    assert r.status_code==status,(user,path,r.status_code,r.text[:200])
    return r.json() if status==200 and not path.startswith('files/') else r.content
form=dict(cmd='create',key=str(uuid.uuid4()),title='Printer işləmir',text='Printerin kağızı ilişib',category='Digər',priority=2)
n=api(2,'tickets',form)['id']
assert api(2,'tickets',form)['id']==n
path=f'tickets/{n}'
for uid in (5,7,8,9,10):api(uid,path,status=404)
assert api(6,path)['t']['team']=='IT'
def act(uid,cmd,text='',status=200,files=None,**extra):
    v=api(uid,path)['t']['version']
    return api(uid,'tickets',dict(cmd=cmd,id=n,version=v,text=text,**extra),status,files)
def take(uid):
    return requests.post(base+'tickets',headers={'X-Demo-User':str(uid)},data=dict(id=n,version=0,cmd='take'),timeout=10).status_code
with concurrent.futures.ThreadPoolExecutor() as pool:
    codes=sorted(pool.map(take,[3,4]))
    assert codes==[200,409],codes
a=api(2,path)['t']['agent']
act(a,'start')
act(a,'note','private',files={'file':('sample.pdf',b'%PDF-1.4 sample')})
f=api(a,path)['history'][-1]['files'][0]['id']
for uid in (2,6):
    assert all(e['action']!='note' for e in api(uid,path)['history'])
    api(uid,f'files/{f}',status=404)
assert api(a,f'files/{f}').startswith(b'%PDF')
assert api(a,path)['t']['answer']==None
act(a,'ask','Nömrəni göndərin')
act(2,'reply','123')
act(a,'solve','Hazırdır')
act(2,'return','Yenə işləmir')
act(a,'solve','Yenidən yoxlayın')
act(2,'close')
act(a,'reply','ok',400)
assert api(2,path)['t']['state']==5
for i in range(1,13):api(i,'home')
print('PASS routing, idempotency, scopes, concurrent claim, private files, lifecycle, profiles')
