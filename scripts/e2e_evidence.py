"""HTTP E2E against the isolated Docker laboratory. Python standard library only.
Usage: python scripts/e2e_evidence.py --project poc-rf-e2e --base http://127.0.0.1:8080
Does not change application code or the original requirements.
"""
import argparse
import concurrent.futures
import datetime as dt
import json
import pathlib
import sqlite3
import subprocess
import threading
import time
import urllib.error
import urllib.request

p = argparse.ArgumentParser()
p.add_argument('--project', default='poc-rf-e2e')
p.add_argument('--base', default='http://127.0.0.1:8080')
a = p.parse_args()
out = pathlib.Path('docs/e2e/evidence')
out.mkdir(parents=True, exist_ok=True)
trace, cases = [], []
lock = threading.Lock()
started = dt.datetime.now(dt.timezone.utc).isoformat()

def req(method, path, client=None, body=None):
    headers = {'Content-Type': 'application/json'}
    if client is not None:
        headers['X-Lab-Client-Id'] = str(client)
    data = json.dumps(body).encode() if body is not None else None
    request = urllib.request.Request(a.base + path, data=data, headers=headers, method=method)
    tick = time.perf_counter()
    try:
        response = urllib.request.urlopen(request, timeout=30)
    except urllib.error.HTTPError as error:
        response = error
    raw = response.read().decode()
    try:
        result = json.loads(raw) if raw else None
    except ValueError:
        result = raw
    entry = dict(utc=dt.datetime.now(dt.timezone.utc).isoformat(), method=method,
                 path=path, client=client, request=body, status=response.code,
                 response=result, milliseconds=round((time.perf_counter()-tick)*1000, 3))
    with lock:
        trace.append(entry)
    return response.code, result

def check(identifier, title, expected, observed, passed, kind):
    cases.append(dict(id=identifier, title=title, expected=expected, observed=observed,
                      verdict='PASS' if passed else 'FAIL', kind=kind))
    print(identifier, cases[-1]['verdict'], title, flush=True)

def reserve(vehicle, start='2027-06-10', end='2027-06-15', client=1):
    return req('POST', '/api/reservas', client,
               dict(vehiculoId=vehicle, fechaInicio=start, fechaFin=end))

def compose(*args):
    result = subprocess.run(['docker','compose','-p',a.project,*args], capture_output=True, text=True)
    with (out/'docker-operations.log').open('a', encoding='utf-8') as f:
        f.write('\n$ docker compose -p '+a.project+' '+' '.join(args)+'\n'+result.stdout+result.stderr)
    result.check_returncode()
    return result.stdout

def ready():
    for _ in range(90):
        try:
            if req('GET','/api/reservas',1)[0] == 200:
                return
        except (OSError, TimeoutError):
            pass
        time.sleep(1)
    raise RuntimeError('API did not become ready')

def save():
    (out/'http-trace.json').write_text(json.dumps(trace, ensure_ascii=False, indent=2), encoding='utf-8')
    (out/'results.json').write_text(json.dumps(dict(startedUtc=started, finishedUtc=dt.datetime.now(dt.timezone.utc).isoformat(),
        project=a.project, base=a.base, cases=cases), ensure_ascii=False, indent=2), encoding='utf-8')

