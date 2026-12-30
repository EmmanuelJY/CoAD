# Organización de archivos de metrado

Directiva general: vale para cualquier metrado y cualquier partida. Define dónde va cada archivo, cómo se guardan las versiones y dónde se registran los cambios.

Complementa a `DIRECTIVAS_GENERALES_METRADOS.md`. Si otra directiva de metrados da otro lugar o nombre para los respaldos o para el registro de cambios, **manda este documento** en toda carpeta que ya adoptó la estructura (sección 5). Documento vivo. Historial al final.

## 1. Idioma

Las carpetas, hojas, columnas y estados que crea esta estructura van en **inglés**, salvo que el usuario indique lo contrario. No se traducen:

- la carpeta principal del trabajo ni los archivos del usuario;
- los códigos y nombres de partida;
- las capas y los estados que ya usan las rutinas (`CONFORME`, `REVISAR`, `95-EMET-*`).

El contenido de las celdas y los reportes se escribe en español.

## 2. Estructura de carpetas

Cada carpeta de trabajo (por ejemplo, la de alcantarillas o la de muros) tiene la misma estructura:

```text
<carpeta de trabajo>\
├─ 00_SOURCE\        planos y Excel recibidos; no se editan
│  └─ 2026-12-29\    una subcarpeta por entrega, con su fecha
├─ 01_WORKING\       DWG _MTR y sus XREF
├─ 02_TAKEOFF\       Excel de metrado vigente
├─ 03_REVIEW\        listas por confirmar, reportes y PDF
├─ 04_SUPPORT\       CSV, imágenes y datos intermedios
├─ 90_ARCHIVE\       versiones anteriores
│  └─ 2026-12-29_reason\
└─ CHANGELOG.xlsx
```

- Las fechas se escriben `YYYY-MM-DD`, para que se ordenen solas.
- `reason` es un motivo corto, sin tildes, espacios ni ñ: `2026-12-29_new-drawings`.
- Una carpeta que aún no tiene contenido puede omitirse.
- Los archivos que acompañan al Excel (`<libro>.vmx.json`, `<excel>.vmt.json`) van siempre junto a él, también al archivarlo.

## 3. Versiones

1. **El archivo vigente conserva siempre el mismo nombre y lugar.** No se le agrega `v2`, `final` ni una fecha: rompería los XREF y los vínculos de Excel.
2. **Antes de cada cambio** se copia la versión actual a `90_ARCHIVE\YYYY-MM-DD_reason\` con su nombre original, y se comprueba por hash que la copia es idéntica. Si la carpeta ya existe, se agrega `_02`, `_03`. Nunca se sobrescribe una versión archivada.
3. Una tanda de cambios con el mismo motivo usa una sola carpeta para todos sus archivos.
4. Si al terminar el archivo quedó igual al respaldo, el respaldo se retira.
5. **Entrega nueva de planos o Excel:** va a su propia subcarpeta con fecha en `00_SOURCE`. La entrega anterior no se toca. Después se archiva la copia de trabajo, se actualiza y se registra qué partidas cambian.
6. **Respaldos automáticos:** los complementos de metrado crean `_RESPALDO_antes_vinculos_AAAAMMDD` junto al Excel. Al cerrar el trabajo, esa carpeta se mueve a `90_ARCHIVE` sin renombrarla.

## 4. Registro: `CHANGELOG.xlsx`

Un solo archivo por carpeta de trabajo, con tres hojas.

**`CHANGES`**: una fila por archivo y cambio. No se borran ni se reescriben filas; una corrección es una fila nueva.

| Columna | Contenido |
|---|---|
| `Date` | Fecha del cambio |
| `File` | Archivo, con su ruta dentro de la carpeta de trabajo |
| `Change` | Qué cambió |
| `Reason` | Por qué, o quién lo pidió |
| `Pay items` | Códigos de las partidas afectadas |
| `Total before` | Total anterior, con unidad |
| `Total after` | Total nuevo, con unidad |
| `Backup` | Carpeta de `90_ARCHIVE` con la versión anterior |

Si el cambio afecta a varias partidas, va una fila por partida, para que cada total tenga su código. Si no cambia ningún total, se escribe `No change`.

**`FILES`**: una fila por archivo vigente.

| Columna | Contenido |
|---|---|
| `File` | Archivo vigente, con su ruta |
| `Source drawing` | Plano de origen y fecha de su entrega |
| `Device` | Equipo donde está |
| `Status` | `In progress`, `For review` o `Approved` |

Solo el usuario pasa un archivo a `Approved`. Si un archivo aprobado se modifica, vuelve a `For review`.

**`PENDING`**: lo que falta que el usuario confirme.

| Columna | Contenido |
|---|---|
| `Item` | Archivo, partida o sección |
| `Question` | Qué hay que confirmar |
| `Raised on` | Fecha en que se planteó |
| `Answer` | Respuesta y su fecha. Vacía mientras siga pendiente |

### Relación con `CONTROL_METRADOS.xlsx`

`CONTROL_METRADOS.xlsx` sigue llevando la relación plano–Excel de cada puente (`PUENTES`) y el avance por partida (`AVANCE`). El historial va solo en `CHANGELOG.xlsx`, hoja `CHANGES`: en una carpeta que ya adoptó esta estructura no se agregan filas a la hoja `LOG`, que se conserva como historial anterior.

## 5. Adoptar la estructura en una carpeta que ya existe

Los trabajos nuevos empiezan con esta estructura. Una carpeta existente se ordena **solo cuando el usuario lo aprueba**, de una en una:

1. Listar los archivos y proponer a dónde va cada uno. Los que no se reconocen se preguntan.
2. Revisar los XREF de los DWG, los vínculos entre libros de Excel y el DWG que cada libro tiene asociado.
3. Comprobar que ningún archivo esté abierto, en ningún equipo que comparta la carpeta.
4. Mover sin renombrar y sin borrar nada. Las carpetas de respaldo anteriores pasan a `90_ARCHIVE` con su nombre.
5. Corregir las rutas de XREF y vínculos, abrir los archivos y comprobar que cargan y que los totales no cambiaron.
6. Crear `CHANGELOG.xlsx` y registrar el traslado.

Mientras una carpeta no se ordene, sigue con la forma de respaldo y el registro que ya usa, para no mezclar dos órdenes.

## 6. Lista de comprobación al cerrar un trabajo

- [ ] El vigente está en su carpeta, con su nombre de siempre.
- [ ] La versión anterior está en `90_ARCHIVE` y se comprobó por hash.
- [ ] `CHANGES` tiene la fila del cambio, con totales y respaldo.
- [ ] `FILES` tiene el estado al día.
- [ ] Lo que falta confirmar está en `PENDING`.
- [ ] No quedaron archivos sueltos fuera de la estructura.

## Historial

- 2026-12-29: versión inicial. Reemplaza los respaldos `_RESPALDO_NN` y `_RESPALDO_antes_<proceso>_<fecha>` hechos a mano, y la hoja `LOG` de `CONTROL_METRADOS.xlsx`, en las carpetas que adopten la estructura.
