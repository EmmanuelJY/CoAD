# Guía de funcionamiento y administración de CoAD

Este documento explica cómo está organizada la carpeta `CoAD`, cómo mantenerla ordenada en el día a día y qué pasos seguir al agregar herramientas, documentación o skills.

---

## 1. Mapa general de la carpeta

```text
CoAD/
├─ DEV/                     Herramientas activas agrupadas por área técnica
│  ├─ 01_Metrados/          Metrados, plantillas y control de avance
│  ├─ 02_Geologia/          Leyendas y códigos geológicos
│  ├─ 03_Layouts/           Láminas, viewports y puntos de layout
│  ├─ 04_Obras_de_arte/     Alcantarillas y secciones de perfil
│  ├─ 05_Geometria/         Edición de sombreados, polilíneas y regiones
│  ├─ 06_Exportar/          Exportación a imagen, CSV, JSON y Excel
│  ├─ 07_Productividad/     Interfaz, selección, capas y grabación
│  └─ 08_IA/                Integración con agentes de IA (AutoCAD-MCP)
├─ Documentation/           Documentación general y compartida
│  ├─ GUIA_REPOSITORIO.md   Esta guía de organización y flujo de trabajo
│  ├─ DIRECTIVAS.md         Reglas técnicas obligatorias para crear/editar herramientas
│  ├─ PROPUESTAS_CONTEXTO.md  Ideas y mejoras pendientes del repositorio
│  ├─ metrados/             Directivas generales y por partida para metrados
│  ├─ normas/               Normas técnicas (LeyendasGGCOD, NomenclaturaCapas)
│  ├─ datos/                Tablas CSV compartidas
│  └─ plantillas/           Plantillas base para LISP, plugins .NET y README
├─ SKILL/                   Skills reutilizables para agentes de IA (SKILL/<nombre>/SKILL.md)
├─ scripts/                 Scripts PowerShell de mantenimiento y validación
│  ├─ Actualizar-Indices.ps1  Regenera INDEX.md y la tabla de README.md
│  └─ Verificar-Repo.ps1      Comprueba integridad, sincronización y privacidad
├─ herramientas.json        Fuente única de verdad del catálogo de herramientas
├─ INDEX.md                 Índice completo en tabla (generado automáticamente)
├─ README.md                Portada del repositorio (tabla generada automáticamente)
├─ AGENTS.md                Guía de entrada universal para agentes de IA
└─ CLAUDE.md                Redirección a AGENTS.md para sesiones de Claude
```

### Regla de ubicación rápida

- **¿Pertenece a una sola herramienta?** (código, README, directivas propias, CSV exclusivo) → va dentro de `DEV/<área>/<Herramienta>/`.
- **¿Es una norma, directiva de metrados o tabla general?** → va en `Documentation/<tema>/`.
- **¿Es un flujo paso a paso para un agente de IA?** → va en `SKILL/<nombre>/SKILL.md`.
- **¿Es un script para administrar el repositorio?** → va en `scripts/`.

---

## 2. Fuente única de verdad (`herramientas.json`)

Nunca edites a mano [INDEX.md](INDEX.md) ni la tabla de herramientas dentro de [README.md](README.md).

1. Edita únicamente [herramientas.json](herramientas.json) (comandos, versión, estado, ruta, propósito, prefijo, docs).
2. Ejecuta:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\Actualizar-Indices.ps1
   ```
3. El script regenera automáticamente:
   - Todo [INDEX.md](INDEX.md), incluida la lista de **Prefijos ocupados**.
   - La tabla de herramientas en [README.md](README.md) (entre los marcadores `<!-- INICIO_TABLA_HERRAMIENTAS -->` y `<!-- FIN_TABLA_HERRAMIENTAS -->`).

---

## 3. Flujo de trabajo paso a paso

### A. Crear o modificar una herramienta

1. **Consultar prefijos y comandos ocupados:** revisa [INDEX.md](INDEX.md) o [herramientas.json](herramientas.json) para evitar choques.
2. **Usar la plantilla correspondiente:**
   - LISP: copiar desde `Documentation/plantillas/LISP/`.
   - Plugin .NET: ejecutar `Documentation/plantillas/PLUGIN_NET/Nuevo-Plugin.ps1`.
   - Documentación: usar `Documentation/plantillas/README_HERRAMIENTA.md`.
3. **Respetar las reglas técnicas** de [Documentation/DIRECTIVAS.md](DIRECTIVAS.md) (deshacer en un paso, `*error*`, compatibilidad AutoCAD/Civil 3D 2026-2027, no destruir datos del usuario).
4. **Probar sin riesgo:** usar un DWG nuevo (o copias), nunca el archivo original de un proyecto.
5. **Cerrar el cambio:**
   - Actualizar el `README.md` de la herramienta (incluida la sección *Pruebas*).
   - Actualizar [herramientas.json](herramientas.json) y su campo `_actualizado`.
   - Ejecutar `Actualizar-Indices.ps1` y `Verificar-Repo.ps1`.

### B. Agregar una directiva de metrados o norma

- **Nueva partida de metrados:** crear `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_<COD>_<NOMBRE>.md` partiendo de `DIRECTIVAS_GENERALES_METRADOS.md` y registrarla en [SKILL/desarrollar-metrado-partida/SKILL.md](../SKILL/desarrollar-metrado-partida/SKILL.md).
- **Nueva norma técnica:** crear su subcarpeta en `Documentation/normas/<NombreNorma>/` y enlazarla en [README.md](../README.md) y en `scripts/Actualizar-Indices.ps1` si debe figurar en `INDEX.md`.
- **Importante:** redactar siempre en términos genéricos, sin rutas locales privadas ni nombres de clientes o proyectos confidenciales.

### C. Validar antes de hacer commit o push

Antes de subir cambios a GitHub, ejecuta siempre:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Verificar-Repo.ps1
```

