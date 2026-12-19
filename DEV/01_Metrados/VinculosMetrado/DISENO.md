# VinculosMetrado: diseño (borrador 0.2, 2026-12-16)

Aplicación para **armar el metrado desde el dibujo**. Cada celda del Excel de metrados se vincula, **por criterio**, con los objetos de AutoCAD o Civil 3D que son la fuente de su dato. La aplicación mide esos objetos, escribe el valor en la celda y deja ver en todo momento de dónde salió cada número. Claude propone los criterios de forma preliminar, el usuario los revisa y corrige, y Claude también puede editarlos por MCP.

Cambios respecto al borrador 0.1, por indicación de Emmanuel (16/12):

| Antes (0.1) | Ahora (0.2) |
|---|---|
| Paleta acoplable | **Aplicación propia**, más personalizable, conectada a AutoCAD y Civil 3D |
| Solo lectura del Excel | **Edición**: la aplicación escribe el valor medido en la celda. El Excel funciona como plantilla vinculada |
| Solo celdas de datos | **Cualquier celda**, con preferencia por las de las columnas de medida |
| Propuesta buscando objetos que miden lo mismo que el Excel | **Propuesta por criterio**: qué objetos son la fuente del dato (capa, tipo, bloque, vista, zona…), sin mirar el valor que ya tiene el Excel |
| — | Vista **por partidas** y **conexión MCP** para que Claude lea y edite los vínculos |

## 1. Piezas

```
┌──────────────────────────┐   HTTP localhost   ┌─────────────────────────────────┐
│ Aplicación VinculosMetrado│ ◄────────────────► │ Conector dentro de AutoCAD/Civil │
│ (ventana propia)          │   /api             │ (plugin .NET, prefijo VMT)       │
│ partidas, celdas, reglas, │                    │ mide, selecciona, encuadra,      │
│ vista previa, Excel       │                    │ resalta, guarda en el DWG        │
└────────────┬─────────────┘                    └──────────────▲──────────────────┘
             │ Excel COM (escritura)                           │ /mcp
             ▼                                                 │
       1000 Puente xx.xlsx                          Claude (Claude Code / Desktop)
       + 1000 Puente xx.vmt.json (proyecto)
```

- **Conector** (plugin en AutoCAD 2026/2027 y Civil 3D): expone una API local para la aplicación y un servidor **MCP** para Claude, con el mismo patrón que AutoCAD-MCP (puerto propio por versión). Hace todo lo que toca el dibujo: buscar objetos por criterio, medir, seleccionar, encuadrar y resaltar.
- **Aplicación**: ventana propia, redimensionable y con paneles. Lee el Excel directo del archivo y escribe por Excel COM (directiva de metrados 3.1), así que si el Excel está abierto se ve el cambio en vivo.
- **Proyecto** `<excel>.vmt.json` junto al Excel: las reglas de cada celda. Como las reglas no dependen de handles, **la misma plantilla sirve para otro puente**: se cambia el DWG y se vuelve a medir.
- Lo elegido a mano (objetos sueltos) se guarda **en el DWG** (diccionario `VMT_VINCULOS`, punteros suaves como EstadosCAD), porque los handles solo valen en ese dibujo.

## 2. Qué ve el usuario

```
┌ VinculosMetrado ─ 1000 Puente 05.xlsx · M. PTE 05 · DWG: PTE05_MTR.dwg (Civil 3D 2026) ───────┐
│ Partidas            │ 503.C CONCRETO CLASE C (m3)                                              │
│ ▸ 1002.E Trazo  ✔   │ Celda  Elemento            Columna   Excel    Medido   Regla        Est. │
│ ▸ 501.E Excav.  3/6 │ F104   Zapata estribo izq. VOLUMEN   45.20    45.20    3D-02-ZAPATA ✔    │
│ ▾ 503.C Concreto    │ F105   Zapata estribo der. VOLUMEN   44.10    —        (sin regla)  ○    │
│ ▸ 504.A Acero       │ F106   Pantalla            AREA      12.80    12.95    Hatch en …   ≠    │
│ …                   ├──────────────────────────────────────────────────────────────────────────┤
│                     │ Regla de F104   [propuesta por Claude · confirmar]                       │
│                     │  Capas: 3D-02-ZAPATA*   Tipos: Sólido 3D   Zona: Estribo izquierdo        │
│                     │  Medida: Volumen   Agregación: Suma   Factor: 1                           │
│                     │  → 2 objetos · 45.20 m3   [Ir al objeto] [Probar] [Escribir en Excel]     │
└─────────────────────┴──────────────────────────────────────────────────────────────────────────┘
```

- **Panel de partidas** (izquierda): cada partida del Excel, de su fila de código a su fila TOTAL, con avance (celdas con regla / total) y estado.
- **Tabla de la partida**: todas las celdas; por defecto solo las de columnas de medida (LONGITUD, ANCHO, ALTO, AREA, VOLUMEN, N° VECES…), con un filtro para ver o vincular cualquier otra celda.
- **Editor de la regla** de la celda elegida, con vista previa en vivo: cuántos objetos cumplen y cuánto miden.
- **Revisar la fuente** en los dos sentidos: de la celda al objeto (selección, encuadre y resaltado, cambiando de layout si hace falta) y del objeto a la celda (al seleccionar un objeto en AutoCAD, la aplicación salta a sus celdas).
- Columnas, orden, filtros y tamaño de paneles se guardan como preferencias del usuario.

