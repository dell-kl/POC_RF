"""Build a portable presentation report from recorded evidence; no application changes."""
import datetime as dt
import hashlib
import html
import json
import pathlib
import re
import sqlite3
import zipfile

root = pathlib.Path(__file__).resolve().parent.parent
folder = root/'docs/e2e'
ev = folder/'evidence'
results = json.loads((ev/'results.json').read_text(encoding='utf-8'))
trace = json.loads((ev/'http-trace.json').read_text(encoding='utf-8'))
dbdata = json.loads((ev/'sqlite-evidence.json').read_text(encoding='utf-8'))
raw = (ev/'baseline-tests.log').read_bytes()
log = raw.decode('utf-16') if raw.startswith((b'\xff\xfe', b'\xfe\xff')) else raw.decode('utf-8-sig')
assert re.search(r'Total tests:\s*97', log) and re.search(r'Passed:\s*97',log)
assert len(results['cases']) == 15 and len(trace) > 15
db = sqlite3.connect(f'file:{(ev/"database/rentcar.db").as_posix()}?mode=ro',uri=True)
assert db.execute('pragma integrity_check').fetchone()[0] == 'ok'
assert db.execute('select count(*) from Reservas').fetchone()[0] == 17
assert len(db.execute(dbdata['overlaps']['sql']).fetchall()) == 4
assert db.execute('pragma foreign_key_check').fetchall() == []
db.close()
esc = html.escape
local = dt.datetime.fromisoformat(results['startedUtc']).astimezone(dt.timezone(dt.timedelta(hours=-5)))
rows = ''.join('<tr>'+''.join('<td>'+esc(str(c[k]))+'</td>' for k in ('id','title','expected','observed','verdict'))+'</tr>' for c in results['cases'])
pairs = ''.join('<tr>'+''.join('<td>'+esc(str(r[k]))+'</td>' for k in ('reservaA','reservaB','clienteA','clienteB','VehiculoId'))+'</tr>' for r in dbdata['overlaps']['rows'])
details = ''.join('<details><summary>'+esc(f'{i+1}. {r["method"]} {r["path"]} — cliente {r["client"]} — HTTP {r["status"]}')+'</summary><pre>'+esc(json.dumps(r,ensure_ascii=False,indent=2))+'</pre></details>' for i,r in enumerate(trace))
page = '''<!doctype html><html lang="es"><meta charset="utf-8"><title>RentCar — Evidencia E2E</title>
<style>body{font:16px/1.55 system-ui;color:#183047;background:#edf2f7;margin:0}main{max-width:1120px;margin:auto;background:white;padding:48px}h1{font-size:38px;line-height:1.15;color:#07376b}h2{margin-top:36px;color:#07376b}.lead{font-size:21px}.cards{display:flex;gap:15px;flex-wrap:wrap}.card{background:#eef5ff;padding:18px;border-left:5px solid #0866bc;flex:1}.card strong{display:block;font-size:28px}table{border-collapse:collapse;width:100%;font-size:14px}td,th{padding:10px;border:1px solid #cad5e1;text-align:left;vertical-align:top}th{background:#07376b;color:white}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f1f4f8;padding:14px;font-size:12px}details{border-bottom:1px solid #ccd7e4;padding:10px}summary{cursor:pointer}blockquote{border-left:5px solid #0866bc;padding:15px;background:#eef5ff}.muted{color:#56677a}@media print{body{background:white}main{padding:0;max-width:none}details{display:none}table{font-size:10px}h2{break-after:avoid}tr{break-inside:avoid}.cards{break-inside:avoid}}</style><main>
<p class="muted">SOFKA · POC · Informe de ejecución y bitácora</p><h1>97 pruebas verdes.<br>Las reglas que faltaban seguían fallando.</h1>
<p class="lead">Un sistema puede cumplir los requisitos escritos y permitir operaciones incompatibles con las necesidades del negocio.</p>
<div class="cards"><div class="card"><strong>97 / 97</strong>Suite original aprobada</div><div class="card"><strong>7 PASS · 8 FAIL</strong>15 comprobaciones adicionales</div><div class="card"><strong>4 pares</strong>Reservas activas solapadas en SQLite</div></div>
'''
page += f'<p>Ejecución: {local:%d/%m/%Y %H:%M:%S} (Ecuador, UTC−05:00). Suite original: 12,1421 segundos. E2E: aproximadamente 11,85 segundos. Proyecto: <code>{esc(results["project"])}</code>.</p>'
page += '''<h2>Qué se probó</h2><p>Pruebas de API de extremo a extremo: solicitudes HTTP reales → ASP.NET Core en Docker → EF Core → SQLite. Dos identidades ficticias de laboratorio. Reinicio del servicio y copia de la base con la API detenida. No hay frontend y no se evaluó una interfaz de usuario.</p>
<p>La suite original se ejecutó desde PowerShell del usuario porque la sesión del asistente no tenía acceso al motor Docker. El asistente preparó los ejecutores y verificó después los archivos generados. La API y los RF/RNF no se corrigieron.</p>
<h2>Resultados por escenario</h2><p>Los FAIL se comparan con reglas de negocio propuestas para esta demostración. No significan que esas reglas estuvieran ya especificadas. Son siete escenarios de negocio fallidos y una corroboración adicional en la base de datos; no ocho defectos independientes.</p>
<table><thead><tr><th>ID</th><th>Escenario</th><th>Esperado</th><th>Observado</th><th>Resultado</th></tr></thead><tbody>'''+rows+'</tbody></table>'
page += '''<h2>Demostración 1: un automóvil, dos clientes</h2><ol><li>Ana (cliente 1) envía POST /api/reservas con vehículo 1 y fechas 2027-06-10 a 2027-06-15. El servidor devuelve 201 y crea la reserva 11.</li><li>Luis (cliente 2) envía el mismo vehículo y fechas. También obtiene 201 y la reserva 12.</li><li>Ana repite la solicitud y se crea la reserva 13. Otra solicitud parcialmente superpuesta crea la reserva 14.</li><li>Al final se cancela la reserva 11 para verificar idempotencia. Las reservas 12, 13 y 14 siguen confirmadas y forman tres pares solapados.</li></ol>
<p>Para el vehículo 2 se liberaron dos solicitudes desde hilos sincronizados: ambas obtuvieron 201 y crearon las reservas 15 y 16. Esas dos forman el cuarto par. La barrera sincroniza el envío, pero no garantiza simultaneidad exacta dentro del servidor. El defecto ya aparece también con solicitudes secuenciales.</p>
<h2>Demostración 2: cancelar lo que ya terminó</h2><ol><li>GET /api/reservas/3 como cliente 1 devuelve estado Completada.</li><li>POST /api/reservas/3/cancelacion devuelve 200 y estado Cancelada.</li><li>Después del reinicio, GET devuelve Cancelada. SQLite también conserva ese estado.</li></ol><p>La reserva 2 cambia igualmente de En curso a Cancelada mediante el flujo normal. La política de impedir estas transiciones debe acordarse con el negocio; los RF actuales no la definen y la suite original acepta cancelar desde cualquier estado.</p>
<h2>Evidencia de SQLite</h2><p>17 reservas almacenadas. PRAGMA integrity_check: <strong>ok</strong>. PRAGMA foreign_key_check: sin filas. Hay integridad técnica y, al mismo tiempo, solapamientos de negocio.</p><table><tr><th>Reserva A</th><th>Reserva B</th><th>Cliente A</th><th>Cliente B</th><th>Vehículo</th></tr>'''+pairs+'</table>'
page += '<p>Son cuatro <em>pares</em> de conflicto que involucran cinco reservas activas distintas, no cuatro vehículos ni cuatro reservas duplicadas independientes.</p><pre>'+esc(dbdata['overlaps']['sql'])+'</pre>'
page += '''<h2>Qué requisito faltó y cómo mejorarlo</h2><table><tr><th>RF actual</th><th>Omisión</th><th>Propuesta verificable</th></tr><tr><td>RF-04: permitir reservar</td><td>No define disponibilidad ni concurrencia</td><td>Rechazar sin insertar si otra reserva activa del mismo vehículo intersecta el período. Validación y escritura atómicas. Acordar estados bloqueantes, límites del intervalo y respuesta de conflicto.</td></tr><tr><td>RF-03: cambiar a Cancelada</td><td>No define transiciones ni estados finales</td><td>Definir una matriz de transiciones. Preservar Completada; acordar el proceso para En curso. Mantener cancelación idempotente.</td></tr><tr><td>RF-04: permitir reservar</td><td>No define fecha mínima</td><td>Acordar rechazo de nuevas reservas retroactivas, zona horaria y excepciones autorizadas.</td></tr></table>
<h2>Bitácora y límites</h2><ol><li>Se recuperó una copia Git superficial del commit d18ed485514dfe62c80faeac91b962a98ca14c8c y se creó la rama local POC_RF_E2E.</li><li>La ejecución directa del asistente se bloqueó por permisos del motor Docker. Se preparó un ejecutor para la consola del usuario.</li><li>Un primer intento se interrumpió porque Windows PowerShell trataba el progreso de Docker en stderr como error. Se corrigió solo el ejecutor y se verificó que conserva códigos de salida no cero.</li><li>La ejecución final aprobó 97 pruebas originales y completó las 15 comprobaciones adicionales. Se preservaron volumen y contenedor del laboratorio.</li><li>Se contrastaron las trazas HTTP, las filas exportadas y la copia SQLite: 17 reservas, cuatro pares solapados e integridad técnica correcta.</li></ol>
<p>Los avisos de migración y DataProtection aparecen en los logs; no impidieron esta ejecución y no se clasifican aquí como defectos funcionales. Esta prueba no demuestra capacidad productiva, exhaustividad del dominio ni ausencia de otros errores. Tampoco atribuye automáticamente toda decisión técnica a los requisitos.</p>
<h2>Guion de un minuto</h2><blockquote>Primero ejecutamos las 97 pruebas originales y todas pasaron. Después usamos dos clientes para reservar el mismo vehículo y las mismas fechas: el sistema confirmó ambas solicitudes. También permitió convertir una reserva completada en cancelada. Reiniciamos el servicio y comprobamos SQLite: los cambios persistieron y quedaron cuatro pares de reservas activas superpuestas. Esto demuestra que persistir datos correctamente no garantiza que las operaciones sean correctas para el negocio. Si el requisito solo dice «permitir reservar» o «permitir cancelar», las pruebas pueden aprobar sin verificar disponibilidad ni transiciones válidas. Necesitamos requisitos con reglas explícitas y criterios de aceptación.</blockquote>
<h2>Trazas completas</h2><p>Despliega cada solicitud para revisar fecha UTC, identidad, cuerpo y respuesta. Los JSON y la base original están incluidos en evidence/.</p>'''+details+'</main></html>'
(folder/'Informe_Exposicion.html').write_text(page,encoding='utf-8')
hashes = {str(p.relative_to(folder)):hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(ev.rglob('*')) if p.is_file()}
(folder/'SHA256.json').write_text(json.dumps(hashes,indent=2),encoding='utf-8')
target = pathlib.Path('C:/workspace/poc-rf-e2e')
target.mkdir(parents=True,exist_ok=True)
(target/'Informe_Exposicion.html').write_text(page,encoding='utf-8')
with zipfile.ZipFile(target/'RentCar_E2E_Resultados.zip','w',zipfile.ZIP_DEFLATED) as archive:
    for file in sorted(folder.rglob('*')):
        if file.is_file():
            archive.write(file, str(file.relative_to(root)))
    for name in ('e2e_evidence.py','e2e_report.py','run-e2e.ps1','package_e2e.py'):
        archive.write(root/'scripts'/name, 'scripts/'+name)
print(json.dumps(dict(verified=True,cases=len(results['cases']),httpRequests=len(trace),rows=17,overlapPairs=4,zip=str(target/'RentCar_E2E_Resultados.zip')),indent=2))
