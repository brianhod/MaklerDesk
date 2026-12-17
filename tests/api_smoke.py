"""Non-destructive login checks; v2 write tests insert DEMO records into a disposable database.
Run with Python 3 against the Development application and dedicated test database only.
Env: MAKLERDESK_API_BASE (default https://localhost:7180), JWT_READER_SECRET,
JWT_WRITER_SECRET and JWT_SIGNING_KEY (Base64). Trust local TLS certificate first.
The suite never logs tokens, passwords or signing keys.
"""
import base64, hashlib, hmac, json, os, time, urllib.error, urllib.request, uuid
from datetime import date, timedelta

base = os.environ.get("MAKLERDESK_API_BASE", "https://localhost:7180").rstrip("/")
reader_secret = os.environ["JWT_READER_SECRET"]
writer_secret = os.environ["JWT_WRITER_SECRET"]
key = base64.b64decode(os.environ["JWT_SIGNING_KEY"], validate=True)
opener=urllib.request.build_opener(urllib.request.ProxyHandler({}))
checks = 0

def call(method,path,expected,body=None,token=None):
    global checks
    headers={"Accept":"application/json"}
    if body is not None: headers["Content-Type"]="application/json"
    if token: headers["Authorization"]="Bearer "+token
    req=urllib.request.Request(base+path,data=None if body is None else json.dumps(body).encode(),headers=headers,method=method)
    try: resp=opener.open(req,timeout=20)
    except urllib.error.HTTPError as e: resp=e
    with resp:
        code=resp.code; raw=resp.read(); response_headers=resp.headers
    allowed=expected if isinstance(expected,tuple) else (expected,)
    if code not in allowed: raise AssertionError(f"{method} {path}: expected {allowed}, got {code}: {raw[:500]!r}")
    checks+=1
    print(f"PASS {method} {path} → {code}",flush=True)
    parsed=json.loads(raw) if raw and "json" in response_headers.get("Content-Type","") else raw
    return parsed,response_headers

def gettoken(client, secret, version=1):
    response,headers=call("POST",f"/api/v{version}/auth/token",200,{"clientId":client,"clientSecret":secret})
    assert "no-store" in headers.get("Cache-Control","") and response["tokenType"]=="Bearer"
    return response["accessToken"]

def b64(data): return base64.urlsafe_b64encode(data).rstrip(b"=").decode()
def claims_token(original, **changes):
    head,payload,_ = original.split(".")
    claims=json.loads(base64.urlsafe_b64decode(payload+"="*(-len(payload)%4)))
    claims.update(changes)
    data=head+"."+b64(json.dumps(claims,separators=(",",":")).encode())
    return data+"."+b64(hmac.new(key,data.encode(),hashlib.sha256).digest())

call("GET","/api/v1/customers",401)
call("GET","/api/v2/customers",401)
call("GET","/api/v1/policies",401,token="not-a-jwt")
call("POST","/api/v1/auth/token",401,{"clientId":"reader","clientSecret":"wrong"})
reader=gettoken("reader",reader_secret)
writer=gettoken("broker",writer_secret,2)
call("GET","/api/v1/customers",401,token=reader.rsplit(".",1)[0]+".invalidsignature")
now=int(time.time())
call("GET","/api/v2/customers",401,token=claims_token(reader,nbf=now-120,exp=now-60))
call("GET","/api/v2/customers",401,token=claims_token(reader,aud="wrong-audience"))
call("GET","/api/v2/customers",401,token=claims_token(reader,iss="wrong-issuer"))
call("GET","/api/v2/customers",401,token=claims_token(reader,nbf=now+120))
call("GET","/api/v2/customers",403,token=claims_token(reader,permission="wrong"))
for endpoint in ["customers","policies","claims","tasks","documents"]:
    a,h=call("GET","/api/v1/"+endpoint,200,token=reader)
    assert isinstance(a,list)
    assert h.get("api-supported-versions"),"Version reporting header missing"
    p,_=call("GET","/api/v2/"+endpoint+"?page=1&pageSize=2",200,token=reader)
    assert isinstance(p["items"],list) and p["pageSize"]==2 and len(p["items"])<=2 and p["total"]>=len(p["items"])
    p2,_=call("GET","/api/v2/"+endpoint+"?page=2&pageSize=2",200,token=reader)
    assert p2["total"]==p["total"] and not set(d["id"] for d in p["items"]) & set(d["id"] for d in p2["items"])
    call("GET","/api/v2/"+endpoint+"/"+str(uuid.uuid4()),404,token=reader)
    far,_=call("GET","/api/v2/"+endpoint+"?page=2147483647&pageSize=100",200,token=reader)
    assert far["items"]==[] and far["total"]==p["total"]
