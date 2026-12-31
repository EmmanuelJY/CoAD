---
name: addproposal
description: Usar cuando se pida guardar, registrar o actualizar una propuesta o idea de proyecto ("guarda esta propuesta", "save this proposal") en la base 01 · Proyectos y Entregables de Notion.
---

# Objetivo
Guardar una propuesta de proyecto, todavía sin aprobar, como una ficha con `Estado` = `Proposal` en la base "01 · Proyectos y Entregables" de Notion. Si después se aprueba, sigue siendo la misma ficha con otro estado.

Para conocimientos ya obtenidos (soluciones, scripts, fórmulas, prompts) no se usa esta skill, sino `addnote`.

# Instrucciones

1. **Definir la propuesta.**
   - Si el usuario indica cuál guardar, usar solo esa. Si no, tomar la última propuesta conversada.
   - Una ficha = una propuesta. Si hay varias independientes, crear una por cada una.
   - Si existe un documento largo de la propuesta, leerlo, resumirlo y enlazarlo; no copiarlo entero.

2. **Ubicar la base.** Buscar en Notion "01 · Proyectos y Entregables" y leer su esquema, sus opciones y sus plantillas antes de escribir.

3. **Buscar una parecida.** Consultar las fichas de la base en todos los estados, por nombre y por tema.
   - Si es la misma idea y está en `Proposal`, actualizar esa ficha y conservar lo que ya tenía.
   - Si es la misma idea y ya está en otro estado, no cambiarle el estado: avisar al usuario y preguntar qué hacer.
   - Si solo está relacionada, crear la nueva y enlazarla en **Links**.

4. **Redactar** con las secciones de la plantilla `Proposal`, en este orden y con los títulos en inglés:
   - **Problem**: qué falla o falta hoy.
   - **Idea**: qué se propone, en pocas líneas.
   - **Benefit**: qué mejora si se hace.
   - **Effort**: etapas o tamaño del trabajo. Poner tiempos solo si se conversaron.
   - **Open decisions**: casillas con lo que falta decidir.
   - **Links**: documentos, conversaciones o repositorios relacionados.

5. **Completar las propiedades.**
   - `Nombre`: nombre corto y qué es.
   - `Estado`: `Proposal`.
   - `Tipo de proyecto` y `Hub / Área`: la opción o página existente que mejor corresponda; vacío si ninguna corresponde.
   - `Prioridad`: solo si el usuario la indicó. Si no, dejarla vacía y agregar "Prioridad" en **Open decisions**.
   - Fechas: vacías hasta que se apruebe, salvo que el usuario las indique.

6. **Confirmar** con el enlace a la ficha, si se creó o se actualizó, y lo que quedó por decidir.

# Cambios de estado
- Solo cuando el usuario lo decida. Aprobada: `Activo`. Descartada: `Archivado`, con el motivo en una línea dentro de la ficha.
- No borrar propuestas descartadas: sirven para no volver a evaluarlas desde cero.

# Consideraciones
- No inventar datos, plazos, beneficios ni enlaces. Lo que falte va en **Open decisions**.
- Escribir el contenido en español, claro y breve. Los nombres y títulos nuevos van en inglés, salvo que el usuario pida lo contrario; lo que ya existe en la base se queda como está.
- Si faltan el estado o la plantilla `Proposal`, avisar y proponer crearlos antes de guardar.
- Si no se encuentra la base o falta acceso a Notion, avisar y no guardar en otro lugar sin preguntar.
- No publicar la propuesta fuera de Notion (por ejemplo, en un repositorio público) sin que el usuario lo pida.
