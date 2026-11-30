"""Generate an honest Markdown report from current execution evidence."""
import datetime
import json
import pathlib

root = pathlib.Path('docs/e2e')
path = root/'evidence/results.json'
lines = ['# RentCar: resultados E2E para exposicion', '',
         'Commit base: `d18ed485514dfe62c80faeac91b962a98ca14c8c`.', '',
         'Rama local: `POC_RF_E2E`. API y RF/RNF originales conservados.', '']
if not path.exists():
    lines += ['## Estado: ejecucion bloqueada', '',
              'No se ejecutaron los E2E ni se verifico SQLite. La configuracion de Compose fue validada. '
              'El intento de ejecutar la suite original no llego a ejecutar pruebas: inicialmente no habia motor disponible; '
              'tras iniciar Docker, la sesion recibio permission denied al conectar con las tuberias de Docker Desktop y del motor predeterminado.', '',
              '**No existen cifras actuales de pruebas aprobadas o fallidas.** Los 97/97 de docs/verificacion.md '
              'pertenecen a una ejecucion historica del autor y no se presentan como resultados de esta sesion.', '',
              'Se prepararon 15 comprobaciones: siete controles/evidencias, siete escenarios de negocio y una comprobacion de solapamientos en SQLite. '
              'Su comportamiento aun no fue observado en esta sesion.', '',
              '## Ejecucion desde PowerShell del usuario', '',
              'Desde la raiz del repositorio:', '',
              '```powershell', 'powershell -ExecutionPolicy Bypass -File .\\scripts\\run-e2e.ps1', '```', '',
              'El comando crea un proyecto Compose nuevo, ejecuta la suite original y el E2E, recoge SQLite y genera este informe de nuevo con resultados reales. '
              'Requiere Docker Desktop iniciado, acceso del usuario al motor, Python ya instalado y el puerto 8080 disponible. '
              'No elimina volumenes ni modifica la API. No ejecutar otro laboratorio simultaneo en el mismo puerto.', '',
              '## Hallazgos de revision de codigo, pendientes de reproduccion', '',
              '- Crear verifica existencia de vehiculo y fechas, pero no disponibilidad ni solapamientos.',
              '- Cancelar actualiza cualquier estado a Cancelada, incluida Completada y En curso.',
              '- Las pruebas actuales consideran correcto cancelar desde cualquier estado.',
              '- SQLite restringe fechas, estados y claves foraneas, pero no excluye reservas superpuestas.', '',
              'Estos son hallazgos estaticos, no resultados E2E. Las politicas de cancelacion y reserva retroactiva son propuestas que deben validar los responsables del negocio.', '']
else:
    result = json.loads(path.read_text(encoding='utf-8'))
    cases = result['cases']
    lines += [f"Inicio UTC: {result['startedUtc']}. Fin UTC: {result['finishedUtc']}.", '',
              f"Proyecto aislado: `{result['project']}`. HTTP real: `{result['base']}`.", '',
              f"Comprobaciones registradas: {len(cases)}/15. PASS: {sum(c['verdict']=='PASS' for c in cases)}. FAIL: {sum(c['verdict']=='FAIL' for c in cases)}.", '',
              'Un FAIL de regla propuesta documenta un incumplimiento de la expectativa de negocio utilizada en la demostracion. '
              'No implica que esa regla ya estuviera escrita en los RF originales. Si hay menos de 15 comprobaciones, la ejecucion esta incompleta; revisar el log.', '',
              '| ID | Escenario | Esperado | Observado | Veredicto |', '| --- | --- | --- | --- | --- |']
    for c in cases:
        lines.append('| '+' | '.join(str(c[k]).replace('|','/') for k in ('id','title','expected','observed','verdict'))+' |')
    dbpath = root/'evidence/sqlite-evidence.json'
    if dbpath.exists():
        db = json.loads(dbpath.read_text(encoding='utf-8'))
        lines += ['', '## Persistencia y SQLite', '', f"Reservas almacenadas: {len(db['reservas']['rows'])}. Pares activos solapados: {len(db['overlaps']['rows'])}.", '',
                  'Consulta usada (limites estrictos para evitar asumir reglas sobre cambio de dia):', '', '```sql', db['overlaps']['sql'], '```', '',
                  '```json', json.dumps(db['overlaps']['rows'],ensure_ascii=False,indent=2), '```']
    else:
        lines += ['', '**No hay evidencia SQLite en esta ejecucion.**']
    lines += ['', '## Mensaje para exponer', '',
              'Las pruebas basadas en los requisitos actuales verifican el comportamiento especificado. Los E2E adicionales '
              'muestran lo que ocurre con reglas de negocio omitidas. HTTP confirma lo que responde el sistema; SQLite y el reinicio '
              'permiten distinguir una respuesta superficial de un cambio persistente. Un sistema puede guardar correctamente una operacion incorrecta para el negocio.', '']
lines += ['## Evidencias y reproduccion', '', 'Consultar [metodologia y matriz](README.md), `evidence/` y los ejecutores en `scripts/`.', '',
          '## Propuestas de requisitos', '',
          'RF-04: impedir reservas activas superpuestas para el mismo vehiculo, con comprobacion y escritura atomicas. '
          'Definir limites de intervalos, estados bloqueantes, politica de duplicados y fecha minima.', '',
          'RF-03: definir transiciones permitidas; conservar estados finales y separar devolucion anticipada de cancelacion. '
          'Acordar estas reglas con el negocio antes de implementarlas.', '']
(root/'RESULTADOS.md').write_text('\n'.join(lines), encoding='utf-8')
print(root/'RESULTADOS.md')
