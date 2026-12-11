# NombreHerramienta vX.Y: qué hace en una línea

<!-- Plantilla de README para CoAD. Borra las secciones que no apliquen y estos comentarios. -->

## Qué hace

Dos a cinco líneas: qué recibe, qué deja en el dibujo y en qué casos se usa.

## Requisitos

- AutoCAD 2026 o 2027, o Civil 3D 2026 o 2027.
- (Si aplica) Excel, Civil 3D, otra herramienta de CoAD.

## Instalación

- **LISP:** `APPLOAD` → `NombreHerramienta.lsp`, o agrégalo al *Conjunto de inicio*. Debe aparecer `NombreHerramienta vX.Y cargado...`.
- **Plugin:** doble clic en `Instalar.bat`. Para probar sin instalar: `NETLOAD` → `build\bin\2026\NombrePlugin.dll`.

## Uso

1. Escribe `CMD`.
2. ...
3. Todo el proceso se deshace con un solo `U`.

## Comandos

| Comando | Qué hace |
|---|---|
| `CMD` | Comando principal. |
| `CMDCFG` / `-CMDCFG` | Configuración (diálogo / línea de comandos). |
| `CMDAYUDA` | Lista los comandos. |

## Configuración

| Opción | Por defecto | Notas |
|---|---|---|
| Escala | 1.0 | Se guarda en el dibujo. |

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Objeto en capa bloqueada | Se omite; se avisa. |

## Datos en el DWG

Dónde se guardan (ldata, diccionario del NOD, xdata, capas) y cómo verlos sin la herramienta, por ejemplo `(vlax-ldata-get "CMD" "ESCALA")`. El DWG se abre con normalidad sin la herramienta.

## Pruebas

Probado el AAAA-MM-DD en **Civil 3D 2026** (versión X.Y), en un dibujo de prueba nuevo:

- ...

No probado todavía: ...

## Limitaciones

- ...

## Archivos

| Archivo | Contenido |
|---|---|
| `NombreHerramienta.lsp` | ... |

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | AAAA-MM-DD | Primera versión. |
