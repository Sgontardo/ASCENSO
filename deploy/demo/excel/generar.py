"""Regenera el libro de consulta. Requiere openpyxl 3.1."""
import json
from pathlib import Path
from openpyxl import Workbook, load_workbook
from openpyxl.styles import Font, PatternFill, Alignment
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.utils import get_column_letter

base = Path(__file__).resolve().parent
cuotas = json.loads((base.parent / 'datos/areas4-5-demo.json').read_text(encoding='utf8'))
libro = Workbook()
libro.remove(libro.active)


def hoja(nombre, columnas, filas):
    h = libro.create_sheet(nombre)
    h.append(columnas)
    for fila in filas:
        h.append(fila)
    h.freeze_panes = 'B2'
    h.auto_filter.ref = h.dimensions
    h.sheet_view.showGridLines = False
    h.sheet_properties.tabColor = '087E78'
    for i, columna in enumerate(h.columns, 1):
        ancho = max(len(str(c.value)) for c in columna if c.data_type != 'f')
        h.column_dimensions[get_column_letter(i)].width = min(72, max(21, ancho + 4))
        for c in columna:
            titulo = c.row == 1
            c.font = Font(name='Calibri', bold=titulo, color='FFFFFF' if titulo else '16354B')
            fondo = '16354B' if titulo else ('E5F5F2' if c.row % 2 == 0 else 'F4F8FA')
            c.fill = PatternFill('solid', fgColor=fondo)
            c.alignment = Alignment(vertical='center', wrap_text=True)
            h.row_dimensions[c.row].height = 32
            if not titulo and 'USD' in columnas[i-1]:
                c.number_format = '#,##0.00'
    return h


hoja('Instrucciones', ['ASCENSO · Áreas 4 y 5', 'Guía de demostración'], [
    ['1 · Entorno', 'Ejecute sembrar-areas4-5-demo.ps1 -Aislado para probar la carga.'],
    ['2 · Portal', 'Para la demo local siga deploy/demo/README.md.'],
    ['3 · Fechas', 'Día 0 corresponde a la primera carga en horario de Caracas.'],
    ['4 · Alcance', 'Libro de referencia. La herramienta toma las cuotas del JSON.'],
    ['5 · HU-61', 'Seleccione una de las dos becas del titular al consultar su historial.']])
hoja('Becarios', ['Usuario', 'Identidad', 'Programa'], [
    ['becario.demo', 'Cuenta activa del Área 7', 'Primero de KEYCLOAK_DEMO_PROGRAMAS']])
hoja('Becas', ['Beca', 'Titular', 'Estado', 'Periodo', 'Tope USD'], [
    [i, 'becario.demo', estado, 'Periodo actual', 600] for i, estado in [('A','Activa'), ('B','Suspendida')]])
hoja('DatosPago', ['Titular', 'Banco', 'Tipo', 'Cuenta'], [['becario.demo','Banco Demo','Corriente','•••• 4501']])
hoja('Calendarios', ['Beca','Modalidad','Tope USD','Creación (día)'], [
    [b, 'Mensual', f'=Becas!E{i}', -110] for i,b in enumerate('AB',2)])
h = hoja('Desembolsos', ['Cuota','Beca','Día relativo','Estado','Importe USD','Referencia'], [
    [q['Cuota'], 'A' if q['Beca']=='Activa' else 'B', q['Dias'], q['Estado'], q['Monto'],
     f"DEMO-{q['Cuota']}" if q['Estado'] in ('Devuelto','Pagado') else '—'] for q in cuotas])
dv = DataValidation(type='list', formula1='"Pagado,Programado,Fallido,Devuelto,Detenido,Cancelado"', showErrorMessage=True)
h.add_data_validation(dv)
dv.add('D2:D8')
hoja('Suspensiones',['Beca','Inicio (día)','Revisión (día)','Motivo','Acción esperada'],[
    ['B',-10,-1,'Revisión académica','Presentar constancia de matrícula']])
hoja('Seguimiento',['Beca','Periodo','Límite (día)','Reporte del titular','Constancia HU-47'],[
    ['A','Periodo actual',15,'Pendiente','—'],
    ['B','Periodo actual',15,'Pendiente','DEMO-HU47-4501']])
hoja('Hitos',['Beca','Evento','Día relativo'],[
    [b,t,d] for b in 'AB' for t,d in [('BecaOtorgada',-120),('BecaActivada',-119),('BecaSuspendida',-10)]
    if b=='B' or d!=-10])
hoja('Validaciones',['Control','Resultado','Esperado','Verificación'],[
    ['Cuotas','=COUNT(Desembolsos!A2:A8)',7,'=B2=C2'],
    ['Pagado USD','=SUMIF(Desembolsos!D2:D8,"Pagado",Desembolsos!E2:E8)',200,'=B3=C3'],
    ['Calendario A USD','=SUMIF(Desembolsos!B2:B8,"A",Desembolsos!E2:E8)','=Calendarios!C2','=B4<=C4'],
    ['Calendario B USD','=SUMIF(Desembolsos!B2:B8,"B",Desembolsos!E2:E8)','=Calendarios!C3','=B5<=C5']])
archivo = base / 'ASCENSO-Demo-Areas-4-y-5.xlsx'
libro.save(archivo)
control = load_workbook(archivo)
assert len(control.sheetnames) == 10 and control['Desembolsos'].max_row == 8
assert sum(r[4] for r in list(control['Desembolsos'].values)[1:] if r[3]=='Pagado') == 200
