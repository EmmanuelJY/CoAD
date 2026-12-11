# Plantilla de plugin .NET (CoAD)

Esqueleto listo para compilar para AutoCAD / Civil 3D 2025, 2026 y 2027 con la estructura de [DIRECTIVAS.md](../../DIRECTIVAS.md) (sección 1.3).

## Crear un plugin nuevo

```powershell
powershell -ExecutionPolicy Bypass -File Nuevo-Plugin.ps1 -Nombre MedirAreas -Prefijo MAR -Destino C:\USUARIO\00_PROJECTS\AUTOCAD\DEV
```

Copia la plantilla, renombra `MiPlugin` y el prefijo `MIP`, y genera GUID nuevos para `PackageContents.xml`. Después:

1. Escribir la lógica en `Comandos.cs` y en archivos separados (`Datos.cs`, `Dialogo.cs`…).
2. `Compilar.ps1` → `Instalar.bat`.
3. Escribir el README con [README_HERRAMIENTA.md](../README_HERRAMIENTA.md) y registrar el plugin en `herramientas.json` e `INDEX.md`.

## Qué trae

| Archivo | Contenido |
|---|---|
| `src/MiPlugin/MiPlugin.csproj` | Multi-versión con `AcadVersion` (2025/2026 net8, 2027 net10). |
| `src/MiPlugin/Plugin.cs` | Arranque, mensaje de carga, versión única, detección de tema claro/oscuro. |
| `src/MiPlugin/Comandos.cs` | Comando con selección implícita, transacción y `try/catch`; comando de ayuda. |
| `packaging/PackageContents.xml` | Bundle con una entrada por versión. |
| `Compilar.ps1` | Compila las 3 versiones, arma el bundle y pasa las pruebas (agrega el SDK de `%LOCALAPPDATA%` al PATH). |
| `Instalar.*` / `Desinstalar.*` | En `%APPDATA%\Autodesk\ApplicationPlugins`, sin administrador. |
| `tests/Pruebas` | Proyecto de pruebas fuera de AutoCAD. |