call("GET","/api/v2/customers?pageSize=101",400,token=reader)
call("GET","/api/v2/customers?page=0",400,token=reader)
call("GET","/api/v2/documents?page=0",400,token=reader)
call("GET","/api/v3/customers",(400,404),token=reader)
call("GET","/api/customers",404,token=reader)
data={"number":"API-"+uuid.uuid4().hex[:8],"name":"API Test Kunde","type":"Privatkunde","status":"Aktiv"}
call("POST","/api/v2/customers",403,data,reader)
call("POST","/api/v1/customers",(400,404,405),data,writer)
call("POST","/api/v2/customers",400,{"name":"unvollständig"},writer)
call("POST","/api/v2/customers",400,{**data,"name":""},writer)
customer,h=call("POST","/api/v2/customers",201,data,writer)
assert customer["revision"]==1 and h.get("Location").endswith(customer["id"])
cp="/api/v2/customers/"+customer["id"]
call("GET",cp,200,token=reader)
call("PUT",cp,400,data,writer)
updated,_=call("PUT",cp,200,{**data,"name":"API Test Kunde geändert","revision":1},writer)
assert updated["revision"]==2
call("PUT",cp,409,{**data,"revision":1},writer)
call("PUT",cp,403,{**data,"revision":2},reader)
call("POST","/api/v2/customers",409,data,writer)
call("PUT","/api/v2/customers/"+str(uuid.uuid4()),404,{**data,"revision":1},writer)

today=date.today()
policy_data={"number":"VS-"+uuid.uuid4().hex[:8],"customerId":customer["id"],"insurer":"Demo","product":"Haftpflicht","startDate":today.isoformat()+"T00:00:00","renewalDate":(today+timedelta(days=365)).isoformat()+"T00:00:00","annualPremium":1200,"commissionRate":12.5,"status":"Aktiv"}
policy,_=call("POST","/api/v2/policies",201,policy_data,writer)
assert policy["estimatedCommission"]==150
policy_path="/api/v2/policies/"+policy["id"]
call("PUT",policy_path,200,{**policy_data,"annualPremium":1250,"revision":1},writer)
claim_data={"number":"S-"+uuid.uuid4().hex[:8],"policyId":policy["id"],"title":"API Test Schaden","lossDate":today.isoformat()+"T00:00:00","reportedDate":today.isoformat()+"T00:00:00","estimatedLoss":500,"paidAmount":0,"status":"Gemeldet"}
claim,_=call("POST","/api/v2/claims",201,claim_data,writer)
assert claim["policyId"]==policy["id"]
call("PUT","/api/v2/claims/"+claim["id"],200,{**claim_data,"status":"Reguliert","paidAmount":450,"revision":1},writer)
task_data={"customerId":customer["id"],"title":"API Test Aufgabe","assignee":"Demo","dueDate":today.isoformat()+"T00:00:00","priority":"Normal","status":"Offen"}
task,_=call("POST","/api/v2/tasks",201,task_data,writer)
call("PUT","/api/v2/tasks/"+task["id"],200,{**task_data,"status":"Erledigt","revision":1},writer)

docs,_=call("GET","/api/v1/documents",200,token=reader)
pdf=next(d for d in docs if d["type"]=="PDF")
path=f"/api/v2/documents/{pdf['id']}/versions/{pdf['version']}/download"
call("GET",path,401)
file,_=call("GET",path,200,token=reader); assert file.startswith(b"%PDF-")
call("GET",f"/download/{pdf['id']}/{pdf['version']}",404)
link=f"/api/v2/documents/{pdf['id']}/association"
assoc={"customerId":customer["id"],"policyId":policy["id"],"claimId":claim["id"]}
call("PUT",link,403,assoc,reader)
call("PUT",link,204,assoc,writer)
call("PUT",link,400,{**assoc,"customerId":str(uuid.uuid4())},writer)
call("PUT","/api/v2/documents/"+str(uuid.uuid4())+"/association",404,assoc,writer)
# Verify initial UI route delivery. Interactive Syncfusion behavior needs a browser and license.
for route in ["/","/customers","/policies","/claims","/tasks","/documents","/new",
              "/customers/"+customer["id"],"/policies/"+policy["id"],
              "/claims/"+claim["id"],"/tasks/"+task["id"],"/document/"+pdf["id"],
              "/workspace/pdf","/workspace/word","/workspace/excel"]:
    raw,headers=call("GET",route,200)
    assert b"blazor.web.js" in raw and "text/html" in headers.get("Content-Type","")
# Three token requests occurred above. Exhaust the 12/minute limiter, then expect 429.
for _ in range(9):
    call("POST","/api/v1/auth/token",401,{"clientId":"reader","clientSecret":"wrong"})
call("POST","/api/v1/auth/token",429,{"clientId":"reader","clientSecret":"wrong"})
print(f"All {checks} HTTP API/UI route checks passed. Test records were left in the dedicated demo database.")