try:
    ready()
    initial = req('GET','/api/reservas',1)[1] + req('GET','/api/reservas',2)[1]
    if len(initial) != 10 or next(r for r in initial if r['id']==3)['estado'] != 'Completada':
        raise RuntimeError('Use a NEW Compose project with the original ten seed reservations. Existing data is preserved.')
    code, _ = req('GET','/api/reservas')
    check('CTRL-01','Consulta anonima','401',str(code),code==401,'control')
    code, _ = req('GET','/api/reservas/6',1)
    check('CTRL-02','Leer reserva ajena','404',str(code),code==404,'control')
    code, _ = req('POST','/api/reservas/6/cancelacion',1)
    after = req('GET','/api/reservas/6',2)[1]
    check('CTRL-03','Cancelar reserva ajena','404 y estado Confirmada',f'{code}; {after["estado"]}',
          code==404 and after['estado']=='Confirmada','control')
    code, _ = reserve(999999)
    check('CTRL-04','Vehiculo inexistente','400',str(code),code==400,'control')
    code, _ = reserve(1,'2027-06-15','2027-06-10')
    check('CTRL-05','Fechas invertidas','400',str(code),code==400,'control')
    first = reserve(1)
    second = reserve(1,client=2)
    check('BUG-01','Dos clientes, mismo vehiculo y fechas','Primera 201; segunda 409 (regla propuesta)',
          f'{first[0]}, {second[0]}; reservas {first[1].get("id")}, {second[1].get("id")}',
          first[0]==201 and second[0]==409,'regla propuesta')
    third = reserve(1)
    check('BUG-02','Repeticion del mismo cliente','409 o reutilizar reserva (regla propuesta)',
          f'{third[0]}; reserva {third[1].get("id")}',third[0] in (200,409),'regla propuesta')
    part = reserve(1,'2027-06-14','2027-06-18',2)
    check('BUG-03','Solapamiento parcial','409 (regla propuesta)',str(part[0]),part[0]==409,'regla propuesta')
    barrier = threading.Barrier(2)
    def concurrent_reserve(client):
        barrier.wait()
        return reserve(2,client=client)
    with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
        parallel = list(pool.map(concurrent_reserve,[1,2]))
    statuses = sorted(x[0] for x in parallel)
    check('BUG-04','Solicitudes concurrentes para mismo vehiculo','Una 201 y una 409 (regla propuesta)',
          str(statuses),statuses==[201,409],'regla propuesta')
    completed_before = req('GET','/api/reservas/3',1)[1]
    completed = req('POST','/api/reservas/3/cancelacion',1)
    check('BUG-05','Cancelar reserva completada','409; conservar Completada (regla propuesta)',
          f'{completed_before["estado"]} -> {completed[1]["estado"]}; HTTP {completed[0]}',
          completed[0]==409 and completed[1].get('estado','Completada')=='Completada','regla propuesta')
    active_before = req('GET','/api/reservas/2',1)[1]
    active = req('POST','/api/reservas/2/cancelacion',1)
    check('BUG-06','Cancelar alquiler en curso por flujo normal','409; proceso de devolucion separado (regla propuesta)',
          f'{active_before["estado"]} -> {active[1]["estado"]}; HTTP {active[0]}',active[0]==409,'regla propuesta')
    past = reserve(3,'2020-01-01','2020-01-03')
    check('BUG-07','Reserva nueva en el pasado','400 (regla propuesta)',str(past[0]),past[0]==400,'regla propuesta')
    cancel = req('POST',f'/api/reservas/{first[1]["id"]}/cancelacion',1)
    again = req('POST',f'/api/reservas/{first[1]["id"]}/cancelacion',1)
    check('CTRL-06','Cancelacion idempotente','200, 200 y mismo detalle',f'{cancel[0]}, {again[0]}',
          cancel[0]==again[0]==200 and cancel[1]==again[1],'control')
    compose('restart','api')
    ready()
    persisted = req('GET',f'/api/reservas/{second[1]["id"]}',2)
    completed_persisted = req('GET','/api/reservas/3',1)
    check('CTRL-07','Persistencia despues del reinicio','Duplicado y cancelacion conservados',
          f'{persisted[1]["estado"]}; reserva 3 {completed_persisted[1]["estado"]}',
          persisted[0]==200 and persisted[1]['estado']=='Confirmada' and completed_persisted[1]['estado']=='Cancelada','evidencia de persistencia')
    # Stop before copying to obtain a consistent SQLite snapshot, including WAL sidecars.
    compose('stop','api')
    try:
        compose('cp','api:/app/data/.',str(out/'database'))
    finally:
        compose('start','api')
    dbpath = out/'database/rentcar.db'
    db = sqlite3.connect(dbpath)
    db.row_factory = sqlite3.Row
    queries = {
        'reservas': 'SELECT * FROM Reservas ORDER BY Id',
        'overlaps': "SELECT a.Id AS reservaA,b.Id AS reservaB,a.ClienteId AS clienteA,b.ClienteId AS clienteB,a.VehiculoId,a.FechaInicio,a.FechaFin,b.FechaInicio AS inicioB,b.FechaFin AS finB FROM Reservas a JOIN Reservas b ON a.Id<b.Id AND a.VehiculoId=b.VehiculoId AND a.FechaInicio<b.FechaFin AND b.FechaInicio<a.FechaFin WHERE a.Estado IN ('Confirmada','EnCurso') AND b.Estado IN ('Confirmada','EnCurso')",
        'schema': "SELECT type,name,sql FROM sqlite_master WHERE sql IS NOT NULL ORDER BY type,name",
        'integrity': 'PRAGMA integrity_check',
        'foreign_keys': 'PRAGMA foreign_key_check',
    }
    snapshot = {name:dict(sql=sql,rows=[dict(r) for r in db.execute(sql)]) for name,sql in queries.items()}
    db.close()
    (out/'sqlite-evidence.json').write_text(json.dumps(snapshot,ensure_ascii=False,indent=2),encoding='utf-8')
    check('DB-01','Solapamientos activos persistidos en SQLite','Ninguno (regla propuesta)',
          str(len(snapshot['overlaps']['rows']))+' pares solapados',not snapshot['overlaps']['rows'],'regla propuesta')
    ready()
finally:
    save()
print(json.dumps(cases,ensure_ascii=False,indent=2))
raise SystemExit(1 if any(c['verdict']=='FAIL' for c in cases) else 0)
