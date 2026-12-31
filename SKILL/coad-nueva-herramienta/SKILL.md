---
name: coad-nueva-herramienta
description: Usar al crear o modificar una rutina AutoLISP, un plugin .NET (C#) o un script para AutoCAD / Civil 3D en el proyecto CoAD. Da el flujo de trabajo, las preferencias habituales del usuario y la lista de control para registrar la herramienta.
---

# Crear o modificar una herramienta CoAD

Textos en español y terminología nueva en inglés (ver `AGENTS.md`). Las reglas completas están en `Documentation/DIRECTIVAS.md` del repositorio CoAD; esta skill es el flujo resumido.

## 1. Antes de escribir código

1. Leer `herramientas.json`: ¿ya existe algo parecido? ¿qué prefijos y comandos están ocupados?
2. Si se modifica una herramienta existente: leer su `README.md` (sobre todo *Casos especiales* y *Pruebas*) antes que el código.
3. Elegir el tipo:
   - **LISP** para automatizaciones de línea de comandos y procesos sobre el dibujo.
   - **Plugin .NET** cuando hace falta interfaz (paleta, diálogo con listas y búsqueda), eventos, rendimiento o API que LISP no tiene.
4. Si el pedido es ambiguo, empezar por la lectura más probable y decir cuál se eligió; las decisiones que tome el usuario van a *Casos especiales* del README.

## 2. Partir de la plantilla

- LISP: copiar `Documentation/plantillas/LISP/PLANTILLA.lsp` y cambiar `PLT` por el prefijo nuevo.
- Plugin: `Documentation/plantillas/PLUGIN_NET/Nuevo-Plugin.ps1 -Nombre X -Prefijo Y -Destino <DEV>\<área>` (áreas en `herramientas.json`, clave `areas`).
- README: `Documentation/plantillas/README_HERRAMIENTA.md`.

## 3. Lo que el usuario espera siempre (sin pedirlo)

- Un solo `U` deshace todo; Esc no deja temporales ni muestra error.
- Nunca se pierde el original: se borra solo si el resultado se creó bien.
- Procesos masivos: mostrar el plan, avisos y pedir `[Si/No] <Si>` antes de modificar.
- Selección implícita respetada; Enter acepta la opción por defecto y se recuerda la última.
- Configuración guardada en el dibujo y editable por línea de comandos.
- Tablas desde .xlsx sin Excel, CSV (`;` `,` tab, UTF-8 y ANSI) y portapapeles, con plantilla de ejemplo.
- Mensaje de carga con versión y comandos; comando `<PFX>AYUDA`; resumen final con números.
- Interfaces: paleta acoplable, tema claro/oscuro según `COLORTHEME`, búsqueda con `*` `?` `,` `!` `=`, atajos de teclado, conteos en vivo, cada botón también como comando.
- AutoCAD 2026 y 2027 y Civil 3D 2026 y 2027; Civil 3D por reflexión.

## 4. Probar

- Con el servidor AutoCAD-MCP (2027 en `:7777`, Civil 3D 2026 en `:7776`): primero comprobar que todos los dibujos abiertos están guardados; crear un **documento nuevo** con datos de prueba; nunca tocar el DWG del usuario.
- `SECURELOAD=1`: enviar el `.lsp` por `execute_lisp` en una sola línea y sin comentarios.
- Verificar por coordenadas y conteos, no por capturas.
- Plugins: `Compilar.ps1` (SDK en `%LOCALAPPDATA%\Microsoft\dotnet`) compila las versiones y pasa `tests/Pruebas`.

## 5. Cerrar

- [ ] Cabecera (`@version`, `@comandos`, `@probado`) actualizada.
- [ ] README con *Pruebas* (qué se probó y qué no) y *Casos especiales*.
- [ ] Entrada en `herramientas.json` e `INDEX.md`.
- [ ] Sin rutas personales ni datos de clientes (el repositorio es público).
- [ ] Revisión rápida: ¿hay una regla nueva para `DIRECTIVAS.md` o esta skill? Proponerla al usuario.