## 3. La regla de una celda (criterio)

| Parte | Opciones |
|---|---|
| **Fuente** | Por criterio (filtro) o por objetos elegidos a mano, o ambos |
| Capas | Patrones con comodines, varios separados por coma (`3D-02-ZAPATA*`, `10-SUBE-CONC-C-*`) |
| Tipos | Línea, polilínea, arco, círculo, hatch, región, sólido 3D, bloque, cota, texto, objetos de Civil 3D (alineación, superficie, corredor…) |
| Bloque | Nombre efectivo (también bloques dinámicos y arreglos) |
| Zona | Dentro de una polilínea cerrada, de una ventana de un layout o de un espacio (modelo / layout) |
| Texto cercano | Que tenga cerca un texto o título de vista (ESTRIBO IZQUIERDO, ALERO…) |
| Visibilidad | Solo lo visible en un layout (directiva de metrados 3.2), por defecto activado |
| **Medida** | Longitud, área, volumen, conteo (una vez por posición distinta), valor de cota, número de un texto, atributo de bloque, propiedad por nombre (Civil 3D por reflexión) |
| **Agregación** | Suma, promedio, máximo, conteo |
| Ajuste | Factor (unidades del dibujo, N° de veces) y redondeo |
| **Destino** | La celda; si la celda tiene una fórmula con números escritos, como `=AVERAGE(7.36,6.94)`, la regla puede reemplazar solo uno de esos números |

## 4. Propuesta preliminar (Claude)

Claude propone una regla por celda **según criterio**, no buscando valores parecidos:

1. Partida, elemento y columna de la celda (por ejemplo 503.C · Zapata · VOLUMEN → sólidos de volumen).
2. Catálogo de NomCapas: la capa que corresponde a la partida y cómo se mide (`Medicion`: AREA, LONG, VOL…).
3. Títulos de vista y textos del plano para la zona (ESTRIBO IZQUIERDO, ELEVACIÓN…).
4. Directivas de la partida en `Documentation/metrados/` (por ejemplo, conteo por posición distinta o largo por progresivas).

Cada regla propuesta queda como **Propuesta** con su motivo, hasta que el usuario la confirma o la cambia. Lo puede hacer Claude con el MCP del conector, o el motor de reglas básico de la aplicación (sin IA) con el catálogo y los nombres.

## 5. Herramientas MCP (para que Claude edite)

| Herramienta | Qué hace |
|---|---|
| `vmt_estado` | Excel, hoja, DWG y avance por partida |
| `vmt_partidas` / `vmt_celdas` | Lista partidas y celdas con valor Excel, valor medido, regla y estado |
| `vmt_regla_ver` / `vmt_regla_poner` / `vmt_regla_quitar` | Lee, crea o cambia la regla de una celda (queda como propuesta o confirmada) |
| `vmt_probar` | Evalúa una regla sin guardarla: objetos que cumplen y medida |
| `vmt_objetos` | Busca objetos por capa, tipo, zona o texto (para que Claude explore el plano) |
| `vmt_escribir` | Escribe en el Excel los valores medidos de una celda, una partida o todo |
| `vmt_ir` | Selecciona y encuadra los objetos de una celda en AutoCAD |

## 6. Escritura en el Excel

- Por Excel COM, con respaldo previo `_RESPALDO_...` verificado (directiva de metrados 3.1) la primera vez de cada sesión.
- Solo se escriben celdas con regla **confirmada**. Se puede escribir una celda, una partida o todo.
- Cada celda escrita lleva un comentario con la fuente (regla, cantidad de objetos, DWG y fecha) y, si se activa, el color de la directiva: azul claro para el dato directo del plano.
- Antes de escribir, la aplicación muestra el plan (celdas, valor anterior y nuevo) y pide confirmación.

## 7. Decisiones pendientes

1. **Tipo de aplicación.** Se preguntó al usuario entre A (ventana dentro de AutoCAD), B (aplicación .exe + conector) y C (aplicación web local). Mientras responde, la versión 0.1 implementa **B**. El núcleo (`src/Nucleo`) y la API del conector sirven igual para A y C: cambiar de tipo solo rehace `src/App`.
2. Nombre definitivo. Por ahora `VinculosMetrado`, prefijo `VMT`.

## 8. Puertos

| Puerto | Uso |
|---|---|
| 7790 | MCP de la aplicación (para Claude). Se puede cambiar en Preferencias. |
| 7794, 7795, 7796, 7797 | API del conector en AutoCAD / Civil 3D 2024, 2025, 2026 y 2027. Se puede forzar con la variable `VMT_PUERTO`. |

No chocan con AutoCAD-MCP, que usa 7774 a 7777.
