---
name: aprender-casos-de-dibujo
description: Usar cuando un proceso repetido sobre un DWG (cerrar áreas, completar líneas, metrar secciones) se resuelve por casos y hay un archivo guía con soluciones hechas a mano. Aplica las reglas guardadas, aprende los casos nuevos comparando el estado inicial con el final y los guarda para la próxima vez.
---

# Aprender y guardar casos de dibujo

Textos en español y terminología nueva en inglés (ver `AGENTS.md`). Sirve para procesos con muchas secciones o elementos parecidos, donde unas pocas reglas cubren casi todo y el resto se decide mirando una solución ya hecha.

## 1. Parámetros

Se piden una sola vez y se guardan en el archivo de la familia de casos (`casos/<familia>.json`):

- **Archivo inicial:** el dibujo sin procesar.
- **Archivo guía:** el mismo dibujo con soluciones hechas a mano. Solo se lee.
- **Archivo definitivo:** donde se dibuja el resultado.
- **Archivo de criterios:** donde queda la lámina con los casos.
- **Capas** de cada línea, **tolerancias** y medidas propias del proceso (sobreancho, tope de la ventana, pendientes).

Si la familia ya existe, se usan sus parámetros y solo se pregunta lo que cambió.

## 2. Secuencia por sección

1. Tomar la sección y clasificar **cada extremo por separado**.
2. Buscar un caso de tipo `regla` que lo cubra y aplicarlo.
3. Si ninguno lo cubre, o el resultado no es lógico, abrir la misma sección en el archivo guía y ver cómo se resolvió.
4. Decidir cómo se guarda:
   - **Se puede escribir como instrucción** ("si pasa esto, hacer esto") y acierta en las demás secciones parecidas: se guarda como `regla`. Es lo preferido.
   - **No se puede:** se guarda como `guia`, con el dibujo del estado inicial y el del estado final.
5. Seguir con la siguiente sección usando ya el caso nuevo.

## 3. Cómo se saca una regla de la guía

1. Emparejar secciones de los dos archivos por su posición o su título, y llevarlas a coordenadas locales.
2. Descartar las secciones que en la guía son otra versión (estructura o terreno distintos) y anotarlas.
3. Comparar línea por línea lo que se agregó, se cortó o se movió. Las diferencias menores que la tolerancia de dibujo no cuentan.
4. Agrupar por lo que tenía el estado inicial, no por la forma del resultado: dónde termina cada línea y qué queda encima o debajo.
5. Escribir la regla y **probarla contra toda la guía**. Anotar en cuántos extremos acierta. Los que fallan son otro caso, o se quedan como `guia`.
6. Antes de comparar alturas, medir si la línea de la guía está desfasada en toda la sección y descontar ese desfase.
7. Comparar el **resultado final** con la guía, extremo por extremo, no solo el total: un total parecido puede esconder un orden de reglas equivocado.
8. Comparar el total de áreas del cálculo con el de la guía antes de dibujar.

Una regla que falla en muchos extremos no se fuerza: se busca qué dato los separa.

## 4. Qué se guarda de cada caso

| Campo | Contenido |
|---|---|
| `codigo` | Letra del elemento y número (`S3`, `T1`). Los de guía llevan `G` |
| `tipo` | `regla` o `guia` |
| `si` | Condición en el estado inicial, medible |
| `hacer` | Instrucción |
| Dibujo | Estado inicial y estado final, en la lámina del archivo de criterios |

- El repositorio es público: en `casos/` van solo reglas y parámetros, sin nombres de proyecto, progresivas ni dibujos. Las soluciones por sección se guardan junto al proyecto.
- Un caso no se borra al cambiar de criterio: se corrige y se anota la fecha.

## 5. Al dibujar

- El original no se modifica. Lo agregado va como objeto nuevo, con etiqueta en XDATA, en la capa de la línea que completa.
- Lo que se completó sin dato (por ejemplo, terreno prolongado) queda como nota en la sección, con su largo.
- Un solo `U` deshace todo.
- Antes de leer un dibujo grande, contar los objetos por capa y filtrar solo las capas necesarias. Las curvas de nivel pueden ser decenas de miles y bloquean AutoCAD.
- Después se vuelve a medir en AutoCAD y se compara con el cálculo.

## 6. Familias disponibles

| Familia | Para qué | Archivos |
|---|---|---|
| `cierre_secciones` | Cerrar subrasante, terreno y encauzamiento antes de medir corte y relleno | `casos/cierre_secciones.json`, `scripts/cierre.py` |
| `llegada_subrasante` | Unir la subrasante con la pared de cajas y aleros, para el límite superior del relleno | `casos/llegada_subrasante.json` |

Resumen de `cierre_secciones`, en este orden: primero el terreno (T), luego la subrasante (S) y al final el encauzamiento (E).

| Caso | Si | Hacer |
|---|---|---|
| T1 | El terreno acaba antes que la estructura | Prolongar su último tramo, con su pendiente |
| T2 | Igual, pero salió por el tope de la ventana | Horizontal en el tope. Es una medida mínima |
| T3 | Solo el encauzamiento pasa del terreno | Vertical donde termina el terreno |
| S1 | La subrasante toca el terreno o termina encima | De ahí hacia afuera manda el terreno |
| S2 | Un talud de relleno termina bajo el terreno | La subrasante vale hasta su último cruce |
| S3 | Un talud de corte no llega al terreno | Prolongarlo con su pendiente |
| S4 | Termina bajo el terreno sin ser talud | Vertical hasta el terreno |
| E2 | El encauzamiento no llega al terreno | Prolongar su último tramo |
| E3 | No hay encauzamiento y el terreno queda encima | Horizontal desde el lomo del emboquillado |

El tope del corte es siempre el menor entre el terreno completo y la subrasante cerrada, también en el encauzamiento.

## 7. Cierre

- [ ] Cada extremo tiene su caso anotado.
- [ ] El total de áreas se comparó con la guía y las diferencias grandes están explicadas.
- [ ] Los casos nuevos están en `casos/<familia>.json` y en la lámina de criterios.
- [ ] Si una regla vale para todo el metrado, se propuso para la directiva de la partida.