Este script verifica:
1. Que `herramientas.json` tenga sintaxis JSON válida.
2. Correspondencia exacta 1 a 1 entre las carpetas de `DEV/<área>/` y `herramientas.json`.
3. Que todas las herramientas tengan `README.md`.
4. Que todas las rutas en el campo `docs` de `herramientas.json` existan.
5. Que no haya comandos duplicados entre herramientas activas (los conflictos conocidos entre versiones LISP y .NET aparecen como aviso).
6. Que `INDEX.md` y `README.md` incluyan todas las herramientas del manifiesto.
7. Que no existan rutas o nombres privados conocidos en los archivos del repositorio.

---

## 4. Administración con Git y GitHub

### Ramas recomendadas

- `main`: siempre estable y lista para usar.
- Ramas cortas para cambios nuevos o refactorizaciones:
  - `feat/<herramienta>` (nueva herramienta o funcionalidad)
  - `fix/<herramienta>` (corrección de errores)
  - `docs/<tema>` (cambios de documentación o directivas)

### Versiones históricas de LISP (`archivo-versiones-lisp`)

Para mantener el árbol de trabajo limpio y evitar cargas accidentales o ruido en búsquedas, la antigua carpeta `DEV/_versiones/` fue retirada de `main` y respaldada en el tag de Git **`archivo-versiones-lisp`**.

- **Ver qué archivos había en el archivo histórico:**
  ```powershell
  git ls-tree -r --name-only archivo-versiones-lisp DEV/_versiones
  ```
- **Recuperar un archivo antiguo sin afectar tu rama actual:**
  ```powershell
  git show archivo-versiones-lisp:DEV/_versiones/CopyLayers/CPL5.1.lsp > CPL5.1_rescatado.lsp
  ```

### Publicación de plugins .NET (GitHub Releases)

Los compilados (`bin/`, `obj/`, `*.bundle/`, `*.zip`) están ignorados en [.gitignore](../.gitignore) para no inflar el repositorio. Cuando liberes una versión estable de un plugin:

1. Compila el `.bundle` con `Compilar.ps1` y comprímelo en un `.zip`.
2. Crea un tag con el nombre y versión del plugin:
   ```powershell
   git tag -a ExportarDatos-v1.2.0 -m "ExportarDatos 1.2.0"
   git push origin ExportarDatos-v1.2.0
   ```
3. Crea un **Release** en GitHub asociado a ese tag y adjunta el `.zip` del `.bundle`.

### Trabajo sin copias manuales duplicadas

Para evitar desfases entre carpetas locales y el repositorio, se recomienda desarrollar directamente dentro de `CoAD\DEV\` (configurando la ruta de soporte de AutoCAD hacia `CoAD\DEV` o usando un enlace simbólico si necesitas otra ruta fija).

---

## 5. Trabajo con agentes de IA

- **[AGENTS.md](../AGENTS.md)** concentra el contexto, reglas obligatorias y entorno del proyecto para cualquier agente (Claude, Antigravity u otros).
- **[CLAUDE.md](../CLAUDE.md)** apunta a `AGENTS.md` para evitar duplicar instrucciones.
- **[SKILL/](../SKILL)** contiene los procedimientos reutilizables (`coad-nueva-herramienta`, `desarrollar-metrado-partida`). Si ajustas una regla de proceso, mantén sincronizados la directiva en `Documentation/` y su `SKILL.md`.

---

## 6. Lista de verificación rápida (antes de cada push)

- [ ] Sin nombres de clientes, proyectos privados ni rutas locales personales.
- [ ] `herramientas.json` actualizado (si se agregó o cambió alguna herramienta).
- [ ] `.\scripts\Actualizar-Indices.ps1` ejecutado.
- [ ] `.\scripts\Verificar-Repo.ps1` terminado con **0 errores**.
- [ ] `git status` revisado (sin archivos temporales ni compilados).
